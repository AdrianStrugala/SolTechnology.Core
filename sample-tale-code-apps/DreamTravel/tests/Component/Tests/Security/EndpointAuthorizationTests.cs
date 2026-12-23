using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace DreamTravel.FunctionalTests.Tests.Security;

/// <summary>
/// Sweeps every registered route in <see cref="EndpointDataSource"/> so newly added API endpoints
/// cannot accidentally ship without API-key authentication.
/// </summary>
public sealed class EndpointAuthorizationTests
{
    private static readonly HashSet<string> AnonymousRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/healthz",
        "/health",
        "/alive",
    };

    private HttpClient _apiClient = null!;
    private HttpClient _workerClient = null!;
    private IServiceProvider _apiServices = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
        _workerClient = ComponentTestsFixture.WorkerFixture.ServerClient;
        _apiServices = ComponentTestsFixture.ApiFixture.TestServer.Services;
    }

    [TestCase(null, TestName = "AllApiEndpoints_WithoutApiKey_Return401")]
    [TestCase("wrong-key", TestName = "AllApiEndpoints_WithInvalidApiKey_Return401")]
    public async Task AllApiEndpoints_WithoutValidApiKey_Return401(string? apiKey)
    {
        // Arrange
        var routes = DiscoverProtectedApiRoutes();
        routes.Should().NotBeEmpty("the API must expose protected routes");

        // Act & Assert
        var unauthenticated = new List<string>();
        foreach (var (method, route) in routes)
        {
            var resolvedRoute = ResolvePlaceholders(route);
            using var request = BuildRequest(method, resolvedRoute, apiKey);
            using var response = await _apiClient.SendAsync(request);

            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                unauthenticated.Add($"{method} {route} -> {(int)response.StatusCode}");
            }
        }

        unauthenticated.Should().BeEmpty(
            "every non-allowlisted API endpoint must reject missing or invalid X-API-KEY with 401");
    }

    [Test]
    public async Task Worker_HangfireDashboard_RejectsAnonymousExternalRequests()
    {
        // Act
        using var response = await _workerClient.GetAsync("/hangfire/ui");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private List<(string Method, string Route)> DiscoverProtectedApiRoutes()
    {
        var endpointDataSource = _apiServices.GetRequiredService<EndpointDataSource>();
        return endpointDataSource.Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint =>
            {
                var rawRoute = "/" + (endpoint.RoutePattern.RawText ?? string.Empty).TrimStart('/');
                if (AnonymousRoutes.Contains(rawRoute) || rawRoute.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase))
                {
                    return Enumerable.Empty<(string Method, string Route)>();
                }

                var methods = endpoint.Metadata.OfType<HttpMethodMetadata>().FirstOrDefault()?.HttpMethods
                    ?? ["GET"];
                return methods.Select(method => (Method: method, Route: rawRoute));
            })
            .Distinct()
            .OrderBy(item => item.Route)
            .ThenBy(item => item.Method)
            .ToList();
    }

    private static string ResolvePlaceholders(string route) =>
        route
            .Replace("{handlerTypeName}", "SampleOrderWorkflowTale", StringComparison.OrdinalIgnoreCase)
            .Replace("{taleId}", "STR_20261223100000_000001", StringComparison.OrdinalIgnoreCase);

    private static HttpRequestMessage BuildRequest(string method, string route, string? apiKey)
    {
        var httpMethod = new HttpMethod(method);
        var request = new HttpRequestMessage(httpMethod, route);
        request.Headers.Add("X-API-VERSION", route.Contains("FindLocationOfCity", StringComparison.OrdinalIgnoreCase)
            || route.Contains("FindNameOfCity", StringComparison.OrdinalIgnoreCase)
            || route.Contains("LimitCost", StringComparison.OrdinalIgnoreCase) ? "1.0" : "2.0");

        if (apiKey is not null)
        {
            request.Headers.Add("X-API-KEY", apiKey);
        }

        if (httpMethod == HttpMethod.Post || httpMethod == HttpMethod.Put || httpMethod == HttpMethod.Patch)
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        return request;
    }
}

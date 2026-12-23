using System.Net;
using System.Text.Json;
using DreamTravel.Domain.Cities;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.GeolocationDataClients.GoogleApi;
using FluentAssertions;
using Microsoft.Extensions.Logging.Testing;
using SolTechnology.Core.HTTP;
using SolTechnology.Core.HTTP.Testing;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace DreamTravel.FunctionalTests.Tests.Resilience;

/// <summary>
/// Fault-injection tests for <see cref="IGoogleHTTPClient"/> covering transient retries,
/// rate-limit handling, persistent failures with secret redaction, and malformed payloads.
/// </summary>
public sealed class GoogleResilienceTests
{
    private HttpClient _apiClient = null!;
    private IServiceProvider _apiServices = null!;
    private WireMockFixture _wireMockFixture = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
        _apiServices = ComponentTestsFixture.ApiFixture.TestServer.Services;
        _wireMockFixture = ComponentTestsFixture.WireMockFixture;
    }

    [Test]
    public async Task Google_Transient503Then200_RetriesAndReturnsCity()
    {
        // Arrange
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var city = new City
        {
            Name = $"RetryCity-{suffix}",
            Latitude = 10 + Random.Shared.NextDouble(),
            Longitude = 10 + Random.Shared.NextDouble(),
            Country = "Poland"
        };
        var scenario = $"google-503-{suffix}";
        var server = ComponentTestsFixture.WireMockStartup.WireMockServer;

        server.Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/geocode/json"))
                .WithParam("address", city.Name)
                .WithParam("key", "googleKey"))
            .InScenario(scenario)
            .WillSetStateTo("recovered")
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.ServiceUnavailable));

        server.Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/geocode/json"))
                .WithParam("address", city.Name)
                .WithParam("key", "googleKey"))
            .InScenario(scenario)
            .WhenStateIs("recovered")
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/json")
                .WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        var result = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { city.Name })
            .Post<City>();

        // Assert
        result.Should().BeEquivalentTo(city);
        _wireMockFixture.LogEntries.Count(e => e.RequestMessage!.Url.Contains(city.Name)).Should().Be(2);
    }

    [Test]
    public async Task Google_RateLimited429WithRetryAfterThen200_RetriesAndSucceeds()
    {
        // Arrange
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var city = new City
        {
            Name = $"RateLimitCity-{suffix}",
            Latitude = 11 + Random.Shared.NextDouble(),
            Longitude = 11 + Random.Shared.NextDouble(),
            Country = "Poland"
        };
        var scenario = $"google-429-{suffix}";
        var server = ComponentTestsFixture.WireMockStartup.WireMockServer;

        server.Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/geocode/json"))
                .WithParam("address", city.Name)
                .WithParam("key", "googleKey"))
            .InScenario(scenario)
            .WillSetStateTo("recovered")
            .RespondWith(Response.Create()
                .WithStatusCode(HttpStatusCode.TooManyRequests)
                .WithHeader("Retry-After", "0"));

        server.Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/geocode/json"))
                .WithParam("address", city.Name)
                .WithParam("key", "googleKey"))
            .InScenario(scenario)
            .WhenStateIs("recovered")
            .RespondWith(Response.Create().WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/json")
                .WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        var result = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { city.Name })
            .Post<City>();

        // Assert
        result.Should().BeEquivalentTo(city);
        _wireMockFixture.LogEntries.Count(e => e.RequestMessage!.Url.Contains(city.Name)).Should().Be(2);
    }

    [Test]
    public async Task Google_Persistent500_RetriesConfiguredAttemptsReturns500AndDoesNotLeakApiKey()
    {
        // Arrange
        var name = "Boom-" + Guid.NewGuid().ToString("N")[..8];
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(name))
            .WithResponse(x => x.WithStatusCode(500).WithBody("upstream crash"));
        var logsBefore = _apiServices.GetFakeLogCollector().GetSnapshot().Count;

        // Act
        using var response = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { Name = name })
            .Post();
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        // 1 initial attempt + MaxRequestRetries (2 in appsettings.tests.json) = 3 attempts.
        _wireMockFixture.LogEntries.Count(e => e.RequestMessage!.Url.Contains(name)).Should().Be(3);
        body.Should().NotContain("googleKey");

        var newLogs = _apiServices.GetFakeLogCollector().GetSnapshot().Skip(logsBefore).ToList();
        newLogs.Any(r =>
            r.Message.Contains("googleKey", StringComparison.Ordinal) ||
            (r.Exception?.ToString().Contains("googleKey", StringComparison.Ordinal) ?? false))
            .Should().BeFalse("upstream API keys must never be written to logs");
    }

    [Test]
    public async Task Google_MalformedJson_Returns500ProblemDetails()
    {
        // Arrange
        var name = "BadJson-" + Guid.NewGuid().ToString("N")[..8];
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(name))
            .WithResponse(x => x.WithSuccess().WithBody("{ not valid json"));

        // Act
        using var response = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { Name = name })
            .Post();
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        JsonDocument.Parse(body).RootElement.GetProperty("status").GetInt32().Should().Be(500);
    }
}

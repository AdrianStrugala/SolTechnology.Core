using System.Net;
using FluentAssertions;

namespace DreamTravel.FunctionalTests.Tests.Security;

/// <summary>
/// Verifies CORS preflight behaviour for allowed localhost/production origins and untrusted origins.
/// </summary>
public sealed class CorsPolicyTests
{
    private HttpClient _apiClient = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
    }

    [TestCase("http://localhost:3000")]
    [TestCase("https://localhost:7001")]
    [TestCase("https://dreamtravels.azurewebsites.net")]
    [TestCase("https://dreamtravels-demo.azurewebsites.net")]
    public async Task Preflight_AllowedOrigin_EchoesAccessControlAllowOrigin(string origin)
    {
        // Arrange
        using var request = CreatePreflightRequest(origin);

        // Act
        using var response = await _apiClient.SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedOrigins).Should().BeTrue();
        allowedOrigins.Should().Equal(origin);
    }

    [TestCase("https://evil.example")]
    [TestCase("https://dreamtravels.azurewebsites.net.evil.example")]
    public async Task Preflight_UntrustedOrigin_OmitsAccessControlAllowOrigin(string origin)
    {
        // Arrange
        using var request = CreatePreflightRequest(origin);

        // Act
        using var response = await _apiClient.SendAsync(request);

        // Assert
        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    private static HttpRequestMessage CreatePreflightRequest(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/FindCityByName");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-api-key,x-api-version");
        return request;
    }
}

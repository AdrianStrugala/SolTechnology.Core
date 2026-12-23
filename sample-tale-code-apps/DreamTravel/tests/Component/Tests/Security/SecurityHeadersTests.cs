using FluentAssertions;

namespace DreamTravel.FunctionalTests;

/// <summary>
/// Verifies the <c>UseSecurityHeaders()</c> middleware stamps baseline security headers on every
/// response from the DreamTravel API — including relaxed CSP on Swagger paths.
/// </summary>
public sealed class SecurityHeadersTests
{
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _client = ComponentTestsFixture.ApiFixture.ServerClient;
    }

    [Test]
    public async Task Api_Response_Contains_Strict_Security_Headers()
    {
        // Act
        var response = await _client.GetAsync("/api/FindCityByName?cityName=test");

        // Assert
        response.Headers.GetValues("Content-Security-Policy").Should()
            .Equal("default-src 'none'; frame-ancestors 'none'");
        response.Headers.GetValues("X-Content-Type-Options").Should()
            .Equal("nosniff");
        response.Headers.GetValues("Referrer-Policy").Should()
            .Equal("no-referrer");
    }

    [Test]
    public async Task Swagger_Path_Gets_Relaxed_CSP()
    {
        // Act
        var response = await _client.GetAsync("/swagger/index.html");

        // Assert
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        csp.Should().Contain("'self'");
        csp.Should().Contain("'unsafe-inline'");
        csp.Should().NotBe("default-src 'none'; frame-ancestors 'none'");

        response.Headers.GetValues("X-Content-Type-Options").Should()
            .Equal("nosniff");
    }
}


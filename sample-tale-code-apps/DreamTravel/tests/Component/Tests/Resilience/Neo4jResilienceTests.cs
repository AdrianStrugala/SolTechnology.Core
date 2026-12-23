using System.Net;
using System.Text.Json;
using FluentAssertions;
using SolTechnology.Core.HTTP;

namespace DreamTravel.FunctionalTests.Tests.Resilience;

/// <summary>
/// Fault-injection tests verifying API behaviour when the Neo4j graph database is unreachable.
/// </summary>
public sealed class Neo4jResilienceTests
{
    private HttpClient _apiClient = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
    }

    [Test]
    public async Task Neo4j_Unavailable_ProjectsNodesReturns500ProblemDetails()
    {
        // Act
        using var response = await _apiClient
            .CreateRequest("/api/projects/nodes")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .Get();
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        JsonDocument.Parse(body).RootElement.GetProperty("status").GetInt32().Should().Be(500);
    }
}

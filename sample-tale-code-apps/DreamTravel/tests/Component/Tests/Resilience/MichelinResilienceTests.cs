using DreamTravel.Domain.Cities;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.GeolocationDataClients.GoogleApi;
using DreamTravel.GeolocationDataClients.MichelinApi;
using DreamTravel.Queries.CalculateBestPath;
using FluentAssertions;
using SolTechnology.Core.HTTP;
using SolTechnology.Core.HTTP.Testing;

namespace DreamTravel.FunctionalTests.Tests.Resilience;

/// <summary>
/// Fault-injection tests for <see cref="IMichelinHTTPClient"/> verifying that toll-cost lookup
/// failures degrade gracefully to free roads without failing route calculation.
/// </summary>
public sealed class MichelinResilienceTests
{
    private HttpClient _apiClient = null!;
    private WireMockFixture _wireMockFixture = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
        _wireMockFixture = ComponentTestsFixture.WireMockFixture;
    }

    [Test]
    public async Task Michelin_Returns500_CalculateBestPathFallsBackToFreeRoads()
    {
        // Arrange — unique coordinates isolate Michelin 500 stubs from tests expecting 200.
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var latOffset = Math.Round(Random.Shared.NextDouble(), 4);
        var cities = new List<City>
        {
            new() { Name = $"FallbackA-{suffix}", Latitude = 60.1 + latOffset, Longitude = 10.1, Country = "Poland" },
            new() { Name = $"FallbackB-{suffix}", Latitude = 61.1 + latOffset, Longitude = 11.1, Country = "Italy" },
            new() { Name = $"FallbackC-{suffix}", Latitude = 62.1 + latOffset, Longitude = 12.1, Country = "Austria" },
            new() { Name = $"FallbackD-{suffix}", Latitude = 63.1 + latOffset, Longitude = 13.1, Country = "Spain" }
        };

        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetDurationMatrixByFreeRoad(cities))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.FreeDistanceMatrix));
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetDurationMatrixByTollRoad(cities))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.TollDistanceMatrix));

        for (var i = 0; i < cities.Count; i++)
        {
            for (var j = 0; j < cities.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var origin = cities[i];
                var destination = cities[j];
                _wireMockFixture.Fake<IMichelinHTTPClient>()
                    .WithRequest(x => x.DownloadCostBetweenTwoCities(origin, destination))
                    .WithResponse(x => x.WithStatusCode(500));
            }
        }

        // Act
        var result = await _apiClient
            .CreateRequest("/api/CalculateBestPath")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { Cities = cities })
            .Post<CalculateBestPathResult>();

        // Assert
        result.Should().NotBeNull();
        result.BestPaths.Should().HaveCount(3);
        result.BestPaths.Should().OnlyContain(p => p.OptimalCost == 0);
    }
}

using DreamTravel.Domain.Cities;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.GeolocationDataClients.GoogleApi;
using DreamTravel.Sql;
using DreamTravel.Sql.QueryBuilders;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SolTechnology.Core.HTTP;
using SolTechnology.Core.HTTP.Testing;
using SolTechnology.Core.Testing;

namespace DreamTravel.FunctionalTests.Tests.Concurrency;

/// <summary>
/// Verifies that concurrent and sequential city searches do not duplicate database rows or lose
/// search-count increments in the Hangfire worker.
/// </summary>
public sealed class CitySearchConcurrencyTests
{
    private HttpClient _apiClient = null!;
    private IServiceProvider _workerServices = null!;
    private WireMockFixture _wireMockFixture = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
        _workerServices = ComponentTestsFixture.WorkerFixture.TestServer.Services;
        _wireMockFixture = ComponentTestsFixture.WireMockFixture;
    }

    [Test]
    public async Task ConcurrentSearchesForSameNewCity_PersistsSingleCityRowWithExactSearchCount()
    {
        // Arrange
        const int concurrentRequests = 10;
        var city = new City
        {
            Name = $"ConcurrentCity-{Guid.NewGuid().ToString("N")[..8]}",
            Latitude = Math.Round(30 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(30 + Random.Shared.NextDouble(), 4),
            Country = "Poland"
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(city.Name))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        var tasks = Enumerable.Range(0, concurrentRequests)
            .Select(_ => _apiClient
                .CreateRequest("/api/FindCityByName")
                .WithHeader("X-API-KEY", "<SECRET>")
                .WithHeader("X-API-VERSION", "2.0")
                .WithBody(new { city.Name })
                .Post<City>());
        var responses = await Task.WhenAll(tasks);

        var rows = await Retry.Until(
            async () =>
            {
                await using var scope = _workerServices.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<DreamTripsDbContext>();
                return await db.Cities
                    .Include(c => c.Statistics)
                    .Include(c => c.AlternativeNames)
                    .WhereCoordinates(city.Latitude, city.Longitude)
                    .ToListAsync();
            },
            list => list.Sum(c => c.Statistics.Sum(s => s.SearchCount)) >= concurrentRequests,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromMilliseconds(250));

        // Assert
        responses.Should().OnlyContain(r => r.Name == city.Name);
        rows.Should().ContainSingle("concurrent searches must not insert duplicate City rows");
        rows[0].Statistics.Sum(s => s.SearchCount).Should().Be(concurrentRequests);
        rows[0].AlternativeNames.Select(a => a.AlternativeName).Should().ContainSingle(city.Name);
    }

    [Test]
    public async Task SequentialSearchesForSameCity_ServesFromDatabaseAfterFirstSaveAndIncrementsCount()
    {
        // Arrange
        var city = new City
        {
            Name = $"SequentialCity-{Guid.NewGuid().ToString("N")[..8]}",
            Latitude = Math.Round(31 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(31 + Random.Shared.NextDouble(), 4),
            Country = "Poland"
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(city.Name))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        for (var expectedCount = 1; expectedCount <= 3; expectedCount++)
        {
            await _apiClient
                .CreateRequest("/api/FindCityByName")
                .WithHeader("X-API-KEY", "<SECRET>")
                .WithHeader("X-API-VERSION", "2.0")
                .WithBody(new { city.Name })
                .Post<City>();

            var target = expectedCount;
            await Retry.Until(
                async () =>
                {
                    await using var scope = _workerServices.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<DreamTripsDbContext>();
                    return await db.Cities
                        .Include(c => c.Statistics)
                        .WhereCoordinates(city.Latitude, city.Longitude)
                        .FirstOrDefaultAsync();
                },
                stored => stored is not null && stored.Statistics.Sum(s => s.SearchCount) == target,
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMilliseconds(200));
        }

        // Assert
        await using var assertScope = _workerServices.CreateAsyncScope();
        var assertDb = assertScope.ServiceProvider.GetRequiredService<DreamTripsDbContext>();
        var finalCity = await assertDb.Cities
            .Include(c => c.Statistics)
            .WhereCoordinates(city.Latitude, city.Longitude)
            .SingleAsync();
        finalCity.Statistics.Sum(s => s.SearchCount).Should().Be(3);
        _wireMockFixture.LogEntries.Count(e => e.RequestMessage!.Url.Contains(city.Name))
            .Should().Be(1, "once saved to SQL, subsequent searches must not hit Google again");
    }
}

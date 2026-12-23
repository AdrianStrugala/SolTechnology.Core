using DreamTravel.Queries.GetSearchStatistics;
using DreamTravel.Sql;
using DreamTravel.Sql.DbModels;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SolTechnology.Core.AUID;
using SolTechnology.Core.HTTP;

namespace DreamTravel.FunctionalTests.Trips;

public class StatisticsTests
{
    private HttpClient _apiClient = null!;
    private IServiceProvider _workerServices = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
        _workerServices = ComponentTestsFixture.WorkerFixture.TestServer.Services;
    }

    [Test]
    public async Task Get_Countries_Statistics()
    {
        // Arrange — unique country names and coordinates isolate this test without resetting SQL.
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var polska = $"Polska-{suffix}";
        var germany = $"Germany-{suffix}";

        var cities = new List<CityEntity>
        {
            new()
            {
                CityId = Auid.New("CTY"),
                Latitude = Math.Round(70 + Random.Shared.NextDouble(), 4),
                Longitude = Math.Round(20 + Random.Shared.NextDouble(), 4),
                Country = polska,
                AlternativeNames = new()
                {
                    new() { AlternativeName = $"Warszawa-{suffix}" }
                },
                Statistics = new()
                {
                    new() { SearchCount = 3 }
                }
            },
            new()
            {
                CityId = Auid.New("CTY"),
                Latitude = Math.Round(71 + Random.Shared.NextDouble(), 4),
                Longitude = Math.Round(21 + Random.Shared.NextDouble(), 4),
                Country = polska,
                Statistics = new()
                {
                    new() { SearchCount = 2 }
                }
            },
            new()
            {
                CityId = Auid.New("CTY"),
                Latitude = Math.Round(72 + Random.Shared.NextDouble(), 4),
                Longitude = Math.Round(22 + Random.Shared.NextDouble(), 4),
                Country = germany,
                Statistics = new()
                {
                    new() { SearchCount = 2 }
                }
            }
        };

        await using (var scope = _workerServices.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<DreamTripsDbContext>();
            await dbContext.Cities.AddRangeAsync(cities);
            await dbContext.SaveChangesAsync();
        }

        // Act
        var apiResponse = await _apiClient
            .CreateRequest("/api/statistics/countries")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .Get<GetSearchStatisticsResult>();

        // Assert
        apiResponse.Should().NotBeNull();

        var polskaStats = apiResponse.CountryStatistics.Single(c => c.Country == polska);
        polskaStats.TotalSearchCount.Should().Be(5);

        var germanyStats = apiResponse.CountryStatistics.Single(c => c.Country == germany);
        germanyStats.TotalSearchCount.Should().Be(2);
    }
}

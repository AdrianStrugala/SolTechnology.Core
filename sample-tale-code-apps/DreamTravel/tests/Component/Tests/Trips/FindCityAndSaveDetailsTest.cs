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

namespace DreamTravel.FunctionalTests.Trips;

public class FindCityAndSaveDetailsTest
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
    public async Task Search_and_store_details()
    {
        // Arrange
        City city = new()
        {
            Name = $"Wrocław-{Guid.NewGuid().ToString("N")[..8]}",
            Latitude = Math.Round(40 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(15 + Random.Shared.NextDouble(), 4),
            Country = "Poland"
        };

        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(city.Name))
            .WithResponse(x => x
                .WithSuccess()
                .WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        var apiResponse = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { city.Name })
            .Post<City>();

        var storedCity = await Retry.Until(
            async () =>
            {
                await using var scope = _workerServices.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<DreamTripsDbContext>();
                return await db.Cities
                    .Include(c => c.AlternativeNames)
                    .Include(c => c.Statistics)
                    .WhereName(city.Name)
                    .FirstOrDefaultAsync();
            },
            cityDetails => cityDetails != null,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromMilliseconds(250));

        // Assert
        apiResponse.Should().BeEquivalentTo(city);
        storedCity.Should().NotBeNull();
        storedCity!.AlternativeNames.Select(x => x.AlternativeName).Should().Contain(city.Name);
        storedCity.Country.Should().Be("Poland");
        storedCity.Statistics.Sum(s => s.SearchCount).Should().Be(1);
    }
}


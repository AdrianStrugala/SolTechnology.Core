using System.Net;
using System.Text.Json;
using DreamTravel.Domain.Cities;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.GeolocationDataClients.GoogleApi;
using DreamTravel.Queries.CalculateBestPath;
using FluentAssertions;
using SolTechnology.Core.HTTP;
using SolTechnology.Core.HTTP.Testing;

namespace DreamTravel.FunctionalTests.Trips
{
    public class CalculateBestPathFeatureTest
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
        public async Task FindsOptimalPath()
        {
            // Given: a list of cities
            var cities = new List<City>
            {
                new() { Name = "Wroclaw", Latitude = 51.107883, Longitude = 17.038538, Country = "Poland" },
                new() { Name = "Firenze", Latitude = 43.769562, Longitude = 11.255814, Country = "Italy" },
                new() { Name = "Vienna", Latitude = 48.210033, Longitude = 16.363449, Country = "Austria" },
                new() { Name = "Barcelona", Latitude = 41.390205, Longitude = 2.154007, Country = "Spain" }
            };

            // Given: stubbed Google geocoding, distance matrix, and Michelin toll APIs
            foreach (var city in cities)
            {
                _wireMockFixture.Fake<IGoogleHTTPClient>()
                    .WithRequest(x => x.GetLocationOfCity(city.Name))
                    .WithResponse(x => x
                        .WithSuccess()
                        .WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));
            }

            _wireMockFixture.Fake<IGoogleHTTPClient>()
                .WithRequest(x => x.GetDurationMatrixByFreeRoad(cities))
                .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.FreeDistanceMatrix));

            _wireMockFixture.Fake<IGoogleHTTPClient>()
                .WithRequest(x => x.GetDurationMatrixByTollRoad(cities))
                .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.TollDistanceMatrix));

            MichelinFakeApi.StubAllPairs(_wireMockFixture, cities, tollCostEur: 5);

            // When: user searches for the location of each city
            foreach (var city in cities)
            {
                var findCityByNameResponse = await _apiClient
                    .CreateRequest("/api/FindCityByName")
                    .WithHeader("X-API-KEY", "<SECRET>")
                    .WithHeader("X-API-VERSION", "2.0")
                    .WithBody(new { city.Name })
                    .Post<City>();

                findCityByNameResponse.Should().BeEquivalentTo(city);
            }

            // And: user requests the best path between them
            var apiResponse = await _apiClient
                .CreateRequest("/api/CalculateBestPath")
                .WithHeader("X-API-KEY", "<SECRET>")
                .WithHeader("X-API-VERSION", "2.0")
                .WithBody(new { Cities = cities })
                .Post<CalculateBestPathResult>();

            // Then: returned path is optimal and selects profitable toll roads
            apiResponse.Should().NotBeNull();
            var paths = apiResponse.BestPaths;

            paths[0].StartingCity.Name.Should().Be("Wroclaw");
            paths[0].StartingCity.Country.Should().Be("Poland");
            paths[0].EndingCity.Name.Should().Be("Vienna");
            paths[0].EndingCity.Country.Should().Be("Austria");

            paths[1].StartingCity.Name.Should().Be("Vienna");
            paths[1].StartingCity.Country.Should().Be("Austria");
            paths[1].EndingCity.Name.Should().Be("Firenze");
            paths[1].EndingCity.Country.Should().Be("Italy");

            paths[2].StartingCity.Name.Should().Be("Firenze");
            paths[2].StartingCity.Country.Should().Be("Italy");
            paths[2].EndingCity.Name.Should().Be("Barcelona");
            paths[2].EndingCity.Country.Should().Be("Spain");

            paths.Should().Contain(p => p.OptimalCost > 0, "profitable toll roads from Michelin must be selected");
        }

        [TestCase(0)]
        [TestCase(1)]
        public async Task CalculateBestPath_FewerThanTwoCities_ReturnsValidationProblemDetails(int cityCount)
        {
            // Arrange
            var cities = Enumerable.Range(0, cityCount)
                .Select(i => new City { Name = $"City{i}", Latitude = 50 + i, Longitude = 17 + i, Country = "Poland" })
                .ToList();

            // Act
            using var response = await _apiClient
                .CreateRequest("/api/CalculateBestPath")
                .WithHeader("X-API-KEY", "<SECRET>")
                .WithHeader("X-API-VERSION", "2.0")
                .WithBody(new { Cities = cities })
                .Post();
            var body = await response.Content.ReadAsStringAsync();

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var problem = JsonDocument.Parse(body).RootElement;
            problem.GetProperty("status").GetInt32().Should().Be(400);
            problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).Should().Contain("Cities");
        }
    }
}

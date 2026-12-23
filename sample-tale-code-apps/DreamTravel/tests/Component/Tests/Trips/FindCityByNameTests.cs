using System.Net;
using System.Text.Json;
using DreamTravel.Domain.Cities;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.GeolocationDataClients.GoogleApi;
using FluentAssertions;
using SolTechnology.Core.HTTP;
using SolTechnology.Core.HTTP.Testing;

namespace DreamTravel.FunctionalTests.Trips;

public class FindCityByNameTests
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
    public async Task FindCityByName_UnknownCity_ReturnsNotFoundProblemDetails()
    {
        // Arrange
        var name = "Unknown" + Guid.NewGuid().ToString("N")[..8];
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(name))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.ZeroResultsResponse));

        // Act
        using var response = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { Name = name })
            .Post();
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = JsonDocument.Parse(body).RootElement;
        problem.GetProperty("status").GetInt32().Should().Be(404);
        problem.GetProperty("title").GetString().Should().Be($"City [{name}] was not found");
    }

    [Test]
    public async Task FindCityByName_NameWithAmpersand_EscapesQueryParameterAndReturnsCity()
    {
        // Arrange
        var city = new City
        {
            Name = $"Brighton & Hove {Guid.NewGuid().ToString("N")[..6]}",
            Latitude = Math.Round(41 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(1 + Random.Shared.NextDouble(), 4),
            Country = "United Kingdom"
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(city.Name))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        var result = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { city.Name })
            .Post<City>();

        // Assert
        result.Should().BeEquivalentTo(city);
    }

    [Test]
    public async Task FindCityByName_NameExceedingColumnLimit_ReturnsValidationProblemDetails()
    {
        // Arrange
        var oversizedName = new string('A', 101);

        // Act
        using var response = await _apiClient
            .CreateRequest("/api/FindCityByName")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { Name = oversizedName })
            .Post();
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = JsonDocument.Parse(body).RootElement;
        problem.GetProperty("status").GetInt32().Should().Be(400);
        problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).Should().Contain("Name");
    }

    [Test]
    public async Task FindCityByCoordinates_KnownCoordinates_ReverseGeocodesViaGoogle()
    {
        // Arrange
        var city = new City
        {
            Name = $"Krakow-{Guid.NewGuid().ToString("N")[..8]}",
            Latitude = Math.Round(42 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(19 + Random.Shared.NextDouble(), 4),
            Country = "Poland"
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetNameOfCity(new City { Latitude = city.Latitude, Longitude = city.Longitude }))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));

        // Act
        var result = await _apiClient
            .CreateRequest("/api/FindCityByCoordinates")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { Lat = city.Latitude, Lng = city.Longitude })
            .Post<City>();

        // Assert
        result.Name.Should().Be(city.Name);
        result.Country.Should().Be("Poland");
        result.Latitude.Should().Be(city.Latitude);
        result.Longitude.Should().Be(city.Longitude);
    }
}

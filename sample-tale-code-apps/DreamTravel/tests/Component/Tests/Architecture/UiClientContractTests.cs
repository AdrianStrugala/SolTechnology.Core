extern alias ui;

using DreamTravel.Domain.Cities;
using DreamTravel.FunctionalTests.FakeApis;
using DreamTravel.GeolocationDataClients.GoogleApi;
using FluentAssertions;
using SolTechnology.Core.HTTP.Testing;
using UiTspService = ui::DreamTravel.Ui.Services.TspService;

namespace DreamTravel.FunctionalTests.Tests.Architecture;

/// <summary>
/// Drives the real Blazor UI <see cref="UiTspService"/> against the in-memory DreamTravel API so
/// route paths, headers, and JSON wire shapes cannot drift apart silently.
/// </summary>
public sealed class UiClientContractTests
{
    private WireMockFixture _wireMockFixture = null!;

    [SetUp]
    public void Setup()
    {
        _wireMockFixture = ComponentTestsFixture.WireMockFixture;
    }

    private static UiTspService CreateUiTspService()
    {
        var client = new HttpClient(ComponentTestsFixture.ApiFixture.TestServer.CreateHandler())
        {
            BaseAddress = new Uri("http://localhost")
        };
        client.DefaultRequestHeaders.Add("X-Api-Key", "<SECRET>");
        client.DefaultRequestHeaders.Add("X-API-VERSION", "2.0");
        return new UiTspService(client);
    }

    [Test]
    public async Task TspService_FindCityByName_RoundTripsAgainstRealApi()
    {
        // Arrange
        var city = new City
        {
            Name = $"Gdansk-{Guid.NewGuid().ToString("N")[..8]}",
            Latitude = Math.Round(20 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(20 + Random.Shared.NextDouble(), 4),
            Country = "Poland"
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(city.Name))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));
        var sut = CreateUiTspService();

        // Act
        var result = await sut.FindCityByNameAsync(city.Name);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeEquivalentTo(city);
    }

    [Test]
    public async Task TspService_FindCityByName_UnknownCity_ReturnsFailureWithServerMessage()
    {
        // Arrange
        var name = $"Atlantis-{Guid.NewGuid().ToString("N")[..8]}";
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetLocationOfCity(name))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.ZeroResultsResponse));
        var sut = CreateUiTspService();

        // Act
        var result = await sut.FindCityByNameAsync(name);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error!.Message.Should().Contain(name);
    }

    [Test]
    public async Task TspService_FindCityByCoordinates_RoundTripsAgainstRealApi()
    {
        // Arrange
        var city = new City
        {
            Name = $"Poznan-{Guid.NewGuid().ToString("N")[..8]}",
            Latitude = Math.Round(21 + Random.Shared.NextDouble(), 4),
            Longitude = Math.Round(21 + Random.Shared.NextDouble(), 4),
            Country = "Poland"
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetNameOfCity(new City { Latitude = city.Latitude, Longitude = city.Longitude }))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.BuildGeocodingResponse(city)));
        var sut = CreateUiTspService();

        // Act
        var result = await sut.FindCityByCoordinatesAsync(city.Latitude, city.Longitude);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.Name.Should().Be(city.Name);
        result.Data.Country.Should().Be("Poland");
    }

    [Test]
    public async Task TspService_CalculateBestPath_RoundTripsAgainstRealApi()
    {
        // Arrange
        var cities = new List<City>
        {
            new() { Name = "Wroclaw", Latitude = 51.107883, Longitude = 17.038538, Country = "Poland" },
            new() { Name = "Firenze", Latitude = 43.769562, Longitude = 11.255814, Country = "Italy" },
            new() { Name = "Vienna", Latitude = 48.210033, Longitude = 16.363449, Country = "Austria" },
            new() { Name = "Barcelona", Latitude = 41.390205, Longitude = 2.154007, Country = "Spain" }
        };
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetDurationMatrixByFreeRoad(cities))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.FreeDistanceMatrix));
        _wireMockFixture.Fake<IGoogleHTTPClient>()
            .WithRequest(x => x.GetDurationMatrixByTollRoad(cities))
            .WithResponse(x => x.WithSuccess().WithBody(GoogleFakeApi.TollDistanceMatrix));
        MichelinFakeApi.StubAllPairs(_wireMockFixture, cities, tollCostEur: 5);
        var sut = CreateUiTspService();

        // Act
        var result = await sut.CalculateBestPathAsync(cities);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.BestPaths.Should().HaveCount(3);
        result.Data.BestPaths[0].StartingCity.Name.Should().Be("Wroclaw");
        result.Data.BestPaths[0].EndingCity.Name.Should().Be("Vienna");
    }
}

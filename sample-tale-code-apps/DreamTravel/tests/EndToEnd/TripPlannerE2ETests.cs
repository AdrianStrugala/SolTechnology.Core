using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace DreamTravel.E2E.Tests;

/// <summary>
/// Browser end-to-end tests driving the real Blazor WebAssembly UI against the real DreamTravel API
/// and SQL Server container, with upstream Google/Michelin APIs stubbed in WireMock.
/// </summary>
[TestFixture]
public sealed class TripPlannerE2ETests : PageTest
{
    private const string GoogleMapsStubJs = """
        window.google = {
          maps: {
            SymbolPath: { CIRCLE: 0 },
            TravelMode: { DRIVING: 'DRIVING' },
            Map: class {
              constructor() {}
              setCenter() {}
              fitBounds() {}
              addListener() {}
            },
            Marker: class {
              constructor(opts) { this._pos = opts?.position || { lat: 0, lng: 0 }; }
              getPosition() { return this._pos; }
              setMap() {}
              setIcon() {}
              addListener() {}
            },
            Polyline: class {
              setMap() {}
              addListener() {}
            },
            InfoWindow: class {
              setContent() {}
              setPosition() {}
              open() {}
              close() {}
            },
            LatLngBounds: class {
              extend() {}
            },
            DirectionsService: class {
              route(req, cb) { cb({ routes: [] }, 'OK'); }
            },
            DirectionsRenderer: class {
              setMap() {}
              setDirections() {}
            }
          }
        };
        """;

    private List<string> _pageErrors = null!;

    [SetUp]
    public async Task SetUpBrowserRoutes()
    {
        E2ETestFixture.WireMockFixture.Reset();
        _pageErrors = [];
        Page.PageError += (_, error) => _pageErrors.Add(error);

        var uiAppSettings = JsonSerializer.Serialize(new
        {
            ApiBaseUrl = E2ETestFixture.ApiUrl,
            Authentication = new { ApiKey = E2ETestFixture.ApiKey },
            GoogleMaps = new { ApiKey = "e2e-test-key" }
        });

        await Page.RouteAsync("**/appsettings*.json", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = uiAppSettings
        }));

        await Page.RouteAsync("https://maps.googleapis.com/**", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/javascript",
            Body = GoogleMapsStubJs
        }));
    }

    [Test]
    public async Task HomePage_DisplaysToolCards_AndNavigatesToTripPlanner()
    {
        // Act
        await Page.GotoAsync(E2ETestFixture.UiUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

        // Assert
        await Expect(Page.GetByText("Welcome to DreamTravel!")).ToBeVisibleAsync(new() { Timeout = 20000 });
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "City Architect" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Trip Planner" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Flow" })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Open Trip Planner" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/tsp-map$"));
        await Expect(Page.Locator("#city-input-0")).ToBeVisibleAsync(new() { Timeout = 15000 });
        _pageErrors.Should().BeEmpty();
    }

    [Test]
    public async Task TripPlanner_SearchTwoCitiesAndCalculateRoute_DisplaysTotalTimeAndCost()
    {
        // Arrange
        StubCity("Wroclaw", 51.107883, 17.038538, "Poland");
        StubCity("Vienna", 48.210033, 16.363449, "Austria");
        StubTwoCityDistanceMatrices(freeSeconds: 21600, tollSeconds: 10800);
        StubMichelinCosts(tollCostCents: 1000);

        // Act
        await Page.GotoAsync($"{E2ETestFixture.UiUrl}/tsp-map", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });

        var firstInput = Page.Locator("#city-input-0");
        await Expect(firstInput).ToBeVisibleAsync(new() { Timeout = 20000 });
        await firstInput.FillAsync("Wroclaw");
        await firstInput.PressAsync("Enter");

        var secondInput = Page.Locator("#city-input-1");
        await Expect(secondInput).ToBeVisibleAsync(new() { Timeout = 15000 });
        await secondInput.FillAsync("Vienna");
        await secondInput.PressAsync("Enter");

        var calculateButton = Page.Locator("[data-action='run-tsp']");
        await Expect(calculateButton).ToBeEnabledAsync(new() { Timeout = 15000 });
        await calculateButton.ClickAsync();

        // Assert
        await Expect(Page.GetByText("TSP calculation completed!")).ToBeVisibleAsync(new() { Timeout = 15000 });
        await Expect(Page.GetByText("3:00:00")).ToBeVisibleAsync(new() { Timeout = 10000 });
        await Expect(Page.GetByText("74.60 DKK")).ToBeVisibleAsync(new() { Timeout = 10000 });
        _pageErrors.Should().BeEmpty();
    }

    private static void StubCity(string name, double lat, double lng, string country)
    {
        var body = $$"""
            {
              "results": [
                {
                  "address_components": [
                    { "long_name": "{{name}}", "short_name": "{{name}}", "types": ["locality", "political"] },
                    { "long_name": "{{country}}", "short_name": "{{country[..2].ToUpperInvariant()}}", "types": ["country", "political"] }
                  ],
                  "formatted_address": "{{name}}, {{country}}",
                  "geometry": { "location": { "lat": {{lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "lng": {{lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}} } }
                }
              ],
              "status": "OK"
            }
            """;

        E2ETestFixture.WireMockStartup.WireMockServer
            .Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/geocode/json"))
                .WithParam("address", name)
                .WithParam("key", "googleKey"))
            .RespondWith(Response.Create()
                .WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/json")
                .WithBody(body));
    }

    private static void StubTwoCityDistanceMatrices(int freeSeconds, int tollSeconds)
    {
        var server = E2ETestFixture.WireMockStartup.WireMockServer;

        server.Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/distancematrix/json"))
                .WithParam("avoid", "tolls")
                .WithParam("key", "googleKey"))
            .RespondWith(Response.Create()
                .WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/json")
                .WithBody(BuildTwoByTwoMatrix(freeSeconds)));

        server.Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/google/maps/api/distancematrix/json"))
                .WithParam("key", "googleKey"))
            .AtPriority(10)
            .RespondWith(Response.Create()
                .WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/json")
                .WithBody(BuildTwoByTwoMatrix(tollSeconds)));
    }

    private static void StubMichelinCosts(int tollCostCents)
    {
        var xml = $"""
            <response>
              <iti>
                <header>
                  <summaries>
                    <summary>
                      <tollCost><car>{tollCostCents}</car></tollCost>
                      <CCZCost><car>0</car></CCZCost>
                    </summary>
                  </summaries>
                </header>
              </iti>
            </response>
            """;

        E2ETestFixture.WireMockStartup.WireMockServer
            .Given(Request.Create().UsingGet()
                .WithPath(new WildcardMatcher("/michelin/apir/1/route.xml/fra")))
            .RespondWith(Response.Create()
                .WithStatusCode(HttpStatusCode.OK)
                .WithHeader("Content-Type", "application/xml")
                .WithBody(xml));
    }

    private static string BuildTwoByTwoMatrix(int durationSeconds) => $$"""
        {
          "rows": [
            { "elements": [ { "duration": { "value": 0 }, "status": "OK" }, { "duration": { "value": {{durationSeconds}} }, "status": "OK" } ] },
            { "elements": [ { "duration": { "value": {{durationSeconds}} }, "status": "OK" }, { "duration": { "value": 0 }, "status": "OK" } ] }
          ],
          "status": "OK"
        }
        """;
}

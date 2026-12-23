using System.Globalization;
using DreamTravel.Domain.Cities;
using DreamTravel.GeolocationDataClients.MichelinApi;
using SolTechnology.Core.HTTP.Testing;
using SolTechnology.Core.HTTP.Testing.Faker;
using WireMock.Matchers;
using WireMock.RequestBuilders;

namespace DreamTravel.FunctionalTests.FakeApis;

/// <summary>
/// WireMock fake for <see cref="IMichelinHTTPClient"/> route toll cost lookups.
/// </summary>
public sealed class MichelinFakeApi : FakeApiBase, IMichelinHTTPClient
{
    private const string BaseUrl = "michelin";

    public Task<(double, double)> DownloadCostBetweenTwoCities(City origin, City destination)
    {
        var originLng = origin.Longitude.ToString(CultureInfo.InvariantCulture);
        var originLat = origin.Latitude.ToString(CultureInfo.InvariantCulture);
        var destLng = destination.Longitude.ToString(CultureInfo.InvariantCulture);
        var destLat = destination.Latitude.ToString(CultureInfo.InvariantCulture);

        // WireMock splits ';' in query strings into a valueless key, so match the full URL with query intact.
        var request = Request
            .Create()
            .UsingGet()
            .WithUrl(new WildcardMatcher(
                $"*/{BaseUrl}/apir/1/route.xml/fra?steps=1:e:{originLng}:{originLat};1:e:{destLng}:{destLat}&authkey=michelinKey"));

        Provider = BuildRequest(request);

        return Task.FromResult((0d, 0d));
    }

    public static string BuildRouteCostResponse(double tollCostEur, double vignetteCostEur = 0)
    {
        var tollCents = (int)Math.Round(tollCostEur * 100);
        var vignetteCents = (int)Math.Round(vignetteCostEur * 100);

        return $"""
            <response>
              <iti>
                <header>
                  <summaries>
                    <summary>
                      <tollCost><car>{tollCents}</car></tollCost>
                      <CCZCost><car>{vignetteCents}</car></CCZCost>
                    </summary>
                  </summaries>
                </header>
              </iti>
            </response>
            """;
    }

    public static void StubAllPairs(
        WireMockFixture wireMock,
        IReadOnlyList<City> cities,
        double tollCostEur = 0,
        double vignetteCostEur = 0)
    {
        var body = BuildRouteCostResponse(tollCostEur, vignetteCostEur);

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
                wireMock.Fake<IMichelinHTTPClient>()
                    .WithRequest(x => x.DownloadCostBetweenTwoCities(origin, destination))
                    .WithResponse(x => x.WithSuccess().WithHeader("Content-Type", "application/xml").WithBody(body));
            }
        }
    }
}

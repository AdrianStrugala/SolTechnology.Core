namespace DreamTravel.FunctionalTests.Infrastructure;

/// <summary>
/// Fails any outbound HTTP call that leaves loopback so component tests never hit external networks.
/// </summary>
public sealed class EgressGuardHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri;
        if (uri is not null && !IsLoopback(uri))
        {
            throw new InvalidOperationException(
                $"Component tests must not make external HTTP calls. Blocked [{request.Method}] [{uri.GetLeftPart(UriPartial.Path)}]. " +
                "Route this client to WireMockFixture instead.");
        }

        return base.SendAsync(request, cancellationToken);
    }

    private static bool IsLoopback(Uri uri) =>
        uri.IsLoopback ||
        uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase);
}

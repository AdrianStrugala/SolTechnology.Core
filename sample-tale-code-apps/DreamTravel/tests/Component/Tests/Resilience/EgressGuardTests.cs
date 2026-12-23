using DreamTravel.FunctionalTests.Infrastructure;
using FluentAssertions;

namespace DreamTravel.FunctionalTests.Tests.Resilience;

/// <summary>
/// Verifies <see cref="EgressGuardHandler"/> blocks any outbound HTTP request targeting a non-loopback host.
/// </summary>
public sealed class EgressGuardTests
{
    [Test]
    public async Task EgressGuard_ExternalHost_ThrowsBeforeLeavingProcess()
    {
        // Arrange
        using var handler = new EgressGuardHandler { InnerHandler = new HttpClientHandler() };
        using var client = new HttpClient(handler);

        // Act
        var act = async () => await client.GetAsync("https://example.com/should-be-blocked");

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Component tests must not make external HTTP calls*");
    }
}

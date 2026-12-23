using System.Net;
using FluentAssertions;
using SolTechnology.Core.HTTP;
using SolTechnology.Core.Tale.Api;
using SolTechnology.Core.Tale.Models;

namespace DreamTravel.FunctionalTests.Tests.Concurrency;

/// <summary>
/// Verifies idempotency key deduplication on workflow start and concurrent resume safety.
/// </summary>
public sealed class WorkflowIdempotencyTests
{
    private HttpClient _apiClient = null!;

    [SetUp]
    public void Setup()
    {
        _apiClient = ComponentTestsFixture.ApiFixture.ServerClient;
    }

    [Test]
    public async Task StartStory_DuplicateIdempotencyKey_ReturnsSameTaleInstance()
    {
        // Arrange
        var idempotencyKey = "idem-" + Guid.NewGuid().ToString("N");

        // Act
        var first = await _apiClient
            .CreateRequest("/api/dreamtravel/tale/SampleOrderWorkflowTale/start")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithHeader("Idempotency-Key", idempotencyKey)
            .WithBody(new { OrderId = "ORD-1", Quantity = 3 })
            .Post<TaleInstanceDto>();

        var second = await _apiClient
            .CreateRequest("/api/dreamtravel/tale/SampleOrderWorkflowTale/start")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithHeader("Idempotency-Key", idempotencyKey)
            .WithBody(new { OrderId = "ORD-1", Quantity = 3 })
            .Post<TaleInstanceDto>();

        // Assert
        first.TaleId.Should().NotBeNullOrEmpty();
        second.TaleId.Should().Be(first.TaleId);
        second.Status.Should().Be(TaleStatus.WaitingForInput);
    }

    [Test]
    public async Task ResumeStory_ConcurrentRequests_CompletesCleanlyWithoutCorruption()
    {
        // Arrange
        var started = await _apiClient
            .CreateRequest("/api/dreamtravel/tale/SampleOrderWorkflowTale/start")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .WithBody(new { OrderId = "ORD-RACE", Quantity = 5 })
            .Post<TaleInstanceDto>();

        // Act
        var resumeTasks = Enumerable.Range(0, 5)
            .Select(_ => _apiClient
                .CreateRequest($"/api/dreamtravel/tale/{started.TaleId}")
                .WithHeader("X-API-KEY", "<SECRET>")
                .WithHeader("X-API-VERSION", "2.0")
                .WithBody(new { Name = "Adus", Address = "Wroclaw" })
                .Post());
        var responses = await Task.WhenAll(resumeTasks);

        var finalState = await _apiClient
            .CreateRequest($"/api/dreamtravel/tale/{started.TaleId}")
            .WithHeader("X-API-KEY", "<SECRET>")
            .WithHeader("X-API-VERSION", "2.0")
            .Get<TaleInstanceDto>();

        // Assert
        responses.Should().Contain(r => r.IsSuccessStatusCode);
        foreach (var response in responses)
        {
            if (!response.IsSuccessStatusCode)
            {
                // Losing concurrent callers get a clean conflict/error, never corrupting state.
                response.StatusCode.Should().BeOneOf(HttpStatusCode.Conflict, HttpStatusCode.BadRequest, HttpStatusCode.InternalServerError);
            }

            response.Dispose();
        }

        finalState.Status.Should().Be(TaleStatus.Completed);
        finalState.TaleId.Should().Be(started.TaleId);
    }
}

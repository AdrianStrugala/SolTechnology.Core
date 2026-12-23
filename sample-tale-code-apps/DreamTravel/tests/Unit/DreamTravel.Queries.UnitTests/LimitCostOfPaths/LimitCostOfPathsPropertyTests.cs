using DreamTravel.Queries.LimitCostOfPaths;
using FluentAssertions;
using Path = DreamTravel.Domain.Paths.Path;

namespace DreamTravel.Queries.UnitTests.LimitCostOfPaths;

/// <summary>
/// Property-based tests asserting cost-cap, ordering, road-selection, and immutability invariants
/// across randomized inputs for <see cref="LimitCostOfPathsHandler"/>.
/// </summary>
[TestFixture]
public sealed class LimitCostOfPathsPropertyTests
{
    private readonly LimitCostOfPathsHandler _sut = new();

    [Test]
    public async Task Handle_RandomizedTollRoadInputs_AlwaysSatisfiesBudgetOrderingAndImmutabilityInvariants()
    {
        // Arrange
        var random = new Random(4242);

        // Act & Assert
        for (var trial = 0; trial < 100; trial++)
        {
            var pathCount = random.Next(1, 15);
            var costLimit = random.Next(0, 200);
            var inputPaths = Enumerable.Range(0, pathCount)
                .Select(index => new Path
                {
                    Index = index,
                    Goal = random.NextDouble() * 100,
                    Cost = random.Next(0, 60),
                    VinietaCost = 0,
                    TollDistance = random.Next(10, 500),
                    FreeDistance = random.Next(10, 800),
                    OptimalCost = -99,
                    OptimalDistance = -99
                })
                .OrderBy(_ => random.Next())
                .ToList();

            var snapshot = inputPaths.Select(p => (p.Index, p.OptimalCost, p.OptimalDistance)).ToList();

            var result = await _sut.Handle(
                new LimitCostOfPathsQuery { CostLimit = costLimit, Paths = inputPaths },
                CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            var output = result.Data!;

            output.Should().HaveCount(pathCount);
            output.Select(p => p.Index).Should().Equal(Enumerable.Range(0, pathCount),
                $"output must be ordered by Index on trial {trial}");
            output.Sum(p => p.OptimalCost).Should().BeLessThanOrEqualTo(costLimit,
                $"paid toll cost must never exceed CostLimit [{costLimit}] on trial {trial}");

            foreach (var path in output)
            {
                var usedToll = path.OptimalCost.Equals(path.Cost) && path.OptimalDistance.Equals(path.TollDistance);
                var usedFree = path.OptimalCost == 0 && path.OptimalDistance.Equals(path.FreeDistance);
                (usedToll || usedFree).Should().BeTrue("every path must select either its toll or free option");
            }

            // Input immutability invariant
            inputPaths.Select(p => (p.Index, p.OptimalCost, p.OptimalDistance))
                .Should().Equal(snapshot, "handler must not mutate caller-owned Path objects");
        }
    }

    [Test]
    public async Task Handle_RandomizedSharedVignetteInputs_NeverExceedsBudgetForUniqueVignettes()
    {
        // Arrange
        var random = new Random(9001);
        var vignettePrices = new[] { 10.0, 25.0, 40.0 };

        // Act & Assert
        for (var trial = 0; trial < 100; trial++)
        {
            var pathCount = random.Next(2, 10);
            var costLimit = random.Next(0, 100);
            var inputPaths = Enumerable.Range(0, pathCount)
                .Select(index =>
                {
                    var vignette = vignettePrices[random.Next(vignettePrices.Length)];
                    return new Path
                    {
                        Index = index,
                        Goal = random.NextDouble() * 100,
                        Cost = vignette,
                        VinietaCost = vignette,
                        TollDistance = random.Next(50, 300),
                        FreeDistance = random.Next(100, 500)
                    };
                })
                .ToList();

            var result = await _sut.Handle(
                new LimitCostOfPathsQuery { CostLimit = costLimit, Paths = inputPaths },
                CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            var output = result.Data!;

            var paidDistinctVignettes = output
                .Where(p => p.OptimalCost > 0)
                .Select(p => p.VinietaCost)
                .Distinct()
                .Sum();

            paidDistinctVignettes.Should().BeLessThanOrEqualTo(costLimit,
                $"total distinct vignettes paid must not exceed CostLimit [{costLimit}] on trial {trial}");

            // Every group sharing the same vignette must be either all-paid or all-free.
            foreach (var group in output.GroupBy(p => p.VinietaCost))
            {
                var paidStates = group.Select(p => p.OptimalCost > 0).Distinct().ToList();
                paidStates.Should().ContainSingle("paths sharing a vignette must agree on toll vs free");
            }
        }
    }
}

using DreamTravel.TravelingSalesmanProblem;
using FluentAssertions;
using NUnit.Framework;

namespace DreamTravel.TravelingSalesmanProblem.UnitTests;

/// <summary>
/// Deterministic property-based and exact-oracle tests for TSP solvers.
/// Verifies permutation invariants across random graphs and checks solution quality against
/// brute-force optima on small Euclidean matrices.
/// </summary>
[TestFixture]
public sealed class TspPropertyAndOracleTests
{
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void God_RandomDistanceMatrices_AlwaysMatchesBruteForceOptimum(int cityCount)
    {
        // Arrange
        var sut = new God();
        var random = new Random(1000 + cityCount);

        // Act & Assert
        for (var trial = 0; trial < 30; trial++)
        {
            var matrix = GenerateEuclideanMatrix(cityCount, random);
            var route = sut.SolveTSP(matrix.ToList());

            AssertValidRouteInvariants(route, cityCount);

            var actualLength = RouteLength(route, matrix, cityCount);
            var optimalLength = BruteForceOptimum(matrix, cityCount);
            actualLength.Should().BeApproximately(optimalLength, 1e-6,
                $"God exact solver must match brute-force optimum on trial {trial} (n={cityCount})");
        }
    }

    [TestCase(3)]
    [TestCase(4)]
    [TestCase(6)]
    [TestCase(8)]
    public void AntColony_RandomEuclideanGraphs_PreservesRouteInvariantsAndStaysWithinQualityBound(int cityCount)
    {
        // Arrange
        var sut = new AntColony();
        var random = new Random(2000 + cityCount);
        var worstRatio = 1.0;

        // Act & Assert
        for (var trial = 0; trial < 25; trial++)
        {
            var matrix = GenerateEuclideanMatrix(cityCount, random);
            var route = sut.SolveTSP(matrix.ToList());

            AssertValidRouteInvariants(route, cityCount);

            if (cityCount <= 6)
            {
                var actualLength = RouteLength(route, matrix, cityCount);
                var optimalLength = BruteForceOptimum(matrix, cityCount);
                var ratio = actualLength / optimalLength;
                worstRatio = Math.Max(worstRatio, ratio);
            }
        }

        if (cityCount <= 6)
        {
            worstRatio.Should().BeLessThanOrEqualTo(1.25,
                $"AntColony heuristic on Euclidean graphs (n={cityCount}) should stay within 25% of optimum");
        }
    }

    private static void AssertValidRouteInvariants(List<int> route, int cityCount)
    {
        route.Should().HaveCount(cityCount);
        route[0].Should().Be(0, "start city index must stay fixed at 0");
        route[^1].Should().Be(cityCount - 1, "end city index must stay fixed at n-1");
        route.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(Enumerable.Range(0, cityCount));
    }

    private static double[] GenerateEuclideanMatrix(int cityCount, Random random)
    {
        var points = Enumerable.Range(0, cityCount)
            .Select(_ => (X: random.NextDouble() * 1000, Y: random.NextDouble() * 1000))
            .ToArray();

        var matrix = new double[cityCount * cityCount];
        for (var i = 0; i < cityCount; i++)
        {
            for (var j = 0; j < cityCount; j++)
            {
                if (i == j)
                {
                    matrix[i * cityCount + j] = double.MaxValue;
                }
                else
                {
                    var dx = points[i].X - points[j].X;
                    var dy = points[i].Y - points[j].Y;
                    matrix[i * cityCount + j] = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));
                }
            }
        }

        return matrix;
    }

    private static double RouteLength(IReadOnlyList<int> route, double[] matrix, int cityCount)
    {
        var total = 0.0;
        for (var i = 0; i < route.Count - 1; i++)
        {
            total += matrix[route[i] * cityCount + route[i + 1]];
        }

        return total;
    }

    private static double BruteForceOptimum(double[] matrix, int cityCount)
    {
        var middle = Enumerable.Range(1, cityCount - 2).ToList();
        return Permutations(middle)
            .Select(perm =>
            {
                var full = new List<int>(cityCount) { 0 };
                full.AddRange(perm);
                full.Add(cityCount - 1);
                return RouteLength(full, matrix, cityCount);
            })
            .Min();
    }

    private static IEnumerable<List<int>> Permutations(List<int> items)
    {
        if (items.Count <= 1)
        {
            yield return items;
            yield break;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var head = items[i];
            var rest = items.Where((_, idx) => idx != i).ToList();
            foreach (var tail in Permutations(rest))
            {
                yield return [head, .. tail];
            }
        }
    }
}

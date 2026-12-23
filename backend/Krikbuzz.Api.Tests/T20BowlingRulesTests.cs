using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class T20BowlingRulesTests
{
    [Fact]
    public void TwentyOverAllocationGivesEachOfFiveBowlersFourNonConsecutiveOvers()
    {
        var assignments = Enumerable.Range(1, CricketInningsRules.OversPerInnings)
            .Select(T20BowlingRules.BowlerIndexForOver)
            .ToArray();

        Assert.Equal(
            Enumerable.Repeat(T20BowlingRules.MaximumOversPerBowler, T20BowlingRules.BowlersPerSide),
            assignments.GroupBy(index => index).Select(group => group.Count()).OrderByDescending(count => count));
        Assert.All(
            assignments.Zip(assignments.Skip(1)),
            pair => Assert.NotEqual(pair.First, pair.Second));
    }
}

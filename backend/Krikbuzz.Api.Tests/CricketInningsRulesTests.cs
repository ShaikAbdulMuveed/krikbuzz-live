using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class CricketInningsRulesTests
{
    [Theory]
    [InlineData(0, 10)]
    [InlineData(120, 0)]
    [InlineData(120, 10)]
    public void IsCompleteWhenAllWicketsFallOrTwentyOversAreCompleted(int legalBalls, int wickets)
    {
        Assert.True(CricketInningsRules.IsComplete(legalBalls, wickets));
    }

    [Theory]
    [InlineData(119, 9)]
    [InlineData(0, 9)]
    [InlineData(119, 0)]
    public void IsNotCompleteBeforeTheAllOutOrTwentyOverLimit(int legalBalls, int wickets)
    {
        Assert.False(CricketInningsRules.IsComplete(legalBalls, wickets));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void OddCompletedRunsChangeEndsAndEvenCompletedRunsDoNot(int completedRuns, bool expected)
    {
        Assert.Equal(expected, CricketInningsRules.CompletedRunsChangeStrike(completedRuns));
    }
}

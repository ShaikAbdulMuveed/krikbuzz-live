using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Tests;

public sealed class ScorecardResponseTests
{
    [Fact]
    public void FromCountsExtrasButOnlyLegalDeliveriesTowardOvers()
    {
        var balls = new[]
        {
            new BallDelivery { Innings = 1, BatterRuns = 4, LegalDelivery = true },
            new BallDelivery { Innings = 1, Extras = 1, LegalDelivery = false },
            new BallDelivery { Innings = 1, BatterRuns = 2, LegalDelivery = true },
            new BallDelivery { Innings = 1, Wicket = true, LegalDelivery = true }
        };

        var scorecard = ScorecardResponse.From(balls);

        Assert.Equal(7, scorecard.Runs);
        Assert.Equal(1, scorecard.Wickets);
        Assert.Equal(3, scorecard.LegalBalls);
        Assert.Equal("0.3", scorecard.Overs);
        Assert.Equal(14m, scorecard.RunRate);
    }

    [Fact]
    public void FromUsesOnlyTheLatestInnings()
    {
        var balls = new[]
        {
            new BallDelivery { Innings = 1, BatterRuns = 25, LegalDelivery = true },
            new BallDelivery { Innings = 2, BatterRuns = 6, LegalDelivery = true }
        };

        var scorecard = ScorecardResponse.From(balls);

        Assert.Equal(2, scorecard.Innings);
        Assert.Equal(6, scorecard.Runs);
        Assert.Equal(1, scorecard.LegalBalls);
    }

    [Fact]
    public void FromReturnsZeroedScorecardForEmptyInnings()
    {
        var scorecard = ScorecardResponse.From([]);

        Assert.Equal(1, scorecard.Innings);
        Assert.Equal(0, scorecard.Runs);
        Assert.Equal(0, scorecard.Wickets);
        Assert.Equal("0.0", scorecard.Overs);
        Assert.Equal(0m, scorecard.RunRate);
    }
}

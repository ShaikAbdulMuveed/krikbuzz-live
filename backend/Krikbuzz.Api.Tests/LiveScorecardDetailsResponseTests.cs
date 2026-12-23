using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Tests;

public sealed class LiveScorecardDetailsResponseTests
{
    [Fact]
    public void FromBuildsCurrentOverAndCountsLegalBallsSinceTheLastBoundary()
    {
        var balls = new[]
        {
            new BallDelivery
            {
                Seq = 1,
                Innings = 1,
                Over = 1,
                BallInOver = 1,
                BatterName = "A. Batter",
                BatterRuns = 4,
                LegalDelivery = true
            },
            new BallDelivery
            {
                Seq = 2,
                Innings = 1,
                Over = 1,
                BallInOver = 2,
                BatterName = "A. Batter",
                LegalDelivery = true
            },
            new BallDelivery
            {
                Seq = 3,
                Innings = 1,
                Over = 1,
                BallInOver = 3,
                BatterName = "A. Batter",
                Extras = 1,
                ExtraType = "wide",
                LegalDelivery = false
            },
            new BallDelivery
            {
                Seq = 4,
                Innings = 1,
                Over = 1,
                BallInOver = 3,
                BatterName = "B. Batter",
                BatterRuns = 1,
                LegalDelivery = true
            }
        };

        var details = LiveScorecardDetailsResponse.From(
            balls,
            "B. Batter",
            "A. Batter",
            inningsComplete: false);

        Assert.Equal(new[] { "B. Batter", "A. Batter" }, details.CurrentBatters.Select(batter => batter.Name));
        Assert.True(details.CurrentBatters[0].OnStrike);
        Assert.NotNull(details.CurrentOver);
        Assert.Equal(1, details.CurrentOver.Over);
        Assert.Equal(4, details.CurrentOver.Deliveries.Count);
        Assert.Equal(6, details.CurrentOver.Runs);
        Assert.NotNull(details.LastBoundary);
        Assert.Equal(4, details.LastBoundary.Runs);
        Assert.Equal(1, details.LastBoundary.Ball);
        Assert.Equal(2, details.LastBoundary.BallsAgo);
    }

    [Fact]
    public void FromHidesActiveBattersAndOverWhenTheInningsIsComplete()
    {
        var details = LiveScorecardDetailsResponse.From(
            [
                new BallDelivery
                {
                    Seq = 1,
                    Innings = 1,
                    Over = 1,
                    BallInOver = 1,
                    BatterName = "A. Batter",
                    BatterRuns = 6,
                    LegalDelivery = true
                }
            ],
            "A. Batter",
            "B. Batter",
            inningsComplete: true);

        Assert.Empty(details.CurrentBatters);
        Assert.Null(details.CurrentOver);
        Assert.Equal(6, details.LastBoundary?.Runs);
    }

    [Fact]
    public void FromDoesNotMixSameNumberedOversAcrossInnings()
    {
        var balls = Enumerable.Range(1, 6)
            .Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 1,
                Over = 1,
                BallInOver = seq,
                BatterName = "A. Batter",
                BatterRuns = 1,
                LegalDelivery = true
            })
            .Concat(Enumerable.Range(7, 6).Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 2,
                Over = 1,
                BallInOver = seq - 6,
                BatterName = "B. Batter",
                BatterRuns = 2,
                LegalDelivery = true
            }));

        var summary = OverSummaryResponse.From(balls);

        Assert.NotNull(summary);
        Assert.Equal(2, summary.Innings);
        Assert.Equal(12, summary.Runs);
        Assert.All(summary.Deliveries, delivery => Assert.Equal("B. Batter", delivery.BatterName));
    }
}

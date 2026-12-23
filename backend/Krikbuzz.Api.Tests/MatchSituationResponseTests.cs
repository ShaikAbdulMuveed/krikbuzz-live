using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Tests;

public sealed class MatchSituationResponseTests
{
    [Fact]
    public void FromCalculatesSecondInningsTargetAndRequiredRateWithoutAProjection()
    {
        var balls = Enumerable.Range(1, 120)
            .Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 1,
                BatterRuns = 1,
                LegalDelivery = true
            })
            .Concat(Enumerable.Range(121, 30)
                .Select(seq => new BallDelivery
                {
                    Seq = seq,
                    Innings = 2,
                    BatterRuns = 1,
                    LegalDelivery = true
                }));

        var situation = MatchSituationResponse.From("India", "Australia", balls);

        Assert.Equal(2, situation.InningsNumber);
        Assert.Equal(120, situation.FirstInningsScore);
        Assert.Equal(121, situation.Target);
        Assert.Equal(91, situation.RunsToWin);
        Assert.Equal(90, situation.BallsRemaining);
        Assert.Equal(6.07m, situation.RequiredRunRate);
        Assert.Null(situation.ProjectedScore);
        Assert.Null(situation.Result);
    }

    [Fact]
    public void FromProjectsTheFirstInningsOnlyWhileItIsInProgress()
    {
        var balls = Enumerable.Range(1, 6)
            .Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 1,
                BatterRuns = 2,
                LegalDelivery = true
            });

        var situation = MatchSituationResponse.From("India", "Australia", balls);

        Assert.Equal(1, situation.InningsNumber);
        Assert.Null(situation.Target);
        Assert.Equal(240, situation.ProjectedScore);
    }

    [Fact]
    public void FromDoesNotProjectACompletedFirstInnings()
    {
        var balls = Enumerable.Range(1, 120)
            .Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 1,
                BatterRuns = 1,
                LegalDelivery = true
            });

        var situation = MatchSituationResponse.From("India", "Australia", balls);

        Assert.Null(situation.ProjectedScore);
    }

    [Fact]
    public void FromReportsTheWinnerWhenTheTargetIsReached()
    {
        var balls = Enumerable.Range(1, 10)
            .Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 1,
                BatterRuns = 1,
                LegalDelivery = true
            })
            .Concat(Enumerable.Range(11, 11)
                .Select(seq => new BallDelivery
                {
                    Seq = seq,
                    Innings = 2,
                    BatterRuns = 1,
                    LegalDelivery = true
                }));

        var situation = MatchSituationResponse.From("India", "Australia", balls);

        Assert.Equal("Australia won by 10 wickets", situation.Result);
        Assert.Equal(0, situation.RunsToWin);
        Assert.Null(situation.ProjectedScore);
        Assert.Null(situation.RequiredRunRate);
    }

    [Fact]
    public void FromReportsATieWhenTheChasingSideIsAllOutLevelWithTheTarget()
    {
        var balls = new[]
        {
            new BallDelivery { Seq = 1, Innings = 1, LegalDelivery = true }
        }.Concat(Enumerable.Range(2, 10)
            .Select(seq => new BallDelivery
            {
                Seq = seq,
                Innings = 2,
                Wicket = true,
                LegalDelivery = true
            }));

        var situation = MatchSituationResponse.From("India", "Australia", balls);

        Assert.Equal("Match tied", situation.Result);
    }
}

using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Tests;

public sealed class OverSummaryResponseTests
{
    [Fact]
    public void FromSummarizesTheLatestCompletedOverWithBatterAndDeliveryDetails()
    {
        var balls = new[]
        {
            CreateBall(1, "Asha", 1),
            CreateBall(2, "Bala", 0),
            CreateBall(3, "Asha", 4),
            CreateBall(4, "Bala", 0, wicket: true, dismissedBatterName: "Bala"),
            CreateBall(5, "Asha", 2),
            CreateBall(6, "Asha", 0),
            CreateBall(7, "Chandra", 6, over: 2)
        };

        var summary = OverSummaryResponse.From(balls);

        Assert.NotNull(summary);
        Assert.Equal(1, summary.Over);
        Assert.Equal(7, summary.Runs);
        Assert.Equal(1, summary.Wickets);
        Assert.Equal(2, summary.DotBalls);
        Assert.Collection(
            summary.Deliveries,
            delivery => Assert.Equal(("Asha", 1, false), (delivery.BatterName, delivery.TotalRuns, delivery.DotBall)),
            delivery => Assert.Equal(("Bala", 0, true), (delivery.BatterName, delivery.TotalRuns, delivery.DotBall)),
            delivery => Assert.Equal(("Asha", 4, false), (delivery.BatterName, delivery.TotalRuns, delivery.DotBall)),
            delivery =>
            {
                Assert.True(delivery.Wicket);
                Assert.Equal("Bala", delivery.DismissedBatterName);
            },
            delivery => Assert.Equal(("Asha", 2, false), (delivery.BatterName, delivery.TotalRuns, delivery.DotBall)),
            delivery => Assert.Equal(("Asha", 0, true), (delivery.BatterName, delivery.TotalRuns, delivery.DotBall)));
    }

    [Fact]
    public void FromReturnsNullWhenNoOverHasSixLegalBalls()
    {
        var balls = new[]
        {
            CreateBall(1, "Asha", 1),
            CreateBall(2, "Asha", 0, legalDelivery: false, extraType: "wide")
        };

        Assert.Null(OverSummaryResponse.From(balls));
    }

    private static BallDelivery CreateBall(
        int ballInOver,
        string batterName,
        int totalRuns,
        int over = 1,
        bool legalDelivery = true,
        bool wicket = false,
        string? dismissedBatterName = null,
        string? extraType = null)
    {
        return new BallDelivery
        {
            Seq = ballInOver + (over - 1) * 6,
            Innings = 1,
            Over = over,
            BallInOver = ballInOver,
            BatterName = batterName,
            BatterRuns = totalRuns,
            Wicket = wicket,
            DismissedBatterName = dismissedBatterName,
            LegalDelivery = legalDelivery,
            ExtraType = extraType
        };
    }
}

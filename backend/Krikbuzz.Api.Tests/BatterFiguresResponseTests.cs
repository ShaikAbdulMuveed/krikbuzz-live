using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Tests;

public sealed class BatterFiguresResponseTests
{
    [Fact]
    public void FromCountsBattingRunsAndExcludesWideDeliveriesFromBallsFaced()
    {
        var balls = new[]
        {
            new BallDelivery
            {
                Seq = 1,
                BatterName = "A. Batter",
                BatterRuns = 4,
                LegalDelivery = true
            },
            new BallDelivery
            {
                Seq = 2,
                BatterName = "A. Batter",
                Extras = 1,
                ExtraType = "wide",
                LegalDelivery = false
            },
            new BallDelivery
            {
                Seq = 3,
                BatterName = "A. Batter",
                BatterRuns = 2,
                Extras = 1,
                ExtraType = "noBall",
                LegalDelivery = false
            },
            new BallDelivery
            {
                Seq = 4,
                BatterName = "B. Batter",
                BatterRuns = 1,
                LegalDelivery = true
            }
        };

        var figures = BatterFiguresResponse.From(balls, "B. Batter", "A. Batter");

        Assert.Collection(
            figures,
            striker =>
            {
                Assert.Equal("B. Batter", striker.Name);
                Assert.Equal(1, striker.Runs);
                Assert.Equal(1, striker.BallsFaced);
                Assert.True(striker.OnStrike);
            },
            nonStriker =>
            {
                Assert.Equal("A. Batter", nonStriker.Name);
                Assert.Equal(6, nonStriker.Runs);
                Assert.Equal(2, nonStriker.BallsFaced);
                Assert.Equal(1, nonStriker.Fours);
                Assert.Equal(0, nonStriker.Sixes);
                Assert.Equal(300, nonStriker.StrikeRate);
                Assert.False(nonStriker.OnStrike);
            });
    }
}

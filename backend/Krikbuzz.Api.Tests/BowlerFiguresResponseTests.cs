using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Tests;

public sealed class BowlerFiguresResponseTests
{
    [Fact]
    public void FromCountsLegalOversAndChargesOnlyBowlerConcededRuns()
    {
        var balls = new[]
        {
            new BallDelivery
            {
                BatterRuns = 2,
                LegalDelivery = true,
                Wicket = true,
                DismissalType = "bowled"
            },
            new BallDelivery
            {
                BatterRuns = 1,
                Extras = 1,
                ExtraType = "noBall",
                LegalDelivery = false
            },
            new BallDelivery
            {
                Extras = 1,
                ExtraType = "wide",
                LegalDelivery = false
            },
            new BallDelivery
            {
                Extras = 2,
                ExtraType = "bye",
                LegalDelivery = true
            },
            new BallDelivery
            {
                Wicket = true,
                DismissalType = "runOut",
                LegalDelivery = true
            }
        };

        var figures = BowlerFiguresResponse.From("A. Bowler", balls);

        Assert.Equal("A. Bowler", figures.Name);
        Assert.Equal(3, figures.LegalBalls);
        Assert.Equal("0.3", figures.Overs);
        Assert.Equal(5, figures.RunsConceded);
        Assert.Equal(1, figures.Wickets);
    }
}

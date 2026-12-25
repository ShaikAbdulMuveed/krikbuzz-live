using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class MatchFactBuilderTests
{
    [Fact]
    public void BuildUsesStoredRunsAndLegalBallsForCurrentInningsFacts()
    {
        var match = new Match { HomeTeam = "India", AwayTeam = "Australia" };
        var balls = new[]
        {
            new BallDelivery
            {
                Seq = 1,
                Innings = 1,
                BatterName = "Arjun Mehta",
                BatterRuns = 4,
                LegalDelivery = true
            },
            new BallDelivery
            {
                Seq = 2,
                Innings = 1,
                BatterName = "Rohan Verma",
                BatterRuns = 2,
                LegalDelivery = true
            },
            new BallDelivery
            {
                Seq = 3,
                Innings = 1,
                BatterName = "Arjun Mehta",
                BatterRuns = 0,
                Extras = 1,
                LegalDelivery = false
            }
        };

        var facts = MatchFactBuilder.Build(match, balls);

        Assert.Equal("India have 7 runs for 0 wickets after 0.2 overs (run rate 21.00).", facts["score"]);
        Assert.Equal("Arjun Mehta is the top scorer for India with 4 runs.", facts["topScorer"]);
        Assert.Equal("India's run rate is 21.00 runs per over.", facts["runRate"]);
        Assert.Equal("India have scored 1 four and 0 sixes.", facts["boundaries"]);
    }

    [Fact]
    public void BuildUsesOnlyTheLatestInningsForTopScorer()
    {
        var match = new Match { HomeTeam = "India", AwayTeam = "Australia" };
        var balls = new[]
        {
            new BallDelivery { Seq = 1, Innings = 1, BatterName = "Arjun Mehta", BatterRuns = 80 },
            new BallDelivery { Seq = 2, Innings = 2, BatterName = "Ethan Clarke", BatterRuns = 12 }
        };

        var facts = MatchFactBuilder.Build(match, balls);

        Assert.Equal("Ethan Clarke is the top scorer for Australia with 12 runs.", facts["topScorer"]);
        Assert.Contains("Australia have 12 runs", facts["score"]);
    }

    [Fact]
    public void BuildDescribesTheLastDeliveryAsAnOverAndBallNumber()
    {
        var match = new Match { HomeTeam = "India", AwayTeam = "Australia" };
        var balls = new[]
        {
            new BallDelivery
            {
                Seq = 1,
                Innings = 1,
                Over = 18,
                BallInOver = 2,
                BatterRuns = 1,
                LegalDelivery = true
            }
        };

        var facts = MatchFactBuilder.Build(match, balls);

        Assert.Equal(
            "The last recorded delivery was innings 1, over 18, ball 2: 1 run.",
            facts["lastBall"]);
    }

    [Fact]
    public void BuildDescribesTheLiveChaseFromStoredInnings()
    {
        var match = new Match { HomeTeam = "India", AwayTeam = "Australia" };
        var balls = new[]
        {
            new BallDelivery { Seq = 1, Innings = 1, BatterRuns = 100, LegalDelivery = true },
            new BallDelivery
            {
                Seq = 2,
                Innings = 2,
                Over = 11,
                BallInOver = 1,
                BatterRuns = 40,
                LegalDelivery = true
            }
        };

        var facts = MatchFactBuilder.Build(match, balls);

        Assert.Contains("Australia need 61 runs", facts["chase"]);
        Assert.Contains("required rate is 3.08", facts["chase"]);
    }

    [Fact]
    public void BuildIncludesGroundedFanHelpFacts()
    {
        var facts = MatchFactBuilder.Build(
            new Match { HomeTeam = "India", AwayTeam = "Australia" },
            []);

        Assert.Contains("exact bucket earns 10 points", facts["predictionRules"]);
        Assert.Contains("up to 5 messages in 10 seconds", facts["chatRules"]);
        Assert.Contains("email-verified", facts["accountRules"]);
    }
}

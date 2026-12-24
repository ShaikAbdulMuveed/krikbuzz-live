using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class CommentaryTemplateGeneratorTests
{
    [Fact]
    public void GenerateUsesTheRecordedBatterAndRunsWithoutInventingShotDetails()
    {
        var commentary = CommentaryTemplateGenerator.Generate(new BallDelivery
        {
            BatterName = "Arjun Mehta",
            BatterRuns = 4
        });

        Assert.Equal("Four runs to Arjun Mehta.", commentary);
    }

    [Fact]
    public void GenerateIncludesTheRecordedExtraTypeAndTeamTotal()
    {
        var commentary = CommentaryTemplateGenerator.Generate(new BallDelivery
        {
            BatterName = "Dev Sharma",
            Extras = 1,
            ExtraType = "wide"
        });

        Assert.Equal("Wide: 1 run added.", commentary);
    }

    [Fact]
    public void GenerateReportsDismissalWithoutCreditingTheBowler()
    {
        var commentary = CommentaryTemplateGenerator.Generate(new BallDelivery
        {
            Wicket = true,
            DismissalType = "runOut",
            DismissedBatterName = "Dev Sharma",
            BatterRuns = 2
        });

        Assert.Equal("Dev Sharma run out. 2 runs added.", commentary);
        Assert.DoesNotContain("bowler", commentary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BallResponseLabelsPendingTemplateAndCompletedAiCommentary()
    {
        var ball = new BallDelivery
        {
            Commentary = "Recorded ball-data line.",
            CommentaryStatus = BallCommentaryStatuses.Pending
        };

        Assert.Equal("template", BallResponse.From(ball).CommentarySource);

        ball.CommentaryStatus = BallCommentaryStatuses.Completed;

        Assert.Equal("ai", BallResponse.From(ball).CommentarySource);
    }
}

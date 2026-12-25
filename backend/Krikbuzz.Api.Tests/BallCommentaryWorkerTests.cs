using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class BallCommentaryWorkerTests
{
    [Fact]
    public void IsOverReadyDoesNotCountIllegalDeliveriesTowardSixLegalBalls()
    {
        var overBalls = Enumerable.Range(1, 6)
            .Select(ball => new BallDelivery { LegalDelivery = ball != 6 })
            .ToArray();

        Assert.False(BallCommentaryWorker.IsOverReady(overBalls, hasLaterOver: false));
    }

    [Fact]
    public void IsOverReadyReturnsTrueAfterSixLegalBalls()
    {
        var overBalls = Enumerable.Range(1, 8)
            .Select(ball => new BallDelivery { LegalDelivery = ball <= 6 })
            .ToArray();

        Assert.True(BallCommentaryWorker.IsOverReady(overBalls, hasLaterOver: false));
    }

    [Fact]
    public void IsOverReadyFlushesShortOverWhenTheInningsAdvances()
    {
        var overBalls = Enumerable.Range(1, 4)
            .Select(_ => new BallDelivery { LegalDelivery = true })
            .ToArray();

        Assert.True(BallCommentaryWorker.IsOverReady(overBalls, hasLaterOver: true));
    }

    [Fact]
    public void RetryableAiFailureKeepsTemplateCommentaryAndSchedulesRetry()
    {
        var now = DateTimeOffset.UtcNow;
        var ball = new BallDelivery
        {
            Commentary = "Ball-data fallback.",
            CommentaryStatus = BallCommentaryStatuses.Processing,
            CommentaryAttempts = 1
        };

        BallCommentaryWorker.ApplyFailureState(
            ball,
            new AiProviderException("Quota is unavailable.", retryable: true),
            now);

        Assert.Equal(BallCommentaryStatuses.Pending, ball.CommentaryStatus);
        Assert.Equal(now.AddSeconds(2), ball.CommentaryRetryAfterUtc);
        Assert.Equal("Ball-data fallback.", ball.Commentary);
        Assert.Equal("template", BallResponse.From(ball).CommentarySource);
    }

    [Fact]
    public void PermanentAiFailureKeepsTemplateCommentaryAvailable()
    {
        var ball = new BallDelivery
        {
            Commentary = "Ball-data fallback.",
            CommentaryStatus = BallCommentaryStatuses.Processing,
            CommentaryAttempts = 1
        };

        BallCommentaryWorker.ApplyFailureState(
            ball,
            new AiProviderException("Invalid model response.", retryable: false),
            DateTimeOffset.UtcNow);

        Assert.Equal(BallCommentaryStatuses.Failed, ball.CommentaryStatus);
        Assert.Null(ball.CommentaryRetryAfterUtc);
        Assert.Equal("Ball-data fallback.", ball.Commentary);
        Assert.Equal("template", BallResponse.From(ball).CommentarySource);
    }

    [Fact]
    public void CachedAiCommentaryIsReportedAsAiCache()
    {
        var ball = new BallDelivery
        {
            Commentary = "A cached AI line.",
            CommentaryStatus = BallCommentaryStatuses.Cached
        };

        Assert.Equal("ai-cache", BallResponse.From(ball).CommentarySource);
    }
}

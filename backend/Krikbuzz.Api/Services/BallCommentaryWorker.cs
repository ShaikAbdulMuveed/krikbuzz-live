using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public sealed class BallCommentaryWorker(
    IServiceScopeFactory scopeFactory,
    BallFanout fanout,
    ILogger<BallCommentaryWorker> logger) : BackgroundService
{
    private const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResetInterruptedDeliveriesAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = await ProcessNextDeliveryAsync(stoppingToken);
            if (!processed)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }
    }

    private async Task ResetInterruptedDeliveriesAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MatchDbContext>();
        await db.Balls
            .Where(ball => ball.CommentaryStatus == BallCommentaryStatuses.Processing)
            .ExecuteUpdateAsync(update => update
                .SetProperty(ball => ball.CommentaryStatus, BallCommentaryStatuses.Pending)
                .SetProperty(ball => ball.CommentaryRetryAfterUtc, (DateTimeOffset?)null),
                cancellationToken);
    }

    private async Task<bool> ProcessNextDeliveryAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<MatchDbContext>();
        var now = DateTimeOffset.UtcNow;
        var ball = await db.Balls
            .Where(candidate => candidate.CommentaryStatus == BallCommentaryStatuses.Pending
                && (candidate.CommentaryRetryAfterUtc == null || candidate.CommentaryRetryAfterUtc <= now))
            .OrderBy(candidate => candidate.DeliveredAtUtc)
            .ThenBy(candidate => candidate.Seq)
            .FirstOrDefaultAsync(cancellationToken);
        if (ball is null)
        {
            return false;
        }

        ball.CommentaryStatus = BallCommentaryStatuses.Processing;
        ball.CommentaryAttempts++;
        await db.SaveChangesAsync(cancellationToken);

        string commentary;
        try
        {
            var generator = services.GetRequiredService<AiCommentaryGenerator>();
            commentary = await generator.GenerateAsync(BallResponse.From(ball), cancellationToken);
        }
        catch (AiProviderException exception)
        {
            var shouldRetry = exception.Retryable && ball.CommentaryAttempts < MaxAttempts;
            ball.CommentaryStatus = shouldRetry
                ? BallCommentaryStatuses.Pending
                : BallCommentaryStatuses.Failed;
            ball.CommentaryRetryAfterUtc = shouldRetry
                ? DateTimeOffset.UtcNow.AddSeconds(Math.Pow(2, ball.CommentaryAttempts))
                : null;
            await db.SaveChangesAsync(cancellationToken);

            if (shouldRetry)
            {
                logger.LogWarning(
                    exception,
                    "Commentary generation failed for ball {Seq}; retry {Attempt} is scheduled.",
                    ball.Seq,
                    ball.CommentaryAttempts);
            }
            else
            {
                logger.LogError(exception, "Commentary generation failed for ball {Seq}.", ball.Seq);
            }

            return true;
        }

        ball.Commentary = commentary;
        ball.CommentaryStatus = BallCommentaryStatuses.Completed;
        ball.CommentaryRetryAfterUtc = null;
        await db.SaveChangesAsync(cancellationToken);
        fanout.PublishCommentary(
            ball.MatchId,
            new CommentarySocketMessage("commentary", ball.Seq, commentary));
        return true;
    }
}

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
    private const int LegalBallsPerOver = 6;
    private const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResetInterruptedDeliveriesAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = await ProcessNextOverAsync(stoppingToken);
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

    private async Task<bool> ProcessNextOverAsync(CancellationToken cancellationToken)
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

        var overBalls = await db.Balls
            .Where(candidate =>
                candidate.MatchId == ball.MatchId
                && candidate.Innings == ball.Innings
                && candidate.Over == ball.Over)
            .OrderBy(candidate => candidate.Seq)
            .ToListAsync(cancellationToken);
        var hasLaterOver = await db.Balls.AnyAsync(candidate =>
            candidate.MatchId == ball.MatchId
            && (candidate.Innings > ball.Innings
                || (candidate.Innings == ball.Innings && candidate.Over > ball.Over)),
            cancellationToken);
        if (!IsOverReady(overBalls, hasLaterOver))
        {
            return false;
        }

        var batch = overBalls
            .Where(candidate =>
                candidate.CommentaryStatus == BallCommentaryStatuses.Pending
                && (candidate.CommentaryRetryAfterUtc == null || candidate.CommentaryRetryAfterUtc <= now))
            .ToArray();
        if (batch.Length == 0)
        {
            return false;
        }

        foreach (var delivery in batch)
        {
            delivery.CommentaryStatus = BallCommentaryStatuses.Processing;
            delivery.CommentaryAttempts++;
        }

        await db.SaveChangesAsync(cancellationToken);

        IReadOnlyList<string> commentaries;
        try
        {
            var generator = services.GetRequiredService<AiCommentaryGenerator>();
            commentaries = await generator.GenerateBatchAsync(
                batch.Select(BallResponse.From).ToArray(),
                cancellationToken);
        }
        catch (AiProviderException exception)
        {
            foreach (var delivery in batch)
            {
                ApplyFailureState(delivery, exception, DateTimeOffset.UtcNow);
            }

            var cached = 0;
            foreach (var delivery in batch)
            {
                var cachedCommentary = await AiCommentaryCache.FindAsync(
                    db,
                    delivery,
                    cancellationToken);
                if (cachedCommentary is null)
                {
                    continue;
                }
                delivery.Commentary = cachedCommentary;
                delivery.CommentaryStatus = BallCommentaryStatuses.Cached;
                delivery.CommentaryRetryAfterUtc = null;
                cached++;
            }
            await db.SaveChangesAsync(cancellationToken);
            foreach (var delivery in batch.Where(delivery =>
                         delivery.CommentaryStatus == BallCommentaryStatuses.Cached))
            {
                fanout.PublishCommentary(
                    ball.MatchId,
                    new CommentarySocketMessage(
                        "commentary",
                        delivery.Seq,
                        delivery.Commentary!,
                        "ai-cache"));
            }

            if (cached > 0)
            {
                logger.LogWarning(
                    exception,
                    "AI commentary batch failed for {MatchId}; used stored AI commentary for {CachedCount} of {BatchCount} deliveries.",
                    ball.MatchId,
                    cached,
                    batch.Length);
            }
            else if (batch.Any(delivery => delivery.CommentaryStatus == BallCommentaryStatuses.Pending))
            {
                logger.LogWarning(
                    exception,
                    "AI commentary batch failed for {MatchId}, innings {Innings}, over {Over}; template commentary remains available while a retry is scheduled.",
                    ball.MatchId,
                    ball.Innings,
                    ball.Over);
            }
            else
            {
                logger.LogError(
                    exception,
                    "AI commentary batch failed for {MatchId}, innings {Innings}, over {Over}; template commentary remains available.",
                    ball.MatchId,
                    ball.Innings,
                    ball.Over);
            }

            return true;
        }

        for (var index = 0; index < batch.Length; index++)
        {
            batch[index].Commentary = commentaries[index];
            batch[index].CommentaryStatus = BallCommentaryStatuses.Completed;
            batch[index].CommentaryRetryAfterUtc = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        for (var index = 0; index < batch.Length; index++)
        {
            fanout.PublishCommentary(
                ball.MatchId,
                new CommentarySocketMessage("commentary", batch[index].Seq, commentaries[index]));
        }

        return true;
    }

    internal static bool IsOverReady(IReadOnlyCollection<BallDelivery> overBalls, bool hasLaterOver) =>
        overBalls.Count(delivery => delivery.LegalDelivery) >= LegalBallsPerOver || hasLaterOver;

    internal static void ApplyFailureState(
        BallDelivery delivery,
        AiProviderException exception,
        DateTimeOffset now)
    {
        var shouldRetry = exception.Retryable && delivery.CommentaryAttempts < MaxAttempts;
        delivery.CommentaryStatus = shouldRetry
            ? BallCommentaryStatuses.Pending
            : BallCommentaryStatuses.Failed;
        delivery.CommentaryRetryAfterUtc = shouldRetry
            ? now.AddSeconds(Math.Pow(2, delivery.CommentaryAttempts))
            : null;
    }
}

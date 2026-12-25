using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public static class AiCommentaryCache
{
    public static async Task<string?> FindAsync(
        MatchDbContext db,
        BallDelivery delivery,
        CancellationToken cancellationToken)
    {
        var source = await db.Balls.AsNoTracking()
            .Where(ball =>
                ball.CommentaryStatus == BallCommentaryStatuses.Completed
                && ball.Commentary != null
                && ball.BatterRuns + ball.Extras == delivery.TotalRuns
                && ball.BatterRuns == delivery.BatterRuns
                && ball.Wicket == delivery.Wicket
                && ball.DismissalType == delivery.DismissalType
                && ball.ExtraType == delivery.ExtraType
                && ball.IsFreeHit == delivery.IsFreeHit)
            .OrderByDescending(ball => ball.DeliveredAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (source is null || source.Commentary is null)
        {
            return null;
        }

        var line = source.Commentary;
        if (!string.IsNullOrWhiteSpace(source.BatterName))
        {
            line = line.Replace(
                source.BatterName,
                delivery.BatterName,
                StringComparison.Ordinal);
        }
        if (!string.IsNullOrWhiteSpace(source.BowlerName))
        {
            line = line.Replace(
                source.BowlerName,
                delivery.BowlerName,
                StringComparison.Ordinal);
        }
        if (!string.IsNullOrWhiteSpace(source.DismissedBatterName))
        {
            line = line.Replace(
                source.DismissedBatterName,
                delivery.DismissedBatterName ?? delivery.BatterName,
                StringComparison.Ordinal);
        }
        return line.Trim();
    }
}

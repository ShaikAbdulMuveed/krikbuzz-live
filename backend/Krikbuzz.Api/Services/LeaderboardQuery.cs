using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public static class LeaderboardQuery
{
    public static async Task<IReadOnlyList<LeaderboardEntry>> LoadAsync(
        MatchDbContext db,
        string matchId,
        CancellationToken cancellationToken,
        Guid? viewerUserId = null)
    {
        var totals = db.Predictions.AsNoTracking()
            .Where(prediction => prediction.MatchId == matchId)
            .GroupBy(prediction => prediction.UserId)
            .Select(group => new
            {
                UserId = group.Key,
                Points = group.Sum(prediction => prediction.PointsScored ?? 0),
                PredictionCount = group.Count()
            });

        var standings = await (
            from total in totals
            join user in db.Users.AsNoTracking() on total.UserId equals user.Id
            orderby total.Points descending, user.Name
            select new { total.UserId, user.Name, total.Points, total.PredictionCount })
            .ToListAsync(cancellationToken);

        return standings
            .Select((entry, index) => new LeaderboardEntry(
                index + 1,
                entry.Name,
                entry.Points,
                entry.PredictionCount,
                viewerUserId == entry.UserId))
            .ToList();
    }
}

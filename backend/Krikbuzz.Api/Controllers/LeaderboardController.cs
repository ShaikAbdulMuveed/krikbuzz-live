using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId}/leaderboard")]
public sealed class LeaderboardController(MatchDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaderboardEntry>>> Get(
        string matchId,
        CancellationToken cancellationToken)
    {
        var exists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == matchId, cancellationToken);
        if (!exists)
        {
            return NotFound();
        }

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

        var leaderboard = standings
            .Select((entry, index) => new LeaderboardEntry(
                index + 1,
                entry.UserId,
                entry.Name,
                entry.Points,
                entry.PredictionCount))
            .ToList();

        return Ok(leaderboard);
    }
}

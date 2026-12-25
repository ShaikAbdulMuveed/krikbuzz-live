using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public sealed class FanEngagementService(MatchDbContext db)
{
    public async Task<FanStatsResponse> GetFanStatsAsync(
        string matchId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var predictions = await db.Predictions.AsNoTracking()
            .Where(prediction =>
                prediction.MatchId == matchId
                && prediction.UserId == userId)
            .OrderBy(prediction => prediction.ScoredAtUtc ?? prediction.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        var scored = predictions.Where(prediction => prediction.PointsScored.HasValue).ToList();
        var exact = scored.Count(prediction => prediction.PointsScored == 10);
        var totalPoints = scored.Sum(prediction => prediction.PointsScored ?? 0);
        var accuracy = scored.Count == 0
            ? 0
            : (int)Math.Round(scored.Count(prediction => prediction.PointsScored > 0) * 100d / scored.Count);
        var streaks = scored
            .Select(prediction => (prediction.PointsScored ?? 0) > 0)
            .ToList();
        var bestStreak = 0;
        var runningStreak = 0;
        foreach (var hit in streaks)
        {
            runningStreak = hit ? runningStreak + 1 : 0;
            bestStreak = Math.Max(bestStreak, runningStreak);
        }
        var currentStreak = 0;
        for (var index = streaks.Count - 1; index >= 0 && streaks[index]; index--)
        {
            currentStreak++;
        }

        var badges = new List<FanBadge>();
        if (predictions.Count > 0)
        {
            badges.Add(new FanBadge("first-call", "First call", "Made your first match prediction."));
        }
        if (exact > 0)
        {
            badges.Add(new FanBadge("exact-shot", "Nailed it", "Scored an exact prediction."));
        }
        if (bestStreak >= 3)
        {
            badges.Add(new FanBadge("hot-streak", "On fire", "Land three successful calls in a row."));
        }
        if (scored.Count >= 5 && accuracy >= 60)
        {
            badges.Add(new FanBadge("sharp-eye", "Sharp eye", "Maintain at least 60% success across five settled calls."));
        }
        if (totalPoints >= 50)
        {
            badges.Add(new FanBadge("fifty-club", "50 club", "Earn fifty prediction points in this match."));
        }

        return new FanStatsResponse(
            totalPoints,
            predictions.Count,
            scored.Count,
            exact,
            accuracy,
            currentStreak,
            bestStreak,
            badges);
    }

    public async Task<IReadOnlyList<FanPulseHistoryResponse>> GetPulseHistoryAsync(
        string matchId,
        CancellationToken cancellationToken)
    {
        var latest = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderByDescending(ball => ball.Seq)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null)
        {
            return [];
        }
        var balls = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderBy(ball => ball.Seq)
            .ToListAsync(cancellationToken);
        var votes = await db.FanPulseVotes.AsNoTracking()
            .Where(vote => vote.MatchId == matchId)
            .OrderBy(vote => vote.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        var labelByOption = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["balanced"] = "Too close to call"
        };

        return votes
            .GroupBy(vote => vote.PollId)
            .Select(group =>
            {
                var first = group.First();
                var parts = first.PollId.Split(':');
                var innings = int.TryParse(parts.ElementAtOrDefault(2), out var parsedInnings)
                    ? parsedInnings
                    : latest.Innings;
                var over = int.TryParse(parts.ElementAtOrDefault(3), out var parsedOver)
                    ? parsedOver
                    : 0;
                if (innings == latest.Innings && over >= latest.Over)
                {
                    return null;
                }
                var winner = group.GroupBy(vote => vote.Option)
                    .Select(option => new { Option = option.Key, Votes = option.Count() })
                    .OrderByDescending(option => option.Votes)
                    .ThenBy(option => option.Option, StringComparer.Ordinal)
                    .First();
                var overBalls = balls.Where(ball =>
                    ball.Innings == innings && ball.Over == over).ToList();
                if (overBalls.Count == 0)
                {
                    return null;
                }
                var fixture = DemoFixtureSchedule.ForInnings(innings);
                labelByOption.TryGetValue(winner.Option, out var winnerLabel);
                if (winnerLabel is null)
                {
                    winnerLabel = winner.Option == "batting"
                        ? innings % 2 == 1 ? fixture.Home.Name : fixture.Away.Name
                        : innings % 2 == 1 ? fixture.Away.Name : fixture.Home.Name;
                }
                return new FanPulseHistoryResponse(
                    first.PollId,
                    $"Momentum in over {over}",
                    innings,
                    over,
                    group.Count(),
                    winnerLabel,
                    (int)Math.Round(winner.Votes * 100d / group.Count()),
                    overBalls.Sum(ball => ball.TotalRuns));
            })
            .Where(result => result is not null)
            .Select(result => result!)
            .OrderByDescending(result => result.Innings)
            .ThenByDescending(result => result.Over)
            .Take(12)
            .ToList();
    }
}

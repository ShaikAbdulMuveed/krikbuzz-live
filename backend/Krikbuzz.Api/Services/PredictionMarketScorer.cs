using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public static class PredictionMarketScorer
{
    public static async Task<bool> ScoreAsync(
        MatchDbContext db,
        BallDelivery delivery,
        bool inningsComplete,
        CancellationToken cancellationToken)
    {
        var legalBalls = (delivery.Over - 1) * 6
            + (delivery.LegalDelivery ? delivery.BallInOver : delivery.BallInOver - 1);
        var balls = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == delivery.MatchId && ball.Innings == delivery.Innings)
            .OrderBy(ball => ball.Seq)
            .ToListAsync(cancellationToken);
        var pending = await db.Predictions
            .Where(prediction =>
                prediction.MatchId == delivery.MatchId
                && prediction.Innings == delivery.Innings
                && prediction.Market != PredictionMarkets.NextOver
                && prediction.PointsScored == null)
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var changed = false;

        foreach (var prediction in pending)
        {
            if (prediction.Market == PredictionMarkets.Winner)
            {
                continue;
            }

            var targetBalls = TargetBalls(prediction.Market);
            if (targetBalls > 0 && legalBalls < targetBalls && !inningsComplete)
            {
                continue;
            }

            var result = prediction.Market switch
            {
                PredictionMarkets.Powerplay => MilestoneBucket(
                    balls.Where(ball => ball.Over <= 6).Sum(ball => ball.TotalRuns),
                    prediction.Selection),
                PredictionMarkets.TenOvers => MilestoneBucket(
                    balls.Where(ball => ball.Over <= 10).Sum(ball => ball.TotalRuns),
                    prediction.Selection),
                PredictionMarkets.FifteenOvers => MilestoneBucket(
                    balls.Where(ball => ball.Over <= 15).Sum(ball => ball.TotalRuns),
                    prediction.Selection),
                PredictionMarkets.InningsTotal => MilestoneBucket(
                    balls.Sum(ball => ball.TotalRuns),
                    prediction.Selection),
                PredictionMarkets.TopBatter => TopBatter(balls),
                PredictionMarkets.TopBowler => TopBowler(balls),
                _ => null
            };
            if (result is null || !inningsComplete && prediction.Market is PredictionMarkets.TopBatter or PredictionMarkets.TopBowler)
            {
                continue;
            }

            prediction.Result = result;
            prediction.ActualRuns = ActualRuns(prediction.Market, balls);
            prediction.PointsScored = string.Equals(
                prediction.Selection,
                result,
                StringComparison.Ordinal) ? 10 : 0;
            prediction.ScoredAtUtc = now;
            changed = true;
        }

        if (inningsComplete && delivery.Innings % 2 == 0)
        {
            changed |= await ScoreWinnerAsync(db, delivery, balls, now, cancellationToken);
        }

        return changed;
    }

    private static async Task<bool> ScoreWinnerAsync(
        MatchDbContext db,
        BallDelivery completedBall,
        IReadOnlyList<BallDelivery> secondInnings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var firstRuns = await db.Balls.AsNoTracking()
            .Where(ball =>
                ball.MatchId == completedBall.MatchId
                && ball.Innings == completedBall.Innings - 1)
            .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken);
        var secondRuns = secondInnings.Sum(ball => ball.TotalRuns);
        var winner = secondRuns > firstRuns
            ? completedBall.AwayTeam
            : secondRuns == firstRuns ? "Tie" : completedBall.HomeTeam;
        var predictions = await db.Predictions
            .Where(prediction =>
                prediction.MatchId == completedBall.MatchId
                && prediction.Innings == completedBall.Innings - 1
                && prediction.Market == PredictionMarkets.Winner
                && prediction.PointsScored == null)
            .ToListAsync(cancellationToken);
        foreach (var prediction in predictions)
        {
            prediction.Result = winner;
            prediction.ActualRuns = secondRuns;
            prediction.PointsScored = prediction.Selection == winner ? 15 : 0;
            prediction.ScoredAtUtc = now;
        }

        return predictions.Count > 0;
    }

    private static string TopBatter(IReadOnlyList<BallDelivery> balls) =>
        balls.Where(ball => ball.BatterRuns > 0)
            .GroupBy(ball => ball.BatterName)
            .Select(group => new { Name = group.Key, Runs = group.Sum(ball => ball.BatterRuns) })
            .OrderByDescending(item => item.Runs)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => item.Name)
            .FirstOrDefault() ?? "No batter";

    private static string TopBowler(IReadOnlyList<BallDelivery> balls) =>
        balls.GroupBy(ball => ball.BowlerName)
            .Select(group => new
            {
                Name = group.Key,
                Wickets = group.Count(ball => ball.Wicket && ball.DismissalType != "runOut"),
                Runs = group.Sum(ball => ball.BatterRuns + (ball.ExtraType is "wide" or "noBall" ? ball.Extras : 0))
            })
            .OrderByDescending(item => item.Wickets)
            .ThenBy(item => item.Runs)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => item.Name)
            .FirstOrDefault() ?? "No bowler";

    private static int TargetBalls(string market) => market switch
    {
        PredictionMarkets.Powerplay => 36,
        PredictionMarkets.TenOvers => 60,
        PredictionMarkets.FifteenOvers => 90,
        PredictionMarkets.InningsTotal => 120,
        _ => 0
    };

    private static int ActualRuns(string market, IReadOnlyList<BallDelivery> balls) =>
        market switch
        {
            PredictionMarkets.Powerplay => balls.Where(ball => ball.Over <= 6).Sum(ball => ball.TotalRuns),
            PredictionMarkets.TenOvers => balls.Where(ball => ball.Over <= 10).Sum(ball => ball.TotalRuns),
            PredictionMarkets.FifteenOvers => balls.Where(ball => ball.Over <= 15).Sum(ball => ball.TotalRuns),
            PredictionMarkets.InningsTotal => balls.Sum(ball => ball.TotalRuns),
            _ => 0
        };

    private static string MilestoneBucket(int runs, string selection)
    {
        if (TryParseRange(selection, out var minimum, out var maximum)
            && runs >= minimum
            && (maximum is null || runs <= maximum))
        {
            return selection;
        }

        return $"Actual: {runs}";
    }

    private static bool TryParseRange(string value, out int minimum, out int? maximum)
    {
        minimum = 0;
        maximum = null;
        if (value.EndsWith("+", StringComparison.Ordinal)
            && int.TryParse(value[..^1], out minimum))
        {
            return true;
        }

        var parts = value.Split('-', StringSplitOptions.TrimEntries);
        if (parts.Length == 2
            && int.TryParse(parts[0], out minimum)
            && int.TryParse(parts[1], out var upper))
        {
            maximum = upper;
            return true;
        }

        return false;
    }
}

using System.Globalization;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Services;

public static class MatchFactBuilder
{
    public static IReadOnlyDictionary<string, string> Build(
        Match match,
        IReadOnlyCollection<BallDelivery> balls)
    {
        var orderedBalls = balls.OrderBy(ball => ball.Seq).ToArray();
        var currentInnings = orderedBalls.LastOrDefault()?.Innings ?? 1;
        var inningsBalls = orderedBalls
            .Where(ball => ball.Innings == currentInnings)
            .ToArray();
        var latestBall = orderedBalls.LastOrDefault();
        var storedTeam = currentInnings % 2 == 1 ? latestBall?.HomeTeam : latestBall?.AwayTeam;
        var team = string.IsNullOrWhiteSpace(storedTeam)
            ? currentInnings % 2 == 1 ? match.HomeTeam : match.AwayTeam
            : storedTeam;
        var scorecard = ScorecardResponse.From(inningsBalls);
        var runRate = scorecard.RunRate.ToString("0.00", CultureInfo.InvariantCulture);

        var topScorer = inningsBalls
            .Where(ball => ball.BatterRuns > 0)
            .GroupBy(ball => ball.BatterName)
            .Select(group => new
            {
                Name = group.Key,
                Runs = group.Sum(ball => ball.BatterRuns)
            })
            .OrderByDescending(player => player.Runs)
            .ThenBy(player => player.Name, StringComparer.Ordinal)
            .FirstOrDefault();

        var facts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["score"] = $"{team} have {scorecard.Runs} runs for {scorecard.Wickets} wickets after {scorecard.Overs} overs (run rate {runRate}).",
            ["wickets"] = $"{team} have lost {scorecard.Wickets} wickets.",
            ["overs"] = $"{team} have faced {scorecard.Overs} overs.",
            ["runRate"] = $"{team}'s run rate is {runRate} runs per over.",
            ["topScorer"] = topScorer is null
                ? $"No batter has scored runs for {team} yet."
                : $"{topScorer.Name} is the top scorer for {team} with {topScorer.Runs} runs.",
            ["lastBall"] = FormatLastBall(orderedBalls.LastOrDefault())
        };

        return facts;
    }

    private static string FormatLastBall(BallDelivery? ball)
    {
        if (ball is null)
        {
            return "No deliveries have been recorded yet.";
        }

        var outcome = ball.Wicket
            ? "a wicket"
            : ball.TotalRuns == 0
                ? "no runs"
                : $"{ball.TotalRuns} run{(ball.TotalRuns == 1 ? string.Empty : "s")}";
        return $"The last recorded delivery was innings {ball.Innings}, over {ball.Over}, ball {ball.BallInOver}: {outcome}.";
    }
}

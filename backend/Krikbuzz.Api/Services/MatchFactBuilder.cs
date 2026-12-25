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
        var topBowler = inningsBalls
            .GroupBy(ball => ball.BowlerName)
            .Select(group => new
            {
                Name = group.Key,
                Wickets = group.Count(ball => ball.Wicket && ball.DismissalType != "runOut"),
                Runs = group.Sum(ball =>
                    ball.BatterRuns + (ball.ExtraType is "wide" or "noBall" ? ball.Extras : 0))
            })
            .OrderByDescending(bowler => bowler.Wickets)
            .ThenBy(bowler => bowler.Runs)
            .ThenBy(bowler => bowler.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        var fours = inningsBalls.Count(ball => ball.BatterRuns == 4);
        var sixes = inningsBalls.Count(ball => ball.BatterRuns == 6);
        var currentOverBalls = inningsBalls.Where(ball => ball.Over == latestBall?.Over).ToArray();
        var currentOverRuns = currentOverBalls.Sum(ball => ball.TotalRuns);
        var projected = scorecard.LegalBalls > 0
            ? (int)Math.Round(scorecard.Runs * 120d / scorecard.LegalBalls)
            : 0;
        var firstInningsRuns = currentInnings % 2 == 0
            ? orderedBalls
                .Where(ball => ball.Innings == currentInnings - 1)
                .Sum(ball => ball.BatterRuns + ball.Extras)
            : 0;
        var target = firstInningsRuns + 1;
        var ballsRemaining = Math.Max(0, 120 - scorecard.LegalBalls);
        var runsNeeded = Math.Max(0, target - scorecard.Runs);
        var requiredRate = ballsRemaining == 0
            ? 0
            : runsNeeded * 6d / ballsRemaining;

        var facts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["score"] = $"{team} have {scorecard.Runs} runs for {scorecard.Wickets} wickets after {scorecard.Overs} overs (run rate {runRate}).",
            ["wickets"] = $"{team} have lost {scorecard.Wickets} wickets.",
            ["overs"] = $"{team} have faced {scorecard.Overs} overs.",
            ["runRate"] = $"{team}'s run rate is {runRate} runs per over.",
            ["topScorer"] = topScorer is null
                ? $"No batter has scored runs for {team} yet."
                : $"{topScorer.Name} is the top scorer for {team} with {topScorer.Runs} runs.",
            ["topBowler"] = topBowler is null
                ? "No bowler has been recorded yet."
                : $"{topBowler.Name} has {topBowler.Wickets} wicket{(topBowler.Wickets == 1 ? string.Empty : "s")} for {topBowler.Runs} runs.",
            ["boundaries"] = $"{team} have scored {fours} four{(fours == 1 ? string.Empty : "s")} and {sixes} six{(sixes == 1 ? string.Empty : "es")}.",
            ["currentOver"] = $"In the current over, {team} have {currentOverRuns} run{(currentOverRuns == 1 ? string.Empty : "s")}.",
            ["projectedScore"] = scorecard.LegalBalls == 0
                ? $"A projected score is not available for {team} yet."
                : $"{team} are projected to finish on {projected} runs at the current rate.",
            ["chase"] = currentInnings % 2 == 0
                ? $"{team} need {runsNeeded} runs from {ballsRemaining} balls to reach {target}; the required rate is {requiredRate:0.00}."
                : $"{team} are batting first, so a chase target is not available yet.",
            ["lastBall"] = FormatLastBall(orderedBalls.LastOrDefault()),
            ["predictionRules"] =
                "Choose one prediction per fan per market and target. The next-over market locks when that over starts. " +
                "Its buckets are 0-5, 6-10, and 11+ runs: an exact bucket earns 10 points, an adjacent bucket earns 3, and other results earn 0. " +
                "Milestone, innings-total, top-batter, and top-bowler selections earn 10 points for an exact result; match winner earns 15. " +
                "Markets lock at their target, and winner and player markets lock after the powerplay.",
            ["leaderboardRules"] =
                "The live leaderboard totals points from each fan's scored predictions. Fans are ordered by points, then by display name. " +
                "Pending predictions appear in a fan's history but add no points until the result is known.",
            ["chatRules"] =
                "Fan chat is public to read, but only signed-in, email-verified fans can post. A fan can send up to 5 messages in 10 seconds. " +
                "Messages are checked by AI moderation and abusive messages are blocked.",
            ["accountRules"] =
                "You can watch scores, chat history, and the public leaderboard without signing in. " +
                "You can sign in with either your email address or an unambiguous display name. " +
                "Posting, predicting, private prediction history, and account settings require a signed-in and email-verified account.",
            ["askHelp"] =
                "You can ask about the stored score, wickets, overs, run rate, current over, last ball, chase equation, projected score, " +
                "top scorer, top bowler, boundaries, prediction rules, leaderboard rules, chat rules, or account requirements."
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

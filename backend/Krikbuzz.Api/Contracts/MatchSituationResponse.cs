using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Contracts;

public sealed record MatchSituationResponse(
    int InningsNumber,
    int? FirstInningsScore,
    int? Target,
    int? RunsToWin,
    int BallsRemaining,
    decimal? RequiredRunRate,
    int? ProjectedScore,
    string? Result)
{
    public static MatchSituationResponse From(
        string homeTeam,
        string awayTeam,
        IEnumerable<BallDelivery> balls)
    {
        var orderedBalls = balls.OrderBy(ball => ball.Seq).ToArray();
        var currentInnings = orderedBalls.Select(ball => ball.Innings).DefaultIfEmpty(1).Max();
        var inningsNumber = (currentInnings - 1) % 2 + 1;
        var scorecard = ScorecardResponse.From(orderedBalls);
        var firstInningsScore = inningsNumber == 2
            ? orderedBalls
                .Where(ball => ball.Innings == currentInnings - 1)
                .Sum(ball => ball.TotalRuns)
            : (int?)null;
        int? target = firstInningsScore.HasValue ? firstInningsScore.Value + 1 : null;
        int? runsToWin = target.HasValue ? Math.Max(0, target.Value - scorecard.Runs) : null;
        var ballsRemaining = Math.Max(0, CricketInningsRules.LegalBallsPerInnings - scorecard.LegalBalls);
        var inningsComplete = CricketInningsRules.IsComplete(scorecard.LegalBalls, scorecard.Wickets);
        var requiredRunRate = target.HasValue && ballsRemaining > 0
            ? Math.Round((decimal)runsToWin!.Value * 6 / ballsRemaining, 2, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        var projectedScore = inningsNumber == 1 && !inningsComplete && scorecard.LegalBalls > 0
            ? (int?)Math.Round((decimal)scorecard.Runs * CricketInningsRules.LegalBallsPerInnings
                / scorecard.LegalBalls, MidpointRounding.AwayFromZero)
            : null;
        var result = GetResult(
            inningsNumber,
            scorecard,
            target,
            homeTeam,
            awayTeam);
        if (result is not null)
        {
            requiredRunRate = null;
        }

        return new MatchSituationResponse(
            inningsNumber,
            firstInningsScore,
            target,
            runsToWin,
            ballsRemaining,
            requiredRunRate,
            projectedScore,
            result);
    }

    private static string? GetResult(
        int inningsNumber,
        ScorecardResponse scorecard,
        int? target,
        string homeTeam,
        string awayTeam)
    {
        if (inningsNumber != 2 || !target.HasValue)
        {
            return null;
        }

        var inningsComplete = CricketInningsRules.IsComplete(scorecard.LegalBalls, scorecard.Wickets)
            || scorecard.Runs >= target.Value;
        if (!inningsComplete)
        {
            return null;
        }

        if (scorecard.Runs >= target.Value)
        {
            var wicketsRemaining = CricketInningsRules.WicketsPerInnings - scorecard.Wickets;
            var battingTeam = awayTeam;
            return wicketsRemaining > 0
                ? $"{battingTeam} won by {wicketsRemaining} wickets"
                : $"{battingTeam} won the match";
        }

        if (scorecard.Runs == target.Value - 1)
        {
            return "Match tied";
        }

        var runsMargin = target.Value - 1 - scorecard.Runs;
        return $"{homeTeam} won by {runsMargin} runs";
    }
}

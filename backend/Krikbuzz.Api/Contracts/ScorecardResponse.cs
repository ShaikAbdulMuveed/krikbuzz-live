using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record ScorecardResponse(
    int Innings,
    int Runs,
    int Wickets,
    int LegalBalls,
    string Overs,
    decimal RunRate)
{
    public static ScorecardResponse From(IEnumerable<BallDelivery> balls)
    {
        var currentInnings = balls.Select(ball => ball.Innings).DefaultIfEmpty(1).Max();
        var inningsBalls = balls.Where(ball => ball.Innings == currentInnings).ToArray();
        var legalBalls = inningsBalls.Count(ball => ball.LegalDelivery);
        var runs = inningsBalls.Sum(ball => ball.TotalRuns);
        var wickets = inningsBalls.Count(ball => ball.Wicket);
        var overs = $"{legalBalls / 6}.{legalBalls % 6}";
        var runRate = legalBalls == 0
            ? 0
            : Math.Round((decimal)runs * 6 / legalBalls, 2, MidpointRounding.AwayFromZero);

        return new ScorecardResponse(currentInnings, runs, wickets, legalBalls, overs, runRate);
    }
}

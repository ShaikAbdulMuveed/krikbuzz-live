using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record BatterFiguresResponse(
    string Name,
    int Runs,
    int BallsFaced,
    int Fours,
    int Sixes,
    double StrikeRate,
    bool OnStrike)
{
    public static IReadOnlyList<BatterFiguresResponse> From(
        IEnumerable<BallDelivery> balls,
        string striker,
        string nonStriker)
    {
        var deliveries = balls.ToArray();
        return new[] { striker, nonStriker }
            .Distinct(StringComparer.Ordinal)
            .Select(name =>
            {
                var batterDeliveries = deliveries
                    .Where(ball => ball.BatterName == name)
                    .ToArray();
                var runs = batterDeliveries.Sum(ball => ball.BatterRuns);
                var ballsFaced = batterDeliveries.Count(ball => ball.ExtraType != "wide");

                return new BatterFiguresResponse(
                    name,
                    runs,
                    ballsFaced,
                    batterDeliveries.Count(ball => ball.BatterRuns == 4),
                    batterDeliveries.Count(ball => ball.BatterRuns == 6),
                    ballsFaced == 0 ? 0 : Math.Round(runs * 100d / ballsFaced, 2),
                    name == striker);
            })
            .ToArray();
    }
}

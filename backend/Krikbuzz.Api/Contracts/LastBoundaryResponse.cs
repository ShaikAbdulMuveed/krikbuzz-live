using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record LastBoundaryResponse(int Runs, int Over, int Ball, int BallsAgo)
{
    public static LastBoundaryResponse? From(IEnumerable<BallDelivery> balls)
    {
        var deliveries = balls.OrderBy(ball => ball.Seq).ToArray();
        var boundary = deliveries.LastOrDefault(ball => ball.BatterRuns is 4 or 6);
        if (boundary is null)
        {
            return null;
        }

        var ballsAgo = deliveries.Count(ball =>
            ball.Seq > boundary.Seq && ball.LegalDelivery);

        return new LastBoundaryResponse(
            boundary.BatterRuns,
            boundary.Over,
            boundary.BallInOver,
            ballsAgo);
    }
}

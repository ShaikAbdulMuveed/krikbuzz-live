using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record OverSummaryResponse(
    int Innings,
    int Over,
    int Runs,
    int Wickets,
    int DotBalls,
    IReadOnlyList<OverDeliverySummaryResponse> Deliveries)
{
    public static OverSummaryResponse? From(IEnumerable<BallDelivery> balls)
    {
        var completedOver = balls
            .GroupBy(ball => new { ball.Innings, ball.Over })
            .Where(group => group.Count(ball => ball.LegalDelivery) >= 6)
            .OrderByDescending(group => group.Key.Innings)
            .ThenByDescending(group => group.Key.Over)
            .FirstOrDefault();

        if (completedOver is null)
        {
            return null;
        }

        var deliveries = completedOver
            .OrderBy(ball => ball.Seq)
            .Select(ball => new OverDeliverySummaryResponse(
                ball.BallInOver,
                ball.BatterName,
                ball.TotalRuns,
                ball.Wicket,
                ball.DismissedBatterName,
                ball.LegalDelivery && !ball.Wicket && ball.TotalRuns == 0,
                ball.ExtraType))
            .ToArray();

        return new OverSummaryResponse(
            completedOver.Key.Innings,
            completedOver.Key.Over,
            deliveries.Sum(delivery => delivery.TotalRuns),
            deliveries.Count(delivery => delivery.Wicket),
            deliveries.Count(delivery => delivery.DotBall),
            deliveries);
    }
}

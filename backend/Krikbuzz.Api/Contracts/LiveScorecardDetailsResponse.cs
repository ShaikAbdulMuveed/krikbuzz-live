using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record LiveScorecardDetailsResponse(
    IReadOnlyList<BatterFiguresResponse> CurrentBatters,
    OverSummaryResponse? CurrentOver,
    LastBoundaryResponse? LastBoundary)
{
    public static LiveScorecardDetailsResponse From(
        IEnumerable<BallDelivery> balls,
        string striker,
        string nonStriker,
        bool inningsComplete)
    {
        var deliveries = balls.OrderBy(ball => ball.Seq).ToArray();
        var latestOver = deliveries
            .GroupBy(ball => ball.Over)
            .OrderByDescending(group => group.Key)
            .FirstOrDefault();
        var currentOver = !inningsComplete
            && latestOver is not null
            && latestOver.Count(ball => ball.LegalDelivery) < 6
                ? OverSummaryResponse.ForOver(
                    deliveries,
                    deliveries[^1].Innings,
                    latestOver.Key)
                : null;

        return new LiveScorecardDetailsResponse(
            inningsComplete
                ? []
                : BatterFiguresResponse.From(deliveries, striker, nonStriker),
            currentOver,
            LastBoundaryResponse.From(deliveries));
    }
}

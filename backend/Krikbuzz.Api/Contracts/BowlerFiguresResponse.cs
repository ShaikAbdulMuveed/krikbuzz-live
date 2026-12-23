using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record BowlerFiguresResponse(
    string Name,
    int LegalBalls,
    string Overs,
    int RunsConceded,
    int Wickets)
{
    public static BowlerFiguresResponse From(string name, IEnumerable<BallDelivery> balls)
    {
        var deliveries = balls.ToArray();
        var legalBalls = deliveries.Count(ball => ball.LegalDelivery);
        var runsConceded = deliveries.Sum(ball =>
            ball.BatterRuns
            + (ball.ExtraType is "wide" or "noBall" ? ball.Extras : 0));
        var wickets = deliveries.Count(ball =>
            ball.Wicket
            && (ball.DismissalType is "bowled" or "caught" or "lbw" or "stumped"));

        return new BowlerFiguresResponse(
            name,
            legalBalls,
            $"{legalBalls / 6}.{legalBalls % 6}",
            runsConceded,
            wickets);
    }
}

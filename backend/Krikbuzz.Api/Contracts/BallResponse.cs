using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record BallResponse(
    int Seq,
    int Innings,
    int Over,
    int Ball,
    int BatterRuns,
    int Extras,
    int TotalRuns,
    string? ExtraType,
    bool Wicket,
    bool LegalDelivery,
    string? Commentary,
    DateTimeOffset DeliveredAtUtc)
{
    public static BallResponse From(BallDelivery ball) => new(
        ball.Seq,
        ball.Innings,
        ball.Over,
        ball.BallInOver,
        ball.BatterRuns,
        ball.Extras,
        ball.TotalRuns,
        ball.ExtraType,
        ball.Wicket,
        ball.LegalDelivery,
        ball.Commentary,
        ball.DeliveredAtUtc);
}

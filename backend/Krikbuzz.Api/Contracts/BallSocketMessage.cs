namespace Krikbuzz.Api.Contracts;

public sealed record BallSocketMessage(
    string Type,
    int Seq,
    int Innings,
    int Over,
    int Ball,
    string BatterName,
    int BatterRuns,
    int Extras,
    int TotalRuns,
    string? ExtraType,
    bool Wicket,
    bool LegalDelivery,
    string? Commentary,
    DateTimeOffset DeliveredAtUtc,
    string BowlerName = "Unrecorded bowler",
    int CompletedRuns = 0,
    string? DismissalType = null,
    string? DismissedBatterName = null,
    bool IsFreeHit = false)
{
    public static BallSocketMessage From(BallResponse ball) => new(
        "ball",
        ball.Seq,
        ball.Innings,
        ball.Over,
        ball.Ball,
        ball.BatterName,
        ball.BatterRuns,
        ball.Extras,
        ball.TotalRuns,
        ball.ExtraType,
        ball.Wicket,
        ball.LegalDelivery,
        ball.Commentary,
        ball.DeliveredAtUtc,
        ball.BowlerName,
        ball.CompletedRuns,
        ball.DismissalType,
        ball.DismissedBatterName,
        ball.IsFreeHit);
}

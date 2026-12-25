using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record BallResponse(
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
    bool IsFreeHit = false,
    string HomeTeam = "",
    string AwayTeam = "",
    string? CommentarySource = null)
{
    public static BallResponse From(BallDelivery ball) => new(
        ball.Seq,
        ball.Innings,
        ball.Over,
        ball.BallInOver,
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
        ball.IsFreeHit,
        ball.HomeTeam,
        ball.AwayTeam,
        ball.Commentary is null
            ? null
            : ball.CommentaryStatus == BallCommentaryStatuses.Completed
                ? "ai"
                : ball.CommentaryStatus == BallCommentaryStatuses.Cached
                    ? "ai-cache"
                    : "template");
}

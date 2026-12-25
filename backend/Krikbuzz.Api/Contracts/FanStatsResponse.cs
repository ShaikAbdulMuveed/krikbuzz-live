namespace Krikbuzz.Api.Contracts;

public sealed record FanBadge(string Id, string Label, string Description);

public sealed record FanStatsResponse(
    int TotalPoints,
    int Predictions,
    int ScoredPredictions,
    int ExactCalls,
    int AccuracyPercent,
    int CurrentStreak,
    int BestStreak,
    IReadOnlyList<FanBadge> Badges);

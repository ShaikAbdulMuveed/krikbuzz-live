namespace Krikbuzz.Api.Contracts;

public sealed record OverDeliverySummaryResponse(
    int Ball,
    string BatterName,
    int TotalRuns,
    bool Wicket,
    string? DismissedBatterName,
    bool DotBall,
    string? ExtraType);

using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed record PredictionResponse(
    Guid Id,
    int Innings,
    int Over,
    string Bucket,
    int? ActualRuns,
    int? PointsScored,
    DateTimeOffset CreatedAtUtc,
    string Market = PredictionMarkets.NextOver,
    string Selection = "",
    string? Result = null,
    DateTimeOffset? ScoredAtUtc = null,
    string TeamName = "");

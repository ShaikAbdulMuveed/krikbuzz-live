namespace Krikbuzz.Api.Contracts;

public sealed record PredictionResponse(
    Guid Id,
    int Innings,
    int Over,
    string Bucket,
    int? ActualRuns,
    int? PointsScored,
    DateTimeOffset CreatedAtUtc);

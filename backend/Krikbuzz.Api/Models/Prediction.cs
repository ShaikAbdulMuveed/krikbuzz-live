namespace Krikbuzz.Api.Models;

public sealed class Prediction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string MatchId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string Market { get; set; } = PredictionMarkets.NextOver;

    public int Innings { get; set; }

    public int Over { get; set; }

    public string Bucket { get; set; } = string.Empty;

    public string Selection { get; set; } = string.Empty;

    public string? Result { get; set; }

    public int? ActualRuns { get; set; }

    public int? PointsScored { get; set; }

    public DateTimeOffset? ScoredAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

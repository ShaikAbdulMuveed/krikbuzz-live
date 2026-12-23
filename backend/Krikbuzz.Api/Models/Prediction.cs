namespace Krikbuzz.Api.Models;

public sealed class Prediction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string MatchId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public int Innings { get; set; }

    public int Over { get; set; }

    public string Bucket { get; set; } = string.Empty;

    public int? ActualRuns { get; set; }

    public int? PointsScored { get; set; }

    public DateTimeOffset? ScoredAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

namespace Krikbuzz.Api.Models;

public sealed class BallDelivery
{
    public string MatchId { get; set; } = string.Empty;

    public int Seq { get; set; }

    public string HomeTeam { get; set; } = string.Empty;

    public string AwayTeam { get; set; } = string.Empty;

    public int Innings { get; set; }

    public int Over { get; set; }

    public int BallInOver { get; set; }

    public int DeliveryInOver { get; set; }

    public string BatterName { get; set; } = "Arjun Mehta";

    public string NonStrikerName { get; set; } = "Rohan Verma";

    public string BowlerName { get; set; } = "Unrecorded bowler";

    public int BatterRuns { get; set; }

    public int Extras { get; set; }

    public int CompletedRuns { get; set; }

    public string? ExtraType { get; set; }

    public bool Wicket { get; set; }

    public string? DismissalType { get; set; }

    public string? DismissedBatterName { get; set; }

    public bool LegalDelivery { get; set; }

    public bool IsFreeHit { get; set; }

    public string? Commentary { get; set; }

    public string CommentaryStatus { get; set; } = BallCommentaryStatuses.Skipped;

    public int CommentaryAttempts { get; set; }

    public DateTimeOffset? CommentaryRetryAfterUtc { get; set; }

    public DateTimeOffset DeliveredAtUtc { get; set; }

    public int TotalRuns => BatterRuns + Extras;
}

public static class BallCommentaryStatuses
{
    public const string Pending = "pending";
    public const string Processing = "processing";
    public const string Completed = "completed";
    public const string Cached = "cached";
    public const string Failed = "failed";
    public const string Skipped = "skipped";
}

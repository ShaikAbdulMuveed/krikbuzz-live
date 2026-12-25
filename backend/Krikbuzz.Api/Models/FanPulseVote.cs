namespace Krikbuzz.Api.Models;

public sealed class FanPulseVote
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string MatchId { get; set; } = string.Empty;

    public string PollId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string Option { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }
}

namespace Krikbuzz.Api.Models;

public sealed class ChatMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string MatchId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }
}

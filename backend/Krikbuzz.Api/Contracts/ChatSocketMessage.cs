namespace Krikbuzz.Api.Contracts;

public sealed record ChatSocketMessage(
    string Type,
    Guid Id,
    string Name,
    string Text,
    DateTimeOffset CreatedAtUtc)
{
    public static ChatSocketMessage From(ChatResponse chat) => new(
        "chat",
        chat.Id,
        chat.Name,
        chat.Text,
        chat.CreatedAtUtc);
}

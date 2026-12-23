namespace Krikbuzz.Api.Contracts;

public sealed record ChatSocketMessage(
    string Type,
    Guid Id,
    Guid UserId,
    string Name,
    string Text,
    DateTimeOffset CreatedAtUtc)
{
    public static ChatSocketMessage From(ChatResponse chat) => new(
        "chat",
        chat.Id,
        chat.UserId,
        chat.Name,
        chat.Text,
        chat.CreatedAtUtc);
}

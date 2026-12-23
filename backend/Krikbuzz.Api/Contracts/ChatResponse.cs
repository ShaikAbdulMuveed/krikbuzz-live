namespace Krikbuzz.Api.Contracts;

public sealed record ChatResponse(
    Guid Id,
    Guid UserId,
    string Name,
    string Text,
    DateTimeOffset CreatedAtUtc);

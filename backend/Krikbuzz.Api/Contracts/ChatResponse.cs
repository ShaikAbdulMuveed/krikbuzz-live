namespace Krikbuzz.Api.Contracts;

public sealed record ChatResponse(
    Guid Id,
    string Name,
    string Text,
    DateTimeOffset CreatedAtUtc);

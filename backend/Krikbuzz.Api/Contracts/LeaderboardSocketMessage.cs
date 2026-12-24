namespace Krikbuzz.Api.Contracts;

public sealed record LeaderboardSocketMessage(
    string Type,
    IReadOnlyList<LeaderboardEntry> Entries);

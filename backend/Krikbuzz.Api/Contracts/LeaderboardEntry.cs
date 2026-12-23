namespace Krikbuzz.Api.Contracts;

public sealed record LeaderboardEntry(
    int Rank,
    Guid UserId,
    string Name,
    int Points,
    int Predictions);

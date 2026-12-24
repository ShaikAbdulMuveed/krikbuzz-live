namespace Krikbuzz.Api.Contracts;

public sealed record LeaderboardEntry(
    int Rank,
    string Name,
    int Points,
    int Predictions,
    bool IsCurrentUser = false);

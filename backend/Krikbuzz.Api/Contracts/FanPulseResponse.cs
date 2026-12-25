namespace Krikbuzz.Api.Contracts;

public sealed record FanPulseOption(
    string Id,
    string Label,
    int Votes,
    int Percentage);

public sealed record FanPulseResponse(
    string Type,
    string PollId,
    string Question,
    int Innings,
    int Over,
    int TotalVotes,
    IReadOnlyList<FanPulseOption> Options,
    string? CurrentUserOption = null);

namespace Krikbuzz.Api.Contracts;

public sealed record FanPulseHistoryResponse(
    string PollId,
    string Question,
    int Innings,
    int Over,
    int TotalVotes,
    string CrowdPick,
    int CrowdPercentage,
    int ActualRuns);

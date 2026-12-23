namespace Krikbuzz.Api.Contracts;

public sealed record MatchResponse(
    string Id,
    string HomeTeam,
    string AwayTeam,
    string Status,
    int LastSeq,
    ScorecardResponse Scorecard,
    BowlerFiguresResponse? CurrentBowler,
    IReadOnlyList<BowlerFiguresResponse> BowlingFigures);

namespace Krikbuzz.Api.Contracts;

public sealed record MatchResponse(
    string Id,
    string HomeTeam,
    string AwayTeam,
    string Status,
    int LastSeq,
    ScorecardResponse Scorecard,
    MatchSituationResponse Situation,
    BowlerFiguresResponse? CurrentBowler,
    IReadOnlyList<BowlerFiguresResponse> BowlingFigures,
    OverSummaryResponse? LastCompletedOver,
    LiveScorecardDetailsResponse LiveDetails);

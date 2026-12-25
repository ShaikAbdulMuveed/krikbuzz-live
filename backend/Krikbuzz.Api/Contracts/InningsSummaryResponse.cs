namespace Krikbuzz.Api.Contracts;

public sealed record InningsHighlight(
    string Title,
    string Text);

public sealed record InningsSummaryResponse(
    int Innings,
    string Team,
    int Runs,
    int Wickets,
    string Overs,
    IReadOnlyList<InningsHighlight> Highlights);

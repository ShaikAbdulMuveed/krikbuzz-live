namespace Krikbuzz.Api.Contracts;

public sealed record PredictionMarketOption(
    string Value,
    string Label);

public sealed record PredictionMarketDefinition(
    string Id,
    string Label,
    string Prompt,
    int Inns,
    int LockAtOver,
    bool Locked,
    IReadOnlyList<PredictionMarketOption> Options,
    string TeamName = "");

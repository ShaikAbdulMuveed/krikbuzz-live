namespace Krikbuzz.Api.Contracts;

public sealed record CommentarySocketMessage(
    string Type,
    int Seq,
    string Commentary,
    string Source = "ai");

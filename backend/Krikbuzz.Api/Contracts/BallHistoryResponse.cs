namespace Krikbuzz.Api.Contracts;

public sealed record BallHistoryResponse(IReadOnlyList<BallResponse> Balls);

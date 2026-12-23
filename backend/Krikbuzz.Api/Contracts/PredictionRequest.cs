using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed record PredictionRequest(
    [property: Range(1, int.MaxValue)] int Innings,
    [property: Range(1, 20)] int Over,
    [property: Required, MaxLength(8)] string Bucket);

using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed class PredictionRequest
{
    [Range(1, int.MaxValue)]
    public int Innings { get; init; }

    [Range(1, 20)]
    public int Over { get; init; }

    [Required, MaxLength(8)]
    public string Bucket { get; init; } = string.Empty;
}

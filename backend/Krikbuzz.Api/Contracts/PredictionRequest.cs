using System.ComponentModel.DataAnnotations;
using Krikbuzz.Api.Models;

namespace Krikbuzz.Api.Contracts;

public sealed class PredictionRequest
{
    [Range(1, int.MaxValue)]
    public int Innings { get; init; }

    [Range(1, 20)]
    public int Over { get; init; }

    [MaxLength(8)]
    public string Bucket { get; init; } = string.Empty;

    [MaxLength(32)]
    public string Market { get; init; } = PredictionMarkets.NextOver;

    [MaxLength(120)]
    public string Selection { get; init; } = string.Empty;
}

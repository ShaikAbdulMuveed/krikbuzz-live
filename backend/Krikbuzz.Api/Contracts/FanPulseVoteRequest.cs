using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed class FanPulseVoteRequest
{
    [Required, MaxLength(24)]
    public string Option { get; init; } = string.Empty;
}

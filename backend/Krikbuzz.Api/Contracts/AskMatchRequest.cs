using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed class AskMatchRequest
{
    [Required, MinLength(1), MaxLength(500)]
    public string Question { get; init; } = string.Empty;
}

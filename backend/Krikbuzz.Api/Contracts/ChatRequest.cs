using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed class ChatRequest
{
    [Required, MinLength(1), MaxLength(1000)]
    public string Text { get; init; } = string.Empty;
}

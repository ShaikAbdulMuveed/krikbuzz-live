using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed record ChatRequest(
    [property: Required, MinLength(1), MaxLength(1000)] string Text);

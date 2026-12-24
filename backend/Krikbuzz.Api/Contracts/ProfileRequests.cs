using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed class UpdateProfileRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public string Name { get; init; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required, MinLength(1), MaxLength(128)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required, MinLength(8), MaxLength(128)]
    public string NewPassword { get; init; } = string.Empty;
}

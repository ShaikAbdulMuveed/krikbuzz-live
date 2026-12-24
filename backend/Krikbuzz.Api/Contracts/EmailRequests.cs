using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed class EmailChangeRequest
{
    [Required, EmailAddress, MaxLength(320)]
    public string NewEmail { get; init; } = string.Empty;
}

public sealed class EmailOtpConfirmationRequest
{
    [Required, RegularExpression(@"^\d{6}$")]
    public string Code { get; init; } = string.Empty;
}

public sealed class PasswordResetRequest
{
    [Required, EmailAddress, MaxLength(320)]
    public string Email { get; init; } = string.Empty;
}

public sealed class CompletePasswordResetRequest
{
    [Required, EmailAddress, MaxLength(320)]
    public string Email { get; init; } = string.Empty;

    [Required, RegularExpression(@"^\d{6}$")]
    public string Code { get; init; } = string.Empty;

    [Required, MinLength(8), MaxLength(128)]
    public string NewPassword { get; init; } = string.Empty;
}

public sealed class CompleteSignupRequest
{
    [Required, EmailAddress, MaxLength(320)]
    public string Email { get; init; } = string.Empty;

    [Required, MinLength(1), MaxLength(128)]
    public string Password { get; init; } = string.Empty;

    [Required, RegularExpression(@"^\d{6}$")]
    public string Code { get; init; } = string.Empty;
}

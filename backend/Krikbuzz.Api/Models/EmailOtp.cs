namespace Krikbuzz.Api.Models;

public sealed class EmailOtp
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public string DestinationEmail { get; set; } = string.Empty;

    public string CodeHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAtUtc { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public int Attempts { get; set; }
}

public static class EmailOtpPurposes
{
    public const string VerifyEmail = "verify-email";
    public const string ChangeEmail = "change-email";
    public const string ResetPassword = "reset-password";
}

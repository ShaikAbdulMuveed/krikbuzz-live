namespace Krikbuzz.Api.Models;

public sealed class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Email { get; set; } = string.Empty;

    public string NormalizedEmail { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string NormalizedName { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = UserRoles.Fan;

    public bool EmailVerified { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

public static class UserRoles
{
    public const string Fan = "fan";
    public const string Admin = "admin";
}

using System.ComponentModel.DataAnnotations;

namespace Krikbuzz.Api.Contracts;

public sealed record SignupRequest(
    [property: Required, EmailAddress, MaxLength(320)] string Email,
    [property: Required, MinLength(8), MaxLength(128)] string Password,
    [property: Required, MinLength(1), MaxLength(100)] string Name);

public sealed record LoginRequest(
    [property: Required, EmailAddress, MaxLength(320)] string Email,
    [property: Required, MinLength(1), MaxLength(128)] string Password);

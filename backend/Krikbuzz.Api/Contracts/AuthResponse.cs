namespace Krikbuzz.Api.Contracts;

public sealed record UserResponse(Guid Id, string Email, string Name, string Role, bool EmailVerified);

public sealed record AuthResponse(string Token, UserResponse User);

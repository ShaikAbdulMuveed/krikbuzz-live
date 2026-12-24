namespace Krikbuzz.Api.Contracts;

public sealed record SignupPendingResponse(
    string Token,
    UserResponse User,
    bool VerificationRequired,
    string Message);

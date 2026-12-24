using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    MatchDbContext db,
    IPasswordHasher<AppUser> passwordHasher,
    JwtTokenService tokenService,
    EmailOtpService emailOtpService) : ControllerBase
{
    [HttpPost("signup")]
    public async Task<ActionResult<AuthResponse>> Signup(
        SignupRequest request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return Conflict(new ProblemDetails { Title = "An account with this email already exists." });
        }

        var user = new AppUser
        {
            Email = email,
            NormalizedEmail = normalizedEmail,
            Name = request.Name.Trim(),
            Role = UserRoles.Fan,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_Users_NormalizedEmail"
            })
        {
            return Conflict(new ProblemDetails { Title = "An account with this email already exists." });
        }

        return Ok(tokenService.CreateToken(user));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(
            account => account.NormalizedEmail == normalizedEmail,
            cancellationToken);

        if (user is null)
        {
            return Unauthorized(new ProblemDetails { Title = "Email or password is incorrect." });
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new ProblemDetails { Title = "Email or password is incorrect." });
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(tokenService.CreateToken(user));
    }

    [HttpPost("password/forgot")]
    public async Task<IActionResult> RequestPasswordReset(
        PasswordResetRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(
            account => account.NormalizedEmail == normalizedEmail,
            cancellationToken);
        if (user is not null)
        {
            try
            {
                await emailOtpService.RequestAsync(
                    user,
                    EmailOtpPurposes.ResetPassword,
                    user.Email,
                    cancellationToken);
            }
            catch (EmailOtpException)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests);
            }
            catch (EmailSenderException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
                {
                    Title = "Email delivery is unavailable."
                });
            }
        }

        return NoContent();
    }

    [HttpPost("password/reset")]
    public async Task<IActionResult> ResetPassword(
        CompletePasswordResetRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(
            account => account.NormalizedEmail == normalizedEmail,
            cancellationToken);
        if (user is null)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The reset code is invalid or has expired."
            });
        }

        try
        {
            await emailOtpService.ConfirmAsync(
                user,
                EmailOtpPurposes.ResetPassword,
                request.Code,
                cancellationToken);
        }
        catch (EmailOtpException exception)
        {
            return BadRequest(new ProblemDetails { Title = exception.Message });
        }

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}

using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<SignupPendingResponse>> Signup(
        SignupRequest request,
        CancellationToken cancellationToken)
    {
        if (!EmailValidator.TryNormalize(request.Email, out var email, out var normalizedEmail))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Enter a valid email address.",
                Detail = "Use a complete address such as name@example.com."
            });
        }
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "Display name cannot be blank." });
        }
        var normalizedName = NormalizeDisplayName(name);
        var nameTaken = await db.Users.AnyAsync(
            user => user.NormalizedName == normalizedName && user.NormalizedEmail != normalizedEmail,
            cancellationToken);
        if (nameTaken)
        {
            return Conflict(new ProblemDetails
            {
                Title = "That display name is already taken.",
                Detail = "Choose another display name."
            });
        }
        var existingUser = await db.Users.SingleOrDefaultAsync(
            user => user.NormalizedEmail == normalizedEmail,
            cancellationToken);
        if (existingUser is not null && existingUser.EmailVerified)
        {
            return Conflict(new ProblemDetails { Title = "An account with this email already exists." });
        }
        if (existingUser is not null)
        {
            if (passwordHasher.VerifyHashedPassword(
                existingUser,
                existingUser.PasswordHash,
                request.Password) == PasswordVerificationResult.Failed)
            {
                return Conflict(new ProblemDetails
                {
                    Title = "An unverified account already exists with this email.",
                    Detail = "Sign in with the original password or reset the password."
                });
            }

            existingUser.Name = name;
            existingUser.NormalizedName = normalizedName;
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (
                exception.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: "IX_Users_NormalizedName"
                })
            {
                return Conflict(new ProblemDetails
                {
                    Title = "That display name is already taken.",
                    Detail = "Choose another display name."
                });
            }

            try
            {
                await emailOtpService.RequestAsync(
                    existingUser,
                    EmailOtpPurposes.VerifyEmail,
                    existingUser.Email,
                    cancellationToken);
            }
            catch (EmailOtpException exception)
            {
                return StatusCode(StatusCodes.Status429TooManyRequests, new ProblemDetails
                {
                    Title = exception.Message
                });
            }
            catch (EmailSenderException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
                {
                    Title = "Verification email could not be sent."
                });
            }

            var existingAuth = tokenService.CreateToken(existingUser);
            return Ok(new SignupPendingResponse(
                existingAuth.Token,
                existingAuth.User,
                true,
                "A fresh verification code was sent. Complete activation below."));
        }

        var user = new AppUser
        {
            Email = email,
            NormalizedEmail = normalizedEmail,
            Name = name,
            NormalizedName = normalizedName,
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
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_Users_NormalizedName"
            })
        {
            return Conflict(new ProblemDetails
            {
                Title = "That display name is already taken.",
                Detail = "Choose another display name."
            });
        }

        try
        {
            await emailOtpService.RequestAsync(
                user,
                EmailOtpPurposes.VerifyEmail,
                user.Email,
                cancellationToken);
        }
        catch (EmailOtpException exception)
        {
            db.Users.Remove(user);
            await db.SaveChangesAsync(CancellationToken.None);
            return StatusCode(StatusCodes.Status429TooManyRequests, new ProblemDetails
            {
                Title = exception.Message
            });
        }
        catch (EmailSenderException)
        {
            db.Users.Remove(user);
            await db.SaveChangesAsync(CancellationToken.None);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Verification email could not be sent.",
                Detail = "Please try again shortly."
            });
        }

        var pendingAuth = tokenService.CreateToken(user);
        return Ok(new SignupPendingResponse(
            pendingAuth.Token,
            pendingAuth.User,
            true,
            "Enter the six-digit code sent to your email."));
    }

    [HttpPost("signup/confirm")]
    public async Task<ActionResult<AuthResponse>> ConfirmSignup(
        CompleteSignupRequest request,
        CancellationToken cancellationToken)
    {
        if (!EmailValidator.TryNormalize(request.Email, out _, out var normalizedEmail))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The verification code is invalid or has expired."
            });
        }

        var user = await db.Users.SingleOrDefaultAsync(
            account => account.NormalizedEmail == normalizedEmail,
            cancellationToken);
        if (user is null
            || passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                request.Password) == PasswordVerificationResult.Failed)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The verification code is invalid or has expired."
            });
        }

        if (!user.EmailVerified)
        {
            try
            {
                await emailOtpService.ConfirmAsync(
                    user,
                    EmailOtpPurposes.VerifyEmail,
                    request.Code,
                    cancellationToken);
            }
            catch (EmailOtpException exception)
            {
                return BadRequest(new ProblemDetails { Title = exception.Message });
            }

            user.EmailVerified = true;
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(tokenService.CreateToken(user));
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var identifier = request.Email.Trim();
        if (identifier.Length == 0)
        {
            return Unauthorized(new ProblemDetails { Title = "Login details or password are incorrect." });
        }

        AppUser? user;
        if (EmailValidator.TryNormalize(identifier, out _, out var normalizedEmail))
        {
            user = await db.Users.SingleOrDefaultAsync(
                account => account.NormalizedEmail == normalizedEmail,
                cancellationToken);
        }
        else
        {
            var normalizedName = NormalizeDisplayName(identifier);
            user = await db.Users.SingleOrDefaultAsync(
                account => account.NormalizedName == normalizedName,
                cancellationToken);
        }

        if (user is null)
        {
            return Unauthorized(new ProblemDetails { Title = "Login details or password are incorrect." });
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new ProblemDetails { Title = "Login details or password are incorrect." });
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!user.EmailVerified)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Title = "Verify your email before signing in.",
                Detail = "Use the verification code sent to this address."
            });
        }

        return Ok(tokenService.CreateToken(user));
    }

    [HttpGet("display-name-availability")]
    public async Task<ActionResult<DisplayNameAvailabilityResponse>> DisplayNameAvailability(
        [FromQuery, Required, MaxLength(100)] string name,
        CancellationToken cancellationToken)
    {
        var trimmedName = name.Trim();
        if (trimmedName.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "Enter a display name." });
        }

        var available = !await db.Users.AnyAsync(
            user => user.NormalizedName == NormalizeDisplayName(trimmedName),
            cancellationToken);
        return Ok(new DisplayNameAvailabilityResponse(available));
    }

    private static string NormalizeDisplayName(string name) =>
        name.Trim().ToUpperInvariant();

    [HttpPost("password/forgot")]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> RequestPasswordReset(
        PasswordResetRequest request,
        CancellationToken cancellationToken)
    {
        if (!EmailValidator.TryNormalize(request.Email, out _, out var normalizedEmail))
        {
            return NoContent();
        }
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
        if (!EmailValidator.TryNormalize(request.Email, out _, out var normalizedEmail))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "The reset code is invalid or has expired."
            });
        }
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

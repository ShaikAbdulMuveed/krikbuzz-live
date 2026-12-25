using System.Security.Claims;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/account")]
public sealed class AccountController(
    MatchDbContext db,
    IPasswordHasher<AppUser> passwordHasher,
    JwtTokenService tokenService,
    EmailOtpService emailOtpService) : ControllerBase
{
    [HttpPatch("profile")]
    public async Task<ActionResult<AuthResponse>> UpdateProfile(
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }
        if (!user.EmailVerified)
        {
            return Forbid();
        }

        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "Display name cannot be blank." });
        }

        var normalizedName = name.ToUpperInvariant();
        var nameTaken = await db.Users.AnyAsync(
            candidate => candidate.Id != user.Id && candidate.NormalizedName == normalizedName,
            cancellationToken);
        if (nameTaken)
        {
            return Conflict(new ProblemDetails
            {
                Title = "That display name is already taken.",
                Detail = "Choose another display name."
            });
        }

        user.Name = name;
        user.NormalizedName = normalizedName;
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
        return Ok(tokenService.CreateToken(user));
    }

    [HttpPost("password")]
    public async Task<ActionResult<AuthResponse>> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }
        if (!user.EmailVerified)
        {
            return Forbid();
        }

        var verification = passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            request.CurrentPassword);
        if (verification == PasswordVerificationResult.Failed)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Current password is incorrect."
            });
        }

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        await db.SaveChangesAsync(cancellationToken);
        return Ok(tokenService.CreateToken(user));
    }

    [HttpPost("email/verification")]
    public async Task<IActionResult> RequestEmailVerification(
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }

        if (user.EmailVerified)
        {
            return Conflict(new ProblemDetails { Title = "This email is already verified." });
        }

        return await RequestOtpAsync(
            user,
            EmailOtpPurposes.VerifyEmail,
            user.Email,
            "Email verification code sent.",
            cancellationToken);
    }

    [HttpPost("email/verification/confirm")]
    public async Task<ActionResult<AuthResponse>> ConfirmEmailVerification(
        EmailOtpConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }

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
        return Ok(tokenService.CreateToken(user));
    }

    [HttpPost("email/change")]
    public async Task<IActionResult> RequestEmailChange(
        EmailChangeRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }
        if (!user.EmailVerified)
        {
            return Forbid();
        }

        var email = request.NewEmail.Trim();
        if (!EmailValidator.TryNormalize(request.NewEmail, out email, out var normalizedEmail))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Enter a valid email address.",
                Detail = "Use a complete address such as name@example.com."
            });
        }
        if (await db.Users.AnyAsync(
            candidate => candidate.NormalizedEmail == normalizedEmail && candidate.Id != user.Id,
            cancellationToken))
        {
            return Conflict(new ProblemDetails { Title = "That email is already in use." });
        }

        return await RequestOtpAsync(
            user,
            EmailOtpPurposes.ChangeEmail,
            email,
            "Email change code sent.",
            cancellationToken);
    }

    [HttpPost("email/change/confirm")]
    public async Task<ActionResult<AuthResponse>> ConfirmEmailChange(
        EmailOtpConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        var user = await GetCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }
        if (!user.EmailVerified)
        {
            return Forbid();
        }

        string email;
        try
        {
            email = await emailOtpService.ConfirmAsync(
                user,
                EmailOtpPurposes.ChangeEmail,
                request.Code,
                cancellationToken);
        }
        catch (EmailOtpException exception)
        {
            return BadRequest(new ProblemDetails { Title = exception.Message });
        }

        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(
            candidate => candidate.NormalizedEmail == normalizedEmail && candidate.Id != user.Id,
            cancellationToken))
        {
            return Conflict(new ProblemDetails { Title = "That email is already in use." });
        }

        user.Email = email;
        user.NormalizedEmail = normalizedEmail;
        user.EmailVerified = true;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(tokenService.CreateToken(user));
    }

    private async Task<IActionResult> RequestOtpAsync(
        AppUser user,
        string purpose,
        string destinationEmail,
        string purposeLabel,
        CancellationToken cancellationToken)
    {
        try
        {
            await emailOtpService.RequestAsync(
                user,
                purpose,
                destinationEmail,
                cancellationToken);
            return Ok(new { message = purposeLabel });
        }
        catch (EmailOtpException exception)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new ProblemDetails
            {
                Title = exception.Message
            });
        }
        catch (EmailSenderException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Email delivery is unavailable.",
                Detail = exception.Message
            });
        }
    }

    private async Task<AppUser?> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return null;
        }

        return await db.Users.SingleOrDefaultAsync(
            candidate => candidate.Id == userId,
            cancellationToken);
    }
}

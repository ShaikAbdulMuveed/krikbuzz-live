using System.Security.Cryptography;
using System.Text;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public sealed class EmailOtpService(
    MatchDbContext db,
    IEmailSender emailSender,
    IConfiguration configuration)
{
    public async Task RequestAsync(
        AppUser user,
        string purpose,
        string destinationEmail,
        CancellationToken cancellationToken)
    {
        var latest = await db.EmailOtps
            .Where(otp => otp.UserId == user.Id && otp.Purpose == purpose)
            .OrderByDescending(otp => otp.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (latest is not null && latest.CreatedAtUtc > now.AddSeconds(-60))
        {
            throw new EmailOtpException("Please wait a minute before requesting another code.");
        }

        var previous = db.EmailOtps.Where(
            otp => otp.UserId == user.Id && otp.Purpose == purpose);
        db.EmailOtps.RemoveRange(previous);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var otp = new EmailOtp
        {
            UserId = user.Id,
            Purpose = purpose,
            DestinationEmail = destinationEmail,
            CodeHash = HashCode(code),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(10)
        };
        db.EmailOtps.Add(otp);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await emailSender.SendOtpAsync(destinationEmail, code, purpose, cancellationToken);
        }
        catch (EmailSenderException)
        {
            db.EmailOtps.Remove(otp);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<string> ConfirmAsync(
        AppUser user,
        string purpose,
        string code,
        CancellationToken cancellationToken)
    {
        var otp = await db.EmailOtps.SingleOrDefaultAsync(
            candidate => candidate.UserId == user.Id && candidate.Purpose == purpose,
            cancellationToken);
        if (otp is null || otp.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw new EmailOtpException("The code is invalid or has expired.");
        }

        if (otp.Attempts >= 5 || !FixedTimeEquals(otp.CodeHash, HashCode(code)))
        {
            otp.Attempts++;
            await db.SaveChangesAsync(cancellationToken);
            throw new EmailOtpException("The code is invalid or has expired.");
        }

        db.EmailOtps.Remove(otp);
        await db.SaveChangesAsync(cancellationToken);
        return otp.DestinationEmail;
    }

    private string HashCode(string code)
    {
        var secret = configuration["Email:OtpSecret"]
            ?? configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException("Email OTP signing secret is not configured.");
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(code))).ToLowerInvariant();
    }

    private static bool FixedTimeEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(left),
            Encoding.UTF8.GetBytes(right));
}

public sealed class EmailOtpException(string message) : Exception(message);

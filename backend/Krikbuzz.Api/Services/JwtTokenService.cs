using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace Krikbuzz.Api.Services;

public sealed class JwtTokenService(IConfiguration configuration)
{
    public AuthResponse CreateToken(AppUser user)
    {
        var secret = configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException("Jwt:Secret is not configured.");
        var issuer = configuration["Jwt:Issuer"] ?? "KrikbuzzLive";
        var audience = configuration["Jwt:Audience"] ?? "KrikbuzzLiveFans";
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("email_verified", user.EmailVerified ? "true" : "false"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            expires: DateTime.UtcNow.AddHours(24),
            signingCredentials: credentials);
        var tokenValue = new JwtSecurityTokenHandler().WriteToken(token);

        return new AuthResponse(
            tokenValue,
            new UserResponse(
                user.Id,
                user.Email,
                user.Name,
                user.Role,
                user.EmailVerified));
    }
}

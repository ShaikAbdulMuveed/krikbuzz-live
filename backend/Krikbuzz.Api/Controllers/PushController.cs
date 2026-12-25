using System.Security.Claims;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/push")]
public sealed class PushController(
    MatchDbContext db,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("public-key")]
    [AllowAnonymous]
    public ActionResult<WebPushPublicKeyResponse> PublicKey()
    {
        var key = configuration["Push:VapidPublicKey"];
        return string.IsNullOrWhiteSpace(key)
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Wicket push notifications are not configured."
            })
            : Ok(new WebPushPublicKeyResponse(key));
    }

    [HttpPost("subscriptions/{matchId}")]
    [Authorize(Roles = UserRoles.Fan)]
    public async Task<IActionResult> Subscribe(
        string matchId,
        WebPushSubscribeRequest request,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out var endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Push endpoint must use HTTPS."
            });
        }
        if (!await db.Matches.AnyAsync(match => match.Id == matchId, cancellationToken))
        {
            return NotFound();
        }
        var userId = await GetVerifiedUserIdAsync(cancellationToken);
        if (userId is null)
        {
            return Forbid();
        }
        var existing = await db.WebPushSubscriptions.SingleOrDefaultAsync(
            subscription =>
                subscription.UserId == userId
                && subscription.MatchId == matchId
                && subscription.Endpoint == request.Endpoint,
            cancellationToken);
        if (existing is null)
        {
            db.WebPushSubscriptions.Add(new WebPushSubscription
            {
                UserId = userId.Value,
                MatchId = matchId,
                Endpoint = request.Endpoint,
                P256dh = request.P256dh,
                Auth = request.Auth,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
        }
        else
        {
            existing.P256dh = request.P256dh;
            existing.Auth = request.Auth;
        }
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("subscriptions/{matchId}")]
    [Authorize(Roles = UserRoles.Fan)]
    public async Task<IActionResult> Unsubscribe(
        string matchId,
        WebPushUnsubscribeRequest request,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out var endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Push endpoint must use HTTPS."
            });
        }
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized();
        }
        var subscription = await db.WebPushSubscriptions.SingleOrDefaultAsync(
            item =>
                item.UserId == userId
                && item.MatchId == matchId
                && item.Endpoint == request.Endpoint,
            cancellationToken);
        if (subscription is not null)
        {
            db.WebPushSubscriptions.Remove(subscription);
            await db.SaveChangesAsync(cancellationToken);
        }
        return NoContent();
    }

    private async Task<Guid?> GetVerifiedUserIdAsync(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return null;
        }
        return await db.Users.AsNoTracking()
            .AnyAsync(user => user.Id == userId && user.EmailVerified, cancellationToken)
            ? userId
            : null;
    }
}

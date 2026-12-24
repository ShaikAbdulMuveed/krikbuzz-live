using System.Security.Claims;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Fan)]
[Route("api/matches/{matchId}/chat")]
public sealed class ChatController(
    MatchDbContext db,
    ChatModerator moderator,
    BallFanout fanout,
    ILogger<ChatController> logger) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<ChatResponse>>> Get(
        string matchId,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid chat history limit.",
                Detail = "Limit must be between 1 and 100."
            });
        }

        var matchExists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == matchId, cancellationToken);
        if (!matchExists)
        {
            return NotFound();
        }

        var messages = await db.ChatMessages.AsNoTracking()
            .Where(message => message.MatchId == matchId)
            .OrderByDescending(message => message.CreatedAtUtc)
            .Take(limit)
            .Join(
                db.Users.AsNoTracking(),
                message => message.UserId,
                user => user.Id,
                (message, user) => new ChatResponse(
                    message.Id,
                    message.UserId,
                    user.Name,
                    message.Text,
                    message.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(messages
            .OrderBy(message => message.CreatedAtUtc)
            .ToList());
    }

    [HttpPost]
    [EnableRateLimiting("chat")]
    public async Task<ActionResult<ChatResponse>> Post(
        string matchId,
        ChatRequest request,
        CancellationToken cancellationToken)
    {
        var text = request.Text.Trim();
        if (text.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "Chat text cannot be empty." });
        }

        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized();
        }

        var matchExists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == matchId, cancellationToken);
        if (!matchExists)
        {
            return NotFound();
        }

        bool isAllowed;
        try
        {
            isAllowed = await moderator.IsAllowedAsync(text, cancellationToken);
        }
        catch (ChatModerationUnavailableException exception)
        {
            logger.LogError(exception, "Chat moderation is unavailable for match {MatchId}.", matchId);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Chat moderation is temporarily unavailable.",
                Detail = "Please retry your message shortly."
            });
        }

        if (!isAllowed)
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Title = "Message blocked by chat moderation."
            });
        }

        var userName = User.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Unauthorized();
        }

        var message = new ChatMessage
        {
            MatchId = matchId,
            UserId = userId,
            Text = text,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.ChatMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var response = new ChatResponse(message.Id, userId, userName, text, message.CreatedAtUtc);
        fanout.PublishChat(matchId, ChatSocketMessage.From(response));
        return Ok(response);
    }
}

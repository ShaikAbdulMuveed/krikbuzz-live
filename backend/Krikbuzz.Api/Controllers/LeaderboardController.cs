using System.Security.Claims;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId}/leaderboard")]
public sealed class LeaderboardController(MatchDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaderboardEntry>>> Get(
        string matchId,
        CancellationToken cancellationToken)
    {
        var exists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == matchId, cancellationToken);
        if (!exists)
        {
            return NotFound();
        }

        Guid? viewerUserId = Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var parsed)
            ? parsed
            : null;
        return Ok(await LeaderboardQuery.LoadAsync(
            db,
            matchId,
            cancellationToken,
            viewerUserId));
    }
}

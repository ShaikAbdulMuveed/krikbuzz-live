using System.Security.Claims;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Fan)]
[Route("api/matches/{matchId}/fan")]
public sealed class FanEngagementController(
    MatchDbContext db,
    FanEngagementService engagement,
    InningsSummaryService summaries) : ControllerBase
{
    [HttpGet("stats")]
    public async Task<ActionResult<FanStatsResponse>> Stats(
        string matchId,
        CancellationToken cancellationToken)
    {
        if (!await db.Matches.AsNoTracking().AnyAsync(match => match.Id == matchId, cancellationToken))
        {
            return NotFound();
        }
        var userId = await GetVerifiedUserIdAsync(cancellationToken);
        if (userId is null)
        {
            return Forbid();
        }
        return Ok(await engagement.GetFanStatsAsync(matchId, userId.Value, cancellationToken));
    }

    [HttpGet("pulse-history")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<FanPulseHistoryResponse>>> PulseHistory(
        string matchId,
        CancellationToken cancellationToken)
    {
        if (!await db.Matches.AsNoTracking().AnyAsync(match => match.Id == matchId, cancellationToken))
        {
            return NotFound();
        }
        return Ok(await engagement.GetPulseHistoryAsync(matchId, cancellationToken));
    }

    [HttpGet("innings-summaries")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<InningsSummaryResponse>>> InningsSummaries(
        string matchId,
        CancellationToken cancellationToken)
    {
        if (!await db.Matches.AsNoTracking().AnyAsync(match => match.Id == matchId, cancellationToken))
        {
            return NotFound();
        }
        return Ok(await summaries.GetCompletedAsync(matchId, cancellationToken));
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

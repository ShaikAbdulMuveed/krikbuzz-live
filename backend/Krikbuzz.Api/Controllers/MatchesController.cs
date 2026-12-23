using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/matches")]
public sealed class MatchesController(MatchDbContext db, DemoMatchSimulator simulator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MatchResponse>>> GetMatches(
        CancellationToken cancellationToken)
    {
        var matches = await db.Matches.AsNoTracking().OrderBy(match => match.Id).ToListAsync(cancellationToken);
        var responses = new List<MatchResponse>(matches.Count);

        foreach (var match in matches)
        {
            var currentInnings = await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == match.Id)
                .OrderByDescending(ball => ball.Seq)
                .Select(ball => (int?)ball.Innings)
                .FirstOrDefaultAsync(cancellationToken) ?? 1;
            var balls = await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == match.Id && ball.Innings == currentInnings)
                .ToListAsync(cancellationToken);

            responses.Add(new MatchResponse(
                match.Id,
                match.HomeTeam,
                match.AwayTeam,
                match.Status,
                ScorecardResponse.From(balls)));
        }

        return Ok(responses);
    }

    [HttpGet("{id}/balls")]
    public async Task<ActionResult<BallHistoryResponse>> GetBalls(
        string id,
        [FromQuery] int since = 0,
        CancellationToken cancellationToken = default)
    {
        if (since < 0)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid sequence number",
                Detail = "The since value must be zero or greater."
            });
        }

        var exists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == id, cancellationToken);
        if (!exists)
        {
            return NotFound();
        }

        var balls = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == id && ball.Seq > since)
            .OrderBy(ball => ball.Seq)
            .Select(ball => BallResponse.From(ball))
            .ToListAsync(cancellationToken);

        return Ok(new BallHistoryResponse(balls));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("{id}/simulate")]
    public async Task<ActionResult<BallResponse>> SimulateBall(
        string id,
        CancellationToken cancellationToken)
    {
        if (id != DemoMatchSimulator.MatchId)
        {
            return NotFound();
        }

        var ball = await simulator.SimulateNextBallAsync(cancellationToken);
        return Ok(ball);
    }
}

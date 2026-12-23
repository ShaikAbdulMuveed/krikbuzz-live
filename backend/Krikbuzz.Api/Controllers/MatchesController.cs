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
            var latestBall = await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == match.Id)
                .OrderByDescending(ball => ball.Seq)
                .FirstOrDefaultAsync(cancellationToken);
            var currentInnings = latestBall?.Innings ?? 1;
            var balls = await db.Balls.AsNoTracking()
                .Where(ball =>
                    ball.MatchId == match.Id
                    && (ball.Innings == currentInnings
                        || currentInnings % 2 == 0 && ball.Innings == currentInnings - 1))
                .ToListAsync(cancellationToken);
            var currentInningsBalls = balls.Where(ball => ball.Innings == currentInnings).ToArray();
            var scorecard = ScorecardResponse.From(currentInningsBalls);
            var situation = MatchSituationResponse.From(
                match.HomeTeam,
                match.AwayTeam,
                balls);
            var wicketsFallen = currentInningsBalls.Count(ball => ball.Wicket);
            var nextBatters = DemoMatchSimulator.GetNextBatters(
                latestBall,
                currentInnings,
                wicketsFallen);
            var inningsComplete = CricketInningsRules.IsComplete(
                scorecard.LegalBalls,
                scorecard.Wickets,
                scorecard.Runs,
                situation.Target);
            var liveDetails = LiveScorecardDetailsResponse.From(
                currentInningsBalls,
                nextBatters.Striker,
                nextBatters.NonStriker,
                inningsComplete);
            var bowlingFigures = currentInningsBalls
                .Where(ball => ball.BowlerName != "Unrecorded bowler")
                .GroupBy(ball => ball.BowlerName)
                .OrderBy(group => group.Key)
                .Select(group => BowlerFiguresResponse.From(group.Key, group))
                .ToList();
            var currentBowler = latestBall is null
                ? null
                : bowlingFigures.FirstOrDefault(bowler => bowler.Name == latestBall.BowlerName);

            responses.Add(new MatchResponse(
                match.Id,
                match.HomeTeam,
                match.AwayTeam,
                match.Status,
                latestBall?.Seq ?? 0,
                scorecard,
                situation,
                currentBowler,
                bowlingFigures,
                OverSummaryResponse.From(currentInningsBalls),
                liveDetails));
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

    [HttpGet("{id}/balls/recent")]
    public async Task<ActionResult<BallHistoryResponse>> GetRecentBalls(
        string id,
        [FromQuery] int limit = 24,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid ball limit",
                Detail = "The limit must be between 1 and 100."
            });
        }

        var exists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == id, cancellationToken);
        if (!exists)
        {
            return NotFound();
        }

        var balls = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == id)
            .OrderByDescending(ball => ball.Seq)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return Ok(new BallHistoryResponse(
            balls.OrderBy(ball => ball.Seq)
                .Select(BallResponse.From)
                .ToList()));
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

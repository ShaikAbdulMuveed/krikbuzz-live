using System.Security.Claims;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId}/pulse")]
public sealed class FanPulseController(MatchDbContext db, BallFanout fanout) : ControllerBase
{
    private static readonly string[] OptionIds = ["batting", "bowling", "balanced"];

    [HttpGet]
    public async Task<ActionResult<FanPulseResponse>> Get(
        string matchId,
        CancellationToken cancellationToken)
    {
        var viewerId = TryGetViewerId();
        var pulse = await BuildAsync(matchId, viewerId, cancellationToken);
        return pulse is null ? NotFound() : Ok(pulse);
    }

    [Authorize(Roles = UserRoles.Fan)]
    [HttpPost]
    public async Task<ActionResult<FanPulseResponse>> Vote(
        string matchId,
        FanPulseVoteRequest request,
        CancellationToken cancellationToken)
    {
        if (!OptionIds.Contains(request.Option, StringComparer.Ordinal))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid fan pulse option."
            });
        }
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized();
        }
        var verified = await db.Users.AsNoTracking()
            .AnyAsync(user => user.Id == userId && user.EmailVerified, cancellationToken);
        if (!verified)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Title = "Verify your email before voting.",
                Detail = "Email verification keeps crowd results fair."
            });
        }

        var current = await BuildAsync(matchId, userId, cancellationToken);
        if (current is null)
        {
            return NotFound();
        }
        var existing = await db.FanPulseVotes.SingleOrDefaultAsync(
            vote => vote.PollId == current.PollId && vote.UserId == userId,
            cancellationToken);
        if (existing is not null)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Your pulse vote is already locked for this over.",
                Detail = "A new crowd question opens when the next over starts."
            });
        }

        db.FanPulseVotes.Add(new FanPulseVote
        {
            MatchId = matchId,
            PollId = current.PollId,
            UserId = userId,
            Option = request.Option,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return Conflict(new ProblemDetails
            {
                Title = "Your pulse vote is already locked for this over."
            });
        }

        var response = await BuildAsync(matchId, userId, cancellationToken);
        fanout.PublishPulse(matchId, new FanPulseResponse(
            "fan_pulse",
            response!.PollId,
            response.Question,
            response.Innings,
            response.Over,
            response.TotalVotes,
            response.Options));
        return Ok(response);
    }

    private async Task<FanPulseResponse?> BuildAsync(
        string matchId,
        Guid? viewerId,
        CancellationToken cancellationToken)
    {
        var match = await db.Matches.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == matchId, cancellationToken);
        if (match is null)
        {
            return null;
        }
        var latest = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderByDescending(ball => ball.Seq)
            .FirstOrDefaultAsync(cancellationToken);
        var innings = latest?.Innings ?? 1;
        var over = latest?.Over ?? 1;
        var home = latest?.HomeTeam ?? match.HomeTeam;
        var away = latest?.AwayTeam ?? match.AwayTeam;
        var battingTeam = innings % 2 == 1 ? home : away;
        var bowlingTeam = innings % 2 == 1 ? away : home;
        var pollId = $"{matchId}:momentum:{innings}:{over}";
        var votes = await db.FanPulseVotes.AsNoTracking()
            .Where(vote => vote.PollId == pollId)
            .ToListAsync(cancellationToken);
        var total = votes.Count;
        var options = new[]
        {
            ("batting", battingTeam),
            ("bowling", bowlingTeam),
            ("balanced", "Too close to call")
        }.Select(item =>
        {
            var count = votes.Count(vote => vote.Option == item.Item1);
            return new FanPulseOption(
                item.Item1,
                item.Item2,
                count,
                total == 0 ? 0 : (int)Math.Round(count * 100d / total));
        }).ToList();

        return new FanPulseResponse(
            "fan_pulse",
            pollId,
            $"Who has the momentum in over {over}?",
            innings,
            over,
            total,
            options,
            viewerId is null
                ? null
                : votes.FirstOrDefault(vote => vote.UserId == viewerId)?.Option);
    }

    private Guid? TryGetViewerId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId
            : null;
}

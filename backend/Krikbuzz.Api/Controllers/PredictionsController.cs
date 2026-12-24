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
[Authorize(Roles = UserRoles.Fan)]
[Route("api/matches/{matchId}/predictions")]
public sealed class PredictionsController(MatchDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PredictionResponse>>> GetMine(
        string matchId,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Unauthorized();
        }

        var verified = await db.Users.AsNoTracking()
            .AnyAsync(user => user.Id == userId && user.EmailVerified, cancellationToken);
        if (!verified)
        {
            return Forbid();
        }

        var matchExists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == matchId, cancellationToken);
        if (!matchExists)
        {
            return NotFound();
        }

        var predictions = await db.Predictions.AsNoTracking()
            .Where(prediction => prediction.MatchId == matchId && prediction.UserId == userId)
            .OrderByDescending(prediction => prediction.CreatedAtUtc)
            .Take(100)
            .Select(prediction => new PredictionResponse(
                prediction.Id,
                prediction.Innings,
                prediction.Over,
                prediction.Bucket,
                prediction.ActualRuns,
                prediction.PointsScored,
                prediction.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(predictions);
    }

    [HttpPost]
    public async Task<ActionResult<PredictionResponse>> Predict(
        string matchId,
        PredictionRequest request,
        CancellationToken cancellationToken)
    {
        if (!PredictionScorer.IsValidBucket(request.Bucket))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid prediction bucket",
                Detail = "Bucket must be 0-5, 6-10, or 11+."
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
                Title = "Verify your email before predicting.",
                Detail = "Email verification protects leaderboard fairness."
            });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var match = await db.LockMatchAsync(matchId, cancellationToken);
        if (match is null)
        {
            return NotFound();
        }

        var nextOver = await GetNextPredictionOverAsync(matchId, cancellationToken);
        if (nextOver is null)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Predictions are paused for the final over.",
                Detail = "The next prediction opens when the next innings begins."
            });
        }

        if (request.Innings != nextOver.Value.Innings || request.Over != nextOver.Value.Over)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Predictions are locked for that over.",
                Detail = $"The next available prediction is for innings {nextOver.Value.Innings}, over {nextOver.Value.Over}."
            });
        }

        var alreadyPredicted = await db.Predictions.AnyAsync(prediction =>
            prediction.MatchId == matchId
            && prediction.UserId == userId
            && prediction.Innings == request.Innings
            && prediction.Over == request.Over, cancellationToken);
        if (alreadyPredicted)
        {
            return Conflict(new ProblemDetails { Title = "You have already predicted for this over." });
        }

        var prediction = new Prediction
        {
            MatchId = matchId,
            UserId = userId,
            Innings = request.Innings,
            Over = request.Over,
            Bucket = request.Bucket,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Predictions.Add(prediction);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_Predictions_MatchId_UserId_Innings_Over"
            })
        {
            return Conflict(new ProblemDetails { Title = "You have already predicted for this over." });
        }

        return Ok(new PredictionResponse(
            prediction.Id,
            prediction.Innings,
            prediction.Over,
            prediction.Bucket,
            prediction.ActualRuns,
            prediction.PointsScored,
            prediction.CreatedAtUtc));
    }

    private async Task<(int Innings, int Over)?> GetNextPredictionOverAsync(
        string matchId,
        CancellationToken cancellationToken)
    {
        var lastDelivery = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderByDescending(ball => ball.Seq)
            .Select(ball => new { ball.Innings, ball.Over, ball.BallInOver, ball.LegalDelivery })
            .FirstOrDefaultAsync(cancellationToken);

        if (lastDelivery is null)
        {
            return (1, 1);
        }

        var wicketsFallen = await db.Balls.AsNoTracking()
            .CountAsync(ball =>
                ball.MatchId == matchId
                && ball.Innings == lastDelivery.Innings
                && ball.Wicket, cancellationToken);
        var inningsRuns = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId && ball.Innings == lastDelivery.Innings)
            .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken);
        int? target = lastDelivery.Innings % 2 == 0
            ? await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == matchId && ball.Innings == lastDelivery.Innings - 1)
                .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken) + 1
            : null;
        var legalBallsCompletedInOver = lastDelivery.LegalDelivery
            ? lastDelivery.BallInOver
            : lastDelivery.BallInOver - 1;
        var legalBallsCompletedInInnings =
            (lastDelivery.Over - 1) * 6 + legalBallsCompletedInOver;
        if (CricketInningsRules.IsComplete(
            legalBallsCompletedInInnings,
            wicketsFallen,
            inningsRuns,
            target))
        {
            return (lastDelivery.Innings + 1, 1);
        }

        if (lastDelivery.Over >= CricketInningsRules.OversPerInnings)
        {
            return null;
        }

        return (lastDelivery.Innings, lastDelivery.Over + 1);
    }
}

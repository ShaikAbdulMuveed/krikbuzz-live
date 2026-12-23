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

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var match = await db.LockMatchAsync(matchId, cancellationToken);
        if (match is null)
        {
            return NotFound();
        }

        var nextOver = await GetNextPredictionOverAsync(matchId, cancellationToken);
        if (request.Innings != nextOver.Innings || request.Over != nextOver.Over)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Predictions are locked for that over.",
                Detail = $"The next available prediction is for innings {nextOver.Innings}, over {nextOver.Over}."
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

    private async Task<(int Innings, int Over)> GetNextPredictionOverAsync(
        string matchId,
        CancellationToken cancellationToken)
    {
        var lastDelivery = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderByDescending(ball => ball.Seq)
            .Select(ball => new { ball.Innings, ball.Over })
            .FirstOrDefaultAsync(cancellationToken);

        if (lastDelivery is null)
        {
            return (1, 1);
        }

        return lastDelivery.Over >= 20
            ? (lastDelivery.Innings + 1, 1)
            : (lastDelivery.Innings, lastDelivery.Over + 1);
    }
}

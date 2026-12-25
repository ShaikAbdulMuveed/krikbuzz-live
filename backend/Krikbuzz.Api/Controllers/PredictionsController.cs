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
    [HttpGet("markets")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<PredictionMarketDefinition>>> GetMarkets(
        string matchId,
        CancellationToken cancellationToken)
    {
        if (!await db.Matches.AsNoTracking().AnyAsync(
            match => match.Id == matchId,
            cancellationToken))
        {
            return NotFound();
        }

        return Ok(await PredictionMarketService.GetMarketsAsync(db, matchId, cancellationToken));
    }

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
                prediction.Market == PredictionMarkets.NextOver ? prediction.Bucket : prediction.Selection,
                prediction.ActualRuns,
                prediction.PointsScored,
                prediction.CreatedAtUtc,
                prediction.Market,
                prediction.Selection,
                prediction.Result,
                prediction.ScoredAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(predictions.Select(prediction => prediction with
        {
            TeamName = TeamNameFor(prediction.Market, prediction.Innings)
        }));
    }

    [HttpPost]
    public async Task<ActionResult<PredictionResponse>> Predict(
        string matchId,
        PredictionRequest request,
        CancellationToken cancellationToken)
    {
        var marketId = string.IsNullOrWhiteSpace(request.Market)
            ? PredictionMarkets.NextOver
            : request.Market.Trim();
        if (!PredictionMarketService.IsValidMarket(marketId))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid prediction market."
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

        var markets = await PredictionMarketService.GetMarketsAsync(db, matchId, cancellationToken);
        var market = markets.Single(candidate => candidate.Id == marketId);
        if (market.Locked)
        {
            return Conflict(new ProblemDetails
            {
                Title = "This prediction market is locked.",
                Detail = market.Prompt
            });
        }

        if (request.Innings != market.Inns || request.Over != market.LockAtOver)
        {
            return Conflict(new ProblemDetails
            {
                Title = "This prediction target is no longer available.",
                Detail = $"The active target is innings {market.Inns}, over {market.LockAtOver}."
            });
        }

        var selection = marketId == PredictionMarkets.NextOver
            ? request.Bucket.Trim()
            : request.Selection.Trim();
        if (!market.Options.Any(option => option.Value == selection))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid prediction selection.",
                Detail = $"Choose one of: {string.Join(", ", market.Options.Select(option => option.Label))}."
            });
        }

        var alreadyPredicted = await db.Predictions.AnyAsync(prediction =>
            prediction.MatchId == matchId
            && prediction.UserId == userId
            && prediction.Market == marketId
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
            Market = marketId,
            Innings = request.Innings,
            Over = request.Over,
            Bucket = marketId == PredictionMarkets.NextOver ? selection : string.Empty,
            Selection = selection,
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
                ConstraintName: "IX_Predictions_MatchId_UserId_Market_Innings_Over"
            })
        {
            return Conflict(new ProblemDetails { Title = "You have already predicted for this over." });
        }

        return Ok(new PredictionResponse(
            prediction.Id,
            prediction.Innings,
            prediction.Over,
            selection,
            prediction.ActualRuns,
            prediction.PointsScored,
            prediction.CreatedAtUtc,
            prediction.Market,
            prediction.Selection,
            prediction.Result,
            prediction.ScoredAtUtc,
            market.TeamName));
    }

    private static string TeamNameFor(string market, int innings)
    {
        var fixture = DemoFixtureSchedule.ForInnings(innings);
        if (market == PredictionMarkets.Winner)
        {
            return $"{fixture.Home.Name} vs {fixture.Away.Name}";
        }
        if (market == PredictionMarkets.TopBowler)
        {
            return innings % 2 == 1 ? fixture.Away.Name : fixture.Home.Name;
        }
        return innings % 2 == 1 ? fixture.Home.Name : fixture.Away.Name;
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

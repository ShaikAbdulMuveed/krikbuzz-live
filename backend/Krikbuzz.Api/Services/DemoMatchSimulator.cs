using Krikbuzz.Api.Data;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public sealed class DemoMatchSimulator(
    IServiceScopeFactory scopeFactory,
    BallFanout fanout,
    ILogger<DemoMatchSimulator> logger) : BackgroundService
{
    public const string MatchId = "demo";
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(2800);
    private readonly SemaphoreSlim _simulationLock = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SimulateNextBallAsync(stoppingToken);
        }
    }

    public Task<BallResponse> SimulateNextBallAsync(CancellationToken cancellationToken)
        => SimulateNextBallAsync(MatchId, cancellationToken);

    public async Task<BallResponse> SimulateNextBallAsync(
        string matchId,
        CancellationToken cancellationToken)
    {
        await _simulationLock.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MatchDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var match = await db.LockMatchAsync(matchId, cancellationToken);
            if (match is null)
            {
                throw new InvalidOperationException($"The demo match '{matchId}' does not exist.");
            }

            var previous = await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == matchId)
                .OrderByDescending(ball => ball.Seq)
                .FirstOrDefaultAsync(cancellationToken);

            var wicketsFallen = previous is null
                ? 0
                : await db.Balls.CountAsync(
                    ball => ball.MatchId == matchId
                        && ball.Innings == previous.Innings
                        && ball.Wicket,
                    cancellationToken);
            var previousInningsRuns = previous is null
                ? 0
                : await db.Balls.AsNoTracking()
                    .Where(ball => ball.MatchId == matchId && ball.Innings == previous.Innings)
                    .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken);
            int? previousTarget = previous is not null && previous.Innings % 2 == 0
                ? await db.Balls.AsNoTracking()
                    .Where(ball => ball.MatchId == matchId && ball.Innings == previous.Innings - 1)
                    .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken) + 1
                : null;
            var state = GetNextDeliveryState(previous, wicketsFallen, previousInningsRuns, previousTarget);
            int? target = state.Innings % 2 == 0
                ? await db.Balls.AsNoTracking()
                    .Where(ball => ball.MatchId == matchId && ball.Innings == state.Innings - 1)
                    .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken) + 1
                : null;
            var fixture = DemoFixtureSchedule.ForInnings(state.Innings);
            match.HomeTeam = fixture.Home.Name;
            match.AwayTeam = fixture.Away.Name;
            var batters = GetNextBatters(previous, state.Innings, wicketsFallen);
            var isFreeHit = previous is not null
                && previous.Innings == state.Innings
                && T20FreeHitRules.IsNextDeliveryFreeHit(
                    previous.IsFreeHit,
                    previous.LegalDelivery,
                    previous.ExtraType);
            var outcome = T20DeliveryOutcomeGenerator.Create(
                Random.Shared.Next(100),
                Random.Shared.Next(100),
                isFreeHit);
            var bowlerName = DemoFixtureSchedule.BowlerForOver(state.Innings, state.Over);
            var dismissedBatterName = outcome.Wicket
                ? outcome.DismissalType == "runOut" && Random.Shared.Next(2) == 1
                    ? batters.NonStriker
                    : batters.Striker
                : null;
            var ball = new BallDelivery
            {
                MatchId = matchId,
                Seq = (previous?.Seq ?? 0) + 1,
                HomeTeam = match.HomeTeam,
                AwayTeam = match.AwayTeam,
                Innings = state.Innings,
                Over = state.Over,
                BallInOver = state.LegalBallsCompleted + 1,
                DeliveryInOver = state.DeliveriesInOver + 1,
                BatterName = batters.Striker,
                NonStrikerName = batters.NonStriker,
                BowlerName = bowlerName,
                BatterRuns = outcome.BatterRuns,
                Extras = outcome.Extras,
                CompletedRuns = outcome.CompletedRuns,
                ExtraType = outcome.ExtraType,
                Wicket = outcome.Wicket,
                DismissalType = outcome.DismissalType,
                DismissedBatterName = dismissedBatterName,
                LegalDelivery = outcome.LegalDelivery,
                IsFreeHit = isFreeHit,
                CommentaryStatus = BallCommentaryStatuses.Pending,
                DeliveredAtUtc = DateTimeOffset.UtcNow
            };
            ball.Commentary = CommentaryTemplateGenerator.Generate(ball);

            var wicketsBeforeDelivery = state.Innings == previous?.Innings
                ? wicketsFallen
                : 0;
            var legalBallsAfterDelivery = (ball.Over - 1) * 6
                + (ball.LegalDelivery ? ball.BallInOver : ball.BallInOver - 1);
            var runsBeforeDelivery = state.Innings == previous?.Innings
                ? previousInningsRuns
                : 0;
            var inningsComplete = CricketInningsRules.IsComplete(
                legalBallsAfterDelivery,
                wicketsBeforeDelivery + (ball.Wicket ? 1 : 0),
                runsBeforeDelivery + ball.TotalRuns,
                target);

            db.Balls.Add(ball);
            await db.SaveChangesAsync(cancellationToken);
            var scoredPredictions = false;
            if ((ball.LegalDelivery && ball.BallInOver == 6) || inningsComplete)
            {
                await ScorePredictionsForOverAsync(db, ball, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                scoredPredictions = true;
            }
            if (await PredictionMarketScorer.ScoreAsync(db, ball, inningsComplete, cancellationToken))
            {
                await db.SaveChangesAsync(cancellationToken);
                scoredPredictions = true;
            }

            var currentInningsBalls = await db.Balls.AsNoTracking()
                .Where(delivery =>
                    delivery.MatchId == ball.MatchId
                    && delivery.Innings == ball.Innings)
                .OrderBy(delivery => delivery.Seq)
                .ToListAsync(cancellationToken);
            var lastCompletedOver = ball.LegalDelivery && ball.BallInOver == 6
                ? OverSummaryResponse.From(currentInningsBalls)
                : null;
            var wicketsAfterDelivery = currentInningsBalls.Count(delivery => delivery.Wicket);
            var nextBatters = GetNextBatters(ball, ball.Innings, wicketsAfterDelivery);
            var liveDetails = LiveScorecardDetailsResponse.From(
                currentInningsBalls,
                nextBatters.Striker,
                nextBatters.NonStriker,
                inningsComplete);

            await transaction.CommitAsync(cancellationToken);
            var response = BallResponse.From(ball);
            fanout.Publish(matchId, response, lastCompletedOver, liveDetails);
            if (scoredPredictions)
            {
                var leaderboard = await LeaderboardQuery.LoadAsync(db, matchId, cancellationToken);
                fanout.PublishLeaderboard(
                    matchId,
                    new LeaderboardSocketMessage("leaderboard", leaderboard));
            }
            logger.LogInformation(
                "Simulated ball {Seq} for {MatchId}: innings {Innings}, over {Over}.{Ball}",
                ball.Seq,
                matchId,
                ball.Innings,
                ball.Over,
                ball.BallInOver);
            return response;
        }
        finally
        {
            _simulationLock.Release();
        }
    }

    internal static (string Striker, string NonStriker) GetNextBatters(
        BallDelivery? previous,
        int nextInnings,
        int wicketsFallen)
    {
        var lineup = DemoFixtureSchedule.BattingLineupForInnings(nextInnings);
        if (previous is null || previous.Innings != nextInnings)
        {
            return (lineup[0], lineup[1]);
        }

        var striker = previous.BatterName;
        var nonStriker = previous.NonStrikerName;

        if (previous.Wicket)
        {
            var incomingBatter = lineup[Math.Min(wicketsFallen + 1, lineup.Count - 1)];
            if (previous.DismissedBatterName == previous.NonStrikerName)
            {
                nonStriker = incomingBatter;
            }
            else
            {
                striker = incomingBatter;
            }
        }

        if (CricketInningsRules.CompletedRunsChangeStrike(previous.CompletedRuns))
        {
            (striker, nonStriker) = (nonStriker, striker);
        }

        if (previous.LegalDelivery && previous.BallInOver == 6)
        {
            (striker, nonStriker) = (nonStriker, striker);
        }

        return (striker, nonStriker);
    }

    private static async Task ScorePredictionsForOverAsync(
        MatchDbContext db,
        BallDelivery completedBall,
        CancellationToken cancellationToken)
    {
        var overBalls = db.Balls.AsNoTracking()
            .Where(ball =>
                ball.MatchId == completedBall.MatchId
                && ball.Innings == completedBall.Innings
                && ball.Over == completedBall.Over);
        var actualRuns = await overBalls.SumAsync(
            ball => ball.BatterRuns + ball.Extras,
            cancellationToken);
        var predictions = await db.Predictions
            .Where(prediction =>
                prediction.MatchId == completedBall.MatchId
                && prediction.Innings == completedBall.Innings
                && prediction.Over == completedBall.Over
                && prediction.Market == PredictionMarkets.NextOver
                && prediction.PointsScored == null)
            .ToListAsync(cancellationToken);
        var scoredAt = DateTimeOffset.UtcNow;

        foreach (var prediction in predictions)
        {
            prediction.ActualRuns = actualRuns;
            prediction.PointsScored = PredictionScorer.Score(prediction.Bucket, actualRuns);
            prediction.ScoredAtUtc = scoredAt;
        }
    }

    private static DeliveryState GetNextDeliveryState(
        BallDelivery? previous,
        int wicketsFallen,
        int inningsRuns,
        int? target)
    {
        if (previous is null)
        {
            return new DeliveryState(1, 1, 0, 0);
        }

        var legalBallsCompletedInOver = previous.LegalDelivery
            ? previous.BallInOver
            : previous.BallInOver - 1;
        var legalBallsCompletedInInnings = (previous.Over - 1) * 6 + legalBallsCompletedInOver;
        if (CricketInningsRules.IsComplete(
            legalBallsCompletedInInnings,
            wicketsFallen,
            inningsRuns,
            target))
        {
            return new DeliveryState(previous.Innings + 1, 1, 0, 0);
        }

        var over = previous.Over;
        var deliveriesInOver = previous.DeliveryInOver;

        if (previous.LegalDelivery && legalBallsCompletedInOver == 6)
        {
            over++;
            deliveriesInOver = 0;
            legalBallsCompletedInOver = 0;
        }

        return new DeliveryState(
            previous.Innings,
            over,
            legalBallsCompletedInOver,
            deliveriesInOver);
    }

    private sealed record DeliveryState(int Innings, int Over, int LegalBallsCompleted, int DeliveriesInOver);
}

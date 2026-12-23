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
    private static readonly string[][] BattingLineups =
    [
        ["Arjun Mehta", "Rohan Verma", "Ishaan Kapoor", "Dev Patel", "Kunal Rao", "Nikhil Shah", "Aarav Joshi", "Kabir Singh", "Aditya Nair", "Vikram Das", "Sameer Khan"],
        ["Ethan Clarke", "Noah Wilson", "Liam Cooper", "Oliver Hayes", "Jack Turner", "Mason Brooks", "Charlie Reed", "Henry Cole", "Leo Foster", "Max Bennett", "Lucas Ward"]
    ];
    private static readonly string[][] BowlingLineups =
    [
        ["Aarav Rao", "Kabir Mehta", "Nikhil Das", "Rohan Patel", "Dev Singh"],
        ["Ethan Ward", "Mason Cole", "Noah Price", "Jack Brooks", "Liam Hayes"]
    ];
    private readonly SemaphoreSlim _simulationLock = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SimulateNextBallAsync(stoppingToken);
        }
    }

    public async Task<BallResponse> SimulateNextBallAsync(CancellationToken cancellationToken)
    {
        await _simulationLock.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MatchDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var match = await db.LockMatchAsync(MatchId, cancellationToken);
            if (match is null)
            {
                throw new InvalidOperationException($"The demo match '{MatchId}' does not exist.");
            }

            var previous = await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == MatchId)
                .OrderByDescending(ball => ball.Seq)
                .FirstOrDefaultAsync(cancellationToken);

            var wicketsFallen = previous is null
                ? 0
                : await db.Balls.CountAsync(
                    ball => ball.MatchId == MatchId
                        && ball.Innings == previous.Innings
                        && ball.Wicket,
                    cancellationToken);
            var state = GetNextDeliveryState(previous, wicketsFallen);
            var batters = await GetNextBattersAsync(db, previous, state.Innings, cancellationToken);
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
            var bowlerName = GetBowlerName(state.Innings, state.Over);
            var dismissedBatterName = outcome.Wicket
                ? outcome.DismissalType == "runOut" && Random.Shared.Next(2) == 1
                    ? batters.NonStriker
                    : batters.Striker
                : null;
            var ball = new BallDelivery
            {
                MatchId = MatchId,
                Seq = (previous?.Seq ?? 0) + 1,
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

            var wicketsBeforeDelivery = state.Innings == previous?.Innings
                ? wicketsFallen
                : 0;
            var legalBallsAfterDelivery = (ball.Over - 1) * 6
                + (ball.LegalDelivery ? ball.BallInOver : ball.BallInOver - 1);
            var inningsComplete = CricketInningsRules.IsComplete(
                legalBallsAfterDelivery,
                wicketsBeforeDelivery + (ball.Wicket ? 1 : 0));

            db.Balls.Add(ball);
            await db.SaveChangesAsync(cancellationToken);
            if ((ball.LegalDelivery && ball.BallInOver == 6) || inningsComplete)
            {
                await ScorePredictionsForOverAsync(db, ball, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            var response = BallResponse.From(ball);
            fanout.Publish(MatchId, response);
            logger.LogInformation(
                "Simulated ball {Seq} for {MatchId}: innings {Innings}, over {Over}.{Ball}",
                ball.Seq,
                MatchId,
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

    private static async Task<(string Striker, string NonStriker)> GetNextBattersAsync(
        MatchDbContext db,
        BallDelivery? previous,
        int nextInnings,
        CancellationToken cancellationToken)
    {
        var lineup = BattingLineups[(nextInnings - 1) % BattingLineups.Length];
        if (previous is null || previous.Innings != nextInnings)
        {
            return (lineup[0], lineup[1]);
        }

        var striker = previous.BatterName;
        var nonStriker = previous.NonStrikerName;

        if (previous.Wicket)
        {
            var wicketsFallen = await db.Balls.CountAsync(
                ball => ball.MatchId == previous.MatchId
                    && ball.Innings == previous.Innings
                    && ball.Wicket,
                cancellationToken);
            var incomingBatter = lineup[Math.Min(wicketsFallen + 1, lineup.Length - 1)];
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

    private static string GetBowlerName(int innings, int over)
    {
        var bowlingLineup = innings % 2 == 1 ? BowlingLineups[1] : BowlingLineups[0];
        return bowlingLineup[T20BowlingRules.BowlerIndexForOver(over)];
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

    private static DeliveryState GetNextDeliveryState(BallDelivery? previous, int wicketsFallen)
    {
        if (previous is null)
        {
            return new DeliveryState(1, 1, 0, 0);
        }

        var legalBallsCompletedInOver = previous.LegalDelivery
            ? previous.BallInOver
            : previous.BallInOver - 1;
        var legalBallsCompletedInInnings = (previous.Over - 1) * 6 + legalBallsCompletedInOver;
        if (CricketInningsRules.IsComplete(legalBallsCompletedInInnings, wicketsFallen))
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

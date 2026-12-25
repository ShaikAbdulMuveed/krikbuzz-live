using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public static class PredictionMarketService
{
    public static async Task<IReadOnlyList<PredictionMarketDefinition>> GetMarketsAsync(
        MatchDbContext db,
        string matchId,
        CancellationToken cancellationToken)
    {
        var last = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderByDescending(ball => ball.Seq)
            .FirstOrDefaultAsync(cancellationToken);
        var match = await db.Matches.AsNoTracking()
            .SingleAsync(candidate => candidate.Id == matchId, cancellationToken);
        var innings = last?.Innings ?? 1;
        var over = last?.Over ?? 1;
        var legalBalls = last is null
            ? 0
            : (last.Over - 1) * 6 + (last.LegalDelivery ? last.BallInOver : last.BallInOver - 1);
        var fixture = DemoFixtureSchedule.ForInnings(innings);
        var batting = DemoFixtureSchedule.BattingLineupForInnings(innings);
        var bowling = innings % 2 == 1 ? fixture.Away.Players : fixture.Home.Players;
        var teams = new[] { match.HomeTeam, match.AwayTeam, "Tie" }.Distinct(StringComparer.Ordinal);
        var next = await GetNextOverAsync(db, matchId, last, cancellationToken);
        var currentRuns = last is null
            ? 0
            : await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == matchId && ball.Innings == innings)
                .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken);
        var inningsStart = innings % 2 == 1 ? innings : innings - 1;
        var battingTeam = innings % 2 == 1 ? fixture.Home.Name : fixture.Away.Name;
        var bowlingTeam = innings % 2 == 1 ? fixture.Away.Name : fixture.Home.Name;
        var nextBattingTeam = TeamForInnings(next?.Innings ?? innings);
        var fixtureLabel = $"{fixture.Home.Name} vs {fixture.Away.Name}";

        return
        [
            ScoreMarket(
                PredictionMarkets.NextOver,
                "Next over",
                next is null
                    ? "The next over opens with the next innings."
                    : $"How many runs will {nextBattingTeam} score in {InningsLabel(next.Value.Innings)}, over {next.Value.Over}?",
                next?.Innings ?? innings,
                next?.Over ?? 20,
                next is null,
                ["0-5", "6-10", "11+"],
                nextBattingTeam),
            ScoreMarket(PredictionMarkets.Powerplay, "Powerplay", $"Predict {battingTeam}'s score after 6 overs from the current {currentRuns}.", innings, 6, HasTargetOverStarted(legalBalls, 6), DynamicRanges(currentRuns, legalBalls, 36, 55), battingTeam),
            ScoreMarket(PredictionMarkets.TenOvers, "At 10 overs", $"Predict {battingTeam}'s score at 10 overs from the current {currentRuns}.", innings, 10, HasTargetOverStarted(legalBalls, 10), DynamicRanges(currentRuns, legalBalls, 60, 85), battingTeam),
            ScoreMarket(PredictionMarkets.FifteenOvers, "At 15 overs", $"Predict {battingTeam}'s score at 15 overs from the current {currentRuns}.", innings, 15, HasTargetOverStarted(legalBalls, 15), DynamicRanges(currentRuns, legalBalls, 90, 130), battingTeam),
            ScoreMarket(PredictionMarkets.InningsTotal, "Innings total", $"Predict {battingTeam}'s final total from the current {currentRuns}.", innings, 20, HasTargetOverStarted(legalBalls, 20), DynamicRanges(currentRuns, legalBalls, 120, 175), battingTeam),
            new(PredictionMarkets.Winner, "Match winner", $"Who wins {fixtureLabel}? Locks after the powerplay.", inningsStart, 1, legalBalls >= 36, teams.Select(Option).ToList(), fixtureLabel),
            new(PredictionMarkets.TopBatter, "Top batter", $"Who finishes as {battingTeam}'s top batter? Locks after the powerplay.", innings, 1, legalBalls >= 36, batting.Select(Option).ToList(), battingTeam),
            new(PredictionMarkets.TopBowler, "Top bowler", $"Who takes the most wickets for {bowlingTeam}? Locks after the powerplay.", innings, 1, legalBalls >= 36, bowling.Select(Option).Take(5).ToList(), bowlingTeam)
        ];
    }

    public static bool IsValidMarket(string market) =>
        market is PredictionMarkets.NextOver
            or PredictionMarkets.Powerplay
            or PredictionMarkets.TenOvers
            or PredictionMarkets.FifteenOvers
            or PredictionMarkets.InningsTotal
            or PredictionMarkets.Winner
            or PredictionMarkets.TopBatter
            or PredictionMarkets.TopBowler;

    public static bool HasTargetOverStarted(int legalBalls, int targetOver) =>
        legalBalls >= (targetOver - 1) * 6;

    private static PredictionMarketDefinition ScoreMarket(
        string id,
        string label,
        string prompt,
        int innings,
        int over,
        bool locked,
        IEnumerable<string> values,
        string teamName = "") =>
        new(id, label, prompt, innings, over, locked, values.Select(Option).ToList(), teamName);

    private static PredictionMarketOption Option(string value) => new(value, value);

    private static string InningsLabel(int innings) =>
        innings % 2 == 1 ? "first innings" : "second innings";

    private static string TeamForInnings(int innings)
    {
        var fixture = DemoFixtureSchedule.ForInnings(innings);
        return innings % 2 == 1 ? fixture.Home.Name : fixture.Away.Name;
    }

    public static IReadOnlyList<string> DynamicRanges(
        int currentRuns,
        int legalBalls,
        int targetBalls,
        int fallbackProjection)
    {
        var projected = legalBalls > 0
            ? Math.Max(currentRuns, (int)Math.Round(currentRuns * (double)targetBalls / legalBalls))
            : fallbackProjection;
        var width = Math.Max(5, (int)Math.Ceiling((projected - currentRuns + 20) / 5d));
        var center = Math.Max(currentRuns + width * 2, projected);
        var firstEnd = center - width * 2 - 1;
        var secondEnd = center - width - 1;
        var thirdEnd = center - 1;
        firstEnd = Math.Max(currentRuns, firstEnd);
        secondEnd = Math.Max(firstEnd + width, secondEnd);
        thirdEnd = Math.Max(secondEnd + width, thirdEnd);

        return
        [
            $"{currentRuns}-{firstEnd}",
            $"{firstEnd + 1}-{secondEnd}",
            $"{secondEnd + 1}-{thirdEnd}",
            $"{thirdEnd + 1}+"
        ];
    }

    private static async Task<(int Innings, int Over)?> GetNextOverAsync(
        MatchDbContext db,
        string matchId,
        BallDelivery? last,
        CancellationToken cancellationToken)
    {
        if (last is null) return (1, 1);
        var wickets = await db.Balls.CountAsync(
            ball => ball.MatchId == matchId && ball.Innings == last.Innings && ball.Wicket,
            cancellationToken);
        var runs = await db.Balls
            .Where(ball => ball.MatchId == matchId && ball.Innings == last.Innings)
            .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken);
        var target = last.Innings % 2 == 0
            ? await db.Balls
                .Where(ball => ball.MatchId == matchId && ball.Innings == last.Innings - 1)
                .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken) + 1
            : (int?)null;
        var legal = (last.Over - 1) * 6 + (last.LegalDelivery ? last.BallInOver : last.BallInOver - 1);
        if (CricketInningsRules.IsComplete(legal, wickets, runs, target)) return (last.Innings + 1, 1);
        return last.Over >= 20 ? null : (last.Innings, last.Over + 1);
    }
}

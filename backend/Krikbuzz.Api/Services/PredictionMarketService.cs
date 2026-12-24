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

        return
        [
            ScoreMarket(
                PredictionMarkets.NextOver,
                "Next over",
                next is null
                    ? "Next over opens with the next innings"
                    : $"How many runs in the {InningsLabel(next.Value.Innings)}, over {next.Value.Over}?",
                next?.Innings ?? innings,
                next?.Over ?? 20,
                next is null,
                ["0-5", "6-10", "11+"]),
            ScoreMarket(PredictionMarkets.Powerplay, "Powerplay", "What will the score be after 6 overs?", innings, 6, legalBalls >= 36, ["0-45", "46-55", "56-65", "66+"]),
            ScoreMarket(PredictionMarkets.TenOvers, "At 10 overs", "Where will the innings score stand at 10 overs?", innings, 10, legalBalls >= 60, ["0-65", "66-80", "81-95", "96+"]),
            ScoreMarket(PredictionMarkets.FifteenOvers, "At 15 overs", "Where will the innings score stand at 15 overs?", innings, 15, legalBalls >= 90, ["0-105", "106-125", "126-145", "146+"]),
            ScoreMarket(PredictionMarkets.InningsTotal, "Innings total", "Which bucket will the final innings total land in?", innings, 20, legalBalls >= 120, ["0-140", "141-165", "166-190", "191+"]),
            new(PredictionMarkets.Winner, "Match winner", "Who wins this match? Locks after the powerplay.", innings, 1, innings % 2 == 0 || legalBalls >= 36, teams.Select(Option).ToList()),
            new(PredictionMarkets.TopBatter, "Top batter", "Who finishes as this innings' top batter? Locks after the powerplay.", innings, 1, legalBalls >= 36, batting.Select(Option).ToList()),
            new(PredictionMarkets.TopBowler, "Top bowler", "Who takes the most wickets this innings? Locks after the powerplay.", innings, 1, legalBalls >= 36, bowling.Select(Option).Take(5).ToList())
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

    private static PredictionMarketDefinition ScoreMarket(
        string id,
        string label,
        string prompt,
        int innings,
        int over,
        bool locked,
        IEnumerable<string> values) =>
        new(id, label, prompt, innings, over, locked, values.Select(Option).ToList());

    private static PredictionMarketOption Option(string value) => new(value, value);

    private static string InningsLabel(int innings) =>
        innings % 2 == 1 ? "first innings" : "second innings";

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

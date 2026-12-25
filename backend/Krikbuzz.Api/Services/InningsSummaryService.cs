using System.Collections.Concurrent;
using System.Text;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public sealed class InningsSummaryService(
    MatchDbContext db,
    IAiChatCompletionClient aiClient,
    IConfiguration configuration,
    ILogger<InningsSummaryService> logger)
{
    private static readonly ConcurrentDictionary<(string MatchId, int Innings), Task<InningsSummaryResponse>>
        SummaryCache = new();

    public async Task<IReadOnlyList<InningsSummaryResponse>> GetCompletedAsync(
        string matchId,
        CancellationToken cancellationToken)
    {
        var latest = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderByDescending(ball => ball.Seq)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null)
        {
            return [];
        }
        var balls = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId && ball.Innings < latest.Innings)
            .OrderBy(ball => ball.Seq)
            .ToListAsync(cancellationToken);
        var summaries = new List<InningsSummaryResponse>();
        foreach (var innings in balls.GroupBy(ball => ball.Innings).OrderByDescending(group => group.Key))
        {
            var inningsBalls = innings.ToList();
            summaries.Add(await SummaryCache.GetOrAdd(
                (matchId, innings.Key),
                _ => BuildAsync(inningsBalls, CancellationToken.None)));
            if (summaries.Count == 2)
            {
                break;
            }
        }
        foreach (var key in SummaryCache.Keys.Where(key =>
                     key.MatchId == matchId
                     && key.Innings < latest.Innings - 2))
        {
            SummaryCache.TryRemove(key, out _);
        }
        return summaries;
    }

    private async Task<InningsSummaryResponse> BuildAsync(
        IReadOnlyList<BallDelivery> balls,
        CancellationToken cancellationToken)
    {
        var first = balls[0];
        var fixture = DemoFixtureSchedule.ForInnings(first.Innings);
        var team = first.Innings % 2 == 1 ? fixture.Home.Name : fixture.Away.Name;
        var score = ScorecardResponse.From(balls);
        var facts = BuildFacts(balls);
        var fallback = facts.Select((text, index) => new InningsHighlight(
            index switch { 0 => "Best over", 1 => "Big performer", _ => "Turning point" },
            text)).ToList();
        var model = configuration["AI:AskModel"];
        var prompt = new StringBuilder()
            .Append("Rewrite these three cricket facts as exactly three short highlights. ")
            .Append("Return JSON array with objects containing title and text. ")
            .Append("Do not add facts or numbers. Facts: ")
            .Append(string.Join(" | ", facts));
        try
        {
            var response = await aiClient.CompleteAsync(
                AiFeature.Ask,
                model ?? string.Empty,
                "You summarize only supplied stored cricket facts. Return JSON with exactly three items.",
                prompt.ToString(),
                jsonMode: true,
                cancellationToken);
            var parsed = System.Text.Json.JsonSerializer.Deserialize<List<InningsHighlight>>(
                response,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            if (parsed is { Count: 3 }
                && parsed.All(highlight =>
                    !string.IsNullOrWhiteSpace(highlight.Title)
                    && highlight.Title.Length <= 40))
            {
                fallback = parsed
                    .Select((highlight, index) => new InningsHighlight(
                        highlight.Title,
                        facts[index]))
                    .ToList();
            }
        }
        catch (AiProviderException exception)
        {
            logger.LogDebug(
                exception,
                "Innings summary AI unavailable for innings {Innings}; using grounded highlights.",
                first.Innings);
        }
        catch (System.Text.Json.JsonException exception)
        {
            logger.LogDebug(
                exception,
                "Innings summary AI returned invalid JSON for innings {Innings}; using grounded highlights.",
                first.Innings);
        }

        return new InningsSummaryResponse(
            first.Innings,
            team,
            score.Runs,
            score.Wickets,
            score.Overs,
            fallback);
    }

    private static IReadOnlyList<string> BuildFacts(IReadOnlyList<BallDelivery> balls)
    {
        var bestOver = balls.GroupBy(ball => ball.Over)
            .Select(group => new
            {
                Over = group.Key,
                Runs = group.Sum(ball => ball.TotalRuns),
                Wickets = group.Count(ball => ball.Wicket)
            })
            .OrderByDescending(item => item.Runs)
            .ThenBy(item => item.Over)
            .First();
        var topBatter = balls.Where(ball => ball.BatterRuns > 0)
            .GroupBy(ball => ball.BatterName)
            .Select(group => new { Name = group.Key, Runs = group.Sum(ball => ball.BatterRuns) })
            .OrderByDescending(item => item.Runs)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .First();
        var wicketOver = balls.GroupBy(ball => ball.Over)
            .Select(group => new { Over = group.Key, Wickets = group.Count(ball => ball.Wicket) })
            .OrderByDescending(item => item.Wickets)
            .ThenBy(item => item.Over)
            .First();
        var latestWicket = balls.LastOrDefault(ball => ball.Wicket);

        return
        [
            $"Over {bestOver.Over} produced {bestOver.Runs} runs and {bestOver.Wickets} wicket{(bestOver.Wickets == 1 ? string.Empty : "s")}.",
            $"{topBatter.Name} led the innings with {topBatter.Runs} runs.",
            latestWicket is null
                ? $"Over {wicketOver.Over} had the highest wicket impact with {wicketOver.Wickets} wicket{(wicketOver.Wickets == 1 ? string.Empty : "s")}."
                : $"The final wicket was {latestWicket.DismissedBatterName ?? latestWicket.BatterName}, dismissed at {latestWicket.Over}.{latestWicket.BallInOver}."
        ];
    }
}

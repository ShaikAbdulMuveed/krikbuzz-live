using System.Text.Json;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Services;

public sealed class AskMatchService(
    MatchDbContext db,
    IAiChatCompletionClient aiClient,
    IConfiguration configuration,
    ILogger<AskMatchService> logger)
{
    private const string SystemPrompt =
        "You route questions to stored cricket facts. Return only JSON with a single property named fact. " +
        "Choose exactly one of the allowed fact keys only if it directly answers the question. " +
        "Otherwise return {\"fact\":null}. Never create, calculate, or return an answer or any other key.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string Refusal =
        "I can only answer questions supported by this match's stored score, chase, batters, bowlers, milestones, overs, boundaries, rates, last delivery, or Krikbuzz prediction, leaderboard, chat, and account rules.";

    public async Task<AskMatchResponse?> AskAsync(
        string matchId,
        string question,
        CancellationToken cancellationToken)
    {
        var match = await db.Matches.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == matchId, cancellationToken);
        if (match is null)
        {
            return null;
        }

        var balls = await db.Balls.AsNoTracking()
            .Where(ball => ball.MatchId == matchId)
            .OrderBy(ball => ball.Seq)
            .ToListAsync(cancellationToken);
        var facts = MatchFactBuilder.Build(match, balls);
        var relevantFacts = AskMatchQuestionRouter.FindRelevantFacts(question, facts);
        if (relevantFacts.Count == 0)
        {
            return new AskMatchResponse(Refusal);
        }

        var allowedKeys = string.Join(", ", relevantFacts.Keys);
        var systemPrompt = $"{SystemPrompt} Allowed keys: {allowedKeys}.";
        var model = configuration["AI:AskModel"];
        try
        {
            var selection = await aiClient.CompleteAsync(
                AiFeature.Ask,
                model ?? string.Empty,
                systemPrompt,
                $"Question: {question}\nAvailable facts: {JsonSerializer.Serialize(relevantFacts, JsonOptions)}",
                jsonMode: true,
                cancellationToken);

            return new AskMatchResponse(AskMatchFactSelector.SelectAnswer(selection, relevantFacts) ?? Refusal);
        }
        catch (AiProviderException exception)
        {
            logger.LogWarning(
                exception,
                "Ask-the-match AI failed for match {MatchId}; using a grounded deterministic fallback.",
                matchId);
            return new AskMatchResponse(AskMatchFactSelector.SelectFallback(relevantFacts, Refusal));
        }
    }
}

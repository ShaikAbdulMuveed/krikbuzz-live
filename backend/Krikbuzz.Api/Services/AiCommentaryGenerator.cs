using System.Text.Json;
using System.Text.RegularExpressions;
using Krikbuzz.Api.Contracts;

namespace Krikbuzz.Api.Services;

public sealed class AiCommentaryGenerator(
    IAiChatCompletionClient aiClient,
    IConfiguration configuration)
{
    private const string SystemPrompt =
        "Write one concise line of cricket commentary using only the supplied delivery fields. " +
        "Use supplied bowler, free-hit, and dismissal details exactly when present. " +
        "Do not infer shot type, field placement, intent, or match context. " +
        "Do not add statistics or events that are not in the data.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> GenerateAsync(BallResponse ball, CancellationToken cancellationToken)
    {
        var model = configuration["AI:CommentaryModel"];
        var delivery = new
        {
            ball.Seq,
            ball.Innings,
            ball.Over,
            ball.Ball,
            ball.BatterName,
            ball.BowlerName,
            ball.BatterRuns,
            ball.Extras,
            ball.CompletedRuns,
            ball.ExtraType,
            ball.TotalRuns,
            ball.Wicket,
            ball.DismissalType,
            ball.DismissedBatterName,
            ball.IsFreeHit,
            ball.LegalDelivery
        };
        var content = await aiClient.CompleteAsync(
            model ?? string.Empty,
            SystemPrompt,
            JsonSerializer.Serialize(delivery, JsonOptions),
            jsonMode: false,
            cancellationToken);
        var commentary = Regex.Replace(content, @"\s+", " ").Trim();
        if (commentary.Length is 0 or > 500)
        {
            throw new AiProviderException(
                "The commentary model returned an empty or overlong line.",
                retryable: false);
        }

        return commentary;
    }
}

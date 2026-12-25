using System.Text.Json;
using System.Text.RegularExpressions;
using Krikbuzz.Api.Contracts;

namespace Krikbuzz.Api.Services;

public sealed class AiCommentaryGenerator(
    IAiChatCompletionClient aiClient,
    IConfiguration configuration)
{
    private const string SystemPrompt =
        "Write one concise line per delivery, in input sequence order, using only supplied delivery fields. " +
        "Use supplied bowler, free-hit, and dismissal details exactly when present. " +
        "Do not infer shot type, field placement, intent, or match context. " +
        "Do not add statistics or events. Return JSON with a `commentary` array containing exactly one " +
        "string per delivery. Keep each line to at most eight words.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<string>> GenerateBatchAsync(
        IReadOnlyList<BallResponse> balls,
        CancellationToken cancellationToken)
    {
        if (balls.Count == 0)
        {
            throw new ArgumentException("At least one delivery is required.", nameof(balls));
        }

        var deliveries = balls.Select(ball => new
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
        });
        var content = await aiClient.CompleteAsync(
            AiFeature.Commentary,
            configuration["AI:Commentary:Model"]
                ?? configuration["AI:CommentaryModel"]
                ?? string.Empty,
            SystemPrompt,
            JsonSerializer.Serialize(new { deliveries }, JsonOptions),
            jsonMode: true,
            cancellationToken);

        CommentaryResponse? response;
        try
        {
            response = JsonSerializer.Deserialize<CommentaryResponse>(content, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new AiProviderException(
                "The commentary model returned invalid batch JSON.",
                retryable: false,
                exception);
        }

        var lines = response?.Commentary;
        if (lines is null || lines.Length != balls.Count)
        {
            throw new AiProviderException(
                "The commentary model must return one line per delivery.",
                retryable: false);
        }

        var normalizedLines = new string[lines.Length];
        for (var index = 0; index < lines.Length; index++)
        {
            var line = Regex.Replace(lines[index] ?? string.Empty, @"\s+", " ").Trim();
            if (line.Length is 0 or > 500)
            {
                throw new AiProviderException(
                    "The commentary model returned an empty or overlong line.",
                    retryable: false);
            }

            normalizedLines[index] = line;
        }

        return normalizedLines;
    }

    private sealed record CommentaryResponse(string?[]? Commentary);
}

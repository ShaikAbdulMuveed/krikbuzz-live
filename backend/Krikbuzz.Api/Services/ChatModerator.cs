using System.Text.Json;

namespace Krikbuzz.Api.Services;

public sealed class ChatModerator(
    IAiChatCompletionClient aiClient,
    IConfiguration configuration,
    ILogger<ChatModerator> logger)
{
    public async Task<bool> IsAllowedAsync(string text, CancellationToken cancellationToken)
    {
        var model = configuration["AI:ModerationModel"];
        if (string.IsNullOrWhiteSpace(model))
        {
            throw new ChatModerationUnavailableException(
                "AI moderation is not configured. Set AI:ModerationModel.");
        }

        string content;
        try
        {
            content = await aiClient.CompleteAsync(
                AiFeature.Moderation,
                model,
                "Moderate the user's cricket chat message. Block harassment, hate, threats, and explicit abuse. Return only JSON: {\"allowed\":true} or {\"allowed\":false}.",
                text,
                jsonMode: true,
                cancellationToken);
        }
        catch (AiProviderException exception)
        {
            logger.LogError(exception, "AI moderation provider is unavailable.");
            throw new ChatModerationUnavailableException(
                "AI moderation is temporarily unavailable.",
                exception);
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("allowed", out var allowed)
                && allowed.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return allowed.GetBoolean();
            }

            throw new JsonException("Moderation response did not contain a boolean allowed decision.");
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "AI moderation provider returned an invalid response.");
            throw new ChatModerationUnavailableException(
                "The AI moderation response was invalid.",
                exception);
        }
    }
}

public sealed class ChatModerationUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}

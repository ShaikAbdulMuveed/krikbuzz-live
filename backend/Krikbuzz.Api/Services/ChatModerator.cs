using System.Text.Json;

namespace Krikbuzz.Api.Services;

public sealed class ChatModerator(
    IAiChatCompletionClient aiClient,
    IConfiguration configuration,
    ILogger<ChatModerator> logger)
{
    public async Task<ChatModerationDecision> ModerateAsync(
        string text,
        CancellationToken cancellationToken)
    {
        try
        {
            var aiAllowed = await IsAllowedAsync(text, cancellationToken);
            if (aiAllowed && !LocalSafetyRules.IsAllowed(text))
            {
                return new ChatModerationDecision(
                    false,
                    ChatModerationSources.AiLocalPolicy);
            }
            return new ChatModerationDecision(aiAllowed, ChatModerationSources.Ai);
        }
        catch (ChatModerationUnavailableException exception)
            when (exception.InnerException is AiProviderException { Retryable: true })
        {
            logger.LogWarning(
                exception,
                "AI moderation is temporarily unavailable; evaluating message with conservative local safety rules.");
            return new ChatModerationDecision(
                LocalSafetyRules.IsAllowed(text),
                ChatModerationSources.LocalFallback);
        }
    }

    public async Task<bool> IsAllowedAsync(string text, CancellationToken cancellationToken)
    {
        var model = configuration["AI:Moderation:Model"]
            ?? configuration["AI:ModerationModel"];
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
                jsonMode: false,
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
        }
        catch (JsonException exception)
        {
            var normalized = content.Trim().ToLowerInvariant();
            if (normalized == "safe"
                || normalized.StartsWith("safe\n", StringComparison.Ordinal))
            {
                return true;
            }
            if (normalized == "unsafe"
                || normalized.StartsWith("unsafe\n", StringComparison.Ordinal))
            {
                return false;
            }

            logger.LogError(exception, "AI moderation provider returned an invalid response.");
            throw new ChatModerationUnavailableException(
                "The AI moderation response was invalid.",
                exception);
        }

        var guardDecision = content.Trim().ToLowerInvariant();
        if (guardDecision == "safe"
            || guardDecision.StartsWith("safe\n", StringComparison.Ordinal))
        {
            return true;
        }
        if (guardDecision == "unsafe"
            || guardDecision.StartsWith("unsafe\n", StringComparison.Ordinal))
        {
            return false;
        }

        logger.LogError("AI moderation provider returned an unsupported response shape.");
        throw new ChatModerationUnavailableException(
            "The AI moderation response was invalid.");
    }
}

public sealed class ChatModerationUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}

public sealed record ChatModerationDecision(bool Allowed, string Source);

public static class ChatModerationSources
{
    public const string Ai = "ai";
    public const string AiLocalPolicy = "ai-local-policy";
    public const string LocalFallback = "local-fallback";
}

internal static class LocalSafetyRules
{
    private static readonly string[] BlockedPhrases =
    [
        "kill yourself",
        "i will kill",
        "i'll kill",
        "go die",
        "hate you",
        "terrorist",
        "rape",
        "nazi",
        "fucking idiot",
        "stupid bitch",
        "fuck you",
        "idiot",
        "moron",
        "bastard",
        "retard",
        "slut",
        "nigger",
        "faggot"
    ];

    public static bool IsAllowed(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length is 0 or > 500)
        {
            return false;
        }

        var normalized = trimmed.ToLowerInvariant()
            .Replace('0', 'o')
            .Replace('1', 'i')
            .Replace('3', 'e')
            .Replace('4', 'a')
            .Replace('5', 's')
            .Replace('@', 'a');
        if (BlockedPhrases.Any(phrase => normalized.Contains(
                phrase,
                StringComparison.Ordinal)))
        {
            return false;
        }

        if (trimmed.Contains("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("https://", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("www.", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains('@')
            || System.Text.RegularExpressions.Regex.IsMatch(
                trimmed,
                @"\b(?:\+?\d[\d\s().-]{7,}\d)\b"))
        {
            return false;
        }

        return true;
    }
}

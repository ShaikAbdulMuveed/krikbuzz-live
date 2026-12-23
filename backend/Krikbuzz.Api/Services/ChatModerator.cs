using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Krikbuzz.Api.Services;

public sealed class ChatModerator(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<ChatModerator> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<bool> IsAllowedAsync(string text, CancellationToken cancellationToken)
    {
        var apiKey = configuration["AI:ApiKey"];
        var model = configuration["AI:ModerationModel"];
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(model))
        {
            throw new ChatModerationUnavailableException(
                "AI moderation is not configured. Set AI:ApiKey and AI:ModerationModel.");
        }

        var endpoint = configuration["AI:ChatCompletionsEndpoint"]
            ?? "https://api.groq.com/openai/v1/chat/completions";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            model,
            temperature = 0,
            response_format = new { type = "json_object" },
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = "Moderate the user's cricket chat message. Block harassment, hate, threats, and explicit abuse. Return only JSON: {\"allowed\":true} or {\"allowed\":false}."
                },
                new { role = "user", content = text }
            }
        });

        using var response = await SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("AI moderation provider returned HTTP {StatusCode}.", (int)response.StatusCode);
            throw new ChatModerationUnavailableException("The AI moderation provider rejected the request.");
        }

        try
        {
            using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(
                JsonOptions,
                cancellationToken);
            var content = document?.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new JsonException("Moderation response content was empty.");
            }

            var decision = JsonSerializer.Deserialize<ModerationDecision>(content, JsonOptions);
            return decision?.Allowed
                ?? throw new JsonException("Moderation response did not contain an allowed decision.");
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "AI moderation provider returned an invalid response.");
            throw new ChatModerationUnavailableException("The AI moderation response was invalid.", exception);
        }
        catch (KeyNotFoundException exception)
        {
            logger.LogError(exception, "AI moderation provider response was missing required fields.");
            throw new ChatModerationUnavailableException("The AI moderation response was invalid.", exception);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "AI moderation provider could not be reached.");
            throw new ChatModerationUnavailableException("The AI moderation provider is unavailable.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "AI moderation provider request timed out.");
            throw new ChatModerationUnavailableException("The AI moderation provider timed out.", exception);
        }
    }

    private sealed record ModerationDecision(
        [property: JsonPropertyName("allowed")] bool Allowed);
}

public sealed class ChatModerationUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}

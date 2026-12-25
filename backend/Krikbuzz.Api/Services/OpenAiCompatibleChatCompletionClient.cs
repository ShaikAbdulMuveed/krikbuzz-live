using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Krikbuzz.Api.Services;

public sealed class OpenAiCompatibleChatCompletionClient(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<OpenAiCompatibleChatCompletionClient> logger) : IAiChatCompletionClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> CompleteAsync(
        AiFeature feature,
        string model,
        string systemPrompt,
        string userPrompt,
        bool jsonMode,
        CancellationToken cancellationToken)
    {
        var featureConfiguration = configuration.GetSection($"AI:{feature}");
        var apiKey = GetFeatureValue(featureConfiguration["ApiKey"]) ?? configuration["AI:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiProviderException(
                $"AI:{feature}:ApiKey or AI:ApiKey is not configured.",
                retryable: false);
        }

        if (string.IsNullOrWhiteSpace(model))
        {
            throw new AiProviderException("The AI model is not configured.", retryable: false);
        }

        var endpoint = GetFeatureValue(featureConfiguration["ChatCompletionsEndpoint"])
            ?? configuration["AI:ChatCompletionsEndpoint"]
            ?? "https://api.groq.com/openai/v1/chat/completions";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri)
            || endpointUri.Scheme is not ("http" or "https"))
        {
            throw new AiProviderException("The AI chat-completions endpoint is invalid.", retryable: false);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpointUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var messages = feature == AiFeature.Moderation
            ? new object[]
            {
                new
                {
                    role = "user",
                    content = $"{systemPrompt}\n\nMessage:\n{userPrompt}"
                }
            }
            : new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            };
        var payload = new Dictionary<string, object>
        {
            ["model"] = model,
            ["temperature"] = 0,
            ["messages"] = messages
        };
        if (jsonMode)
        {
            if (model.StartsWith("@cf/ibm-granite/", StringComparison.OrdinalIgnoreCase)
                && feature == AiFeature.Commentary)
            {
                payload["response_format"] = new
                {
                    type = "json_schema",
                    json_schema = new
                    {
                        name = "commentary_batch",
                        schema = new
                        {
                            type = "object",
                            properties = new
                            {
                                commentary = new
                                {
                                    type = "array",
                                    items = new { type = "string" }
                                }
                            },
                            required = new[] { "commentary" },
                            additionalProperties = false
                        }
                    }
                };
            }
            else
            {
                payload["response_format"] = new { type = "json_object" };
            }
        }

        request.Content = JsonContent.Create(payload);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new AiProviderException("The AI provider could not be reached.", retryable: true, exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiProviderException("The AI provider request timed out.", retryable: true, exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                logger.LogError(
                    "AI provider returned HTTP {StatusCode}.",
                    (int)response.StatusCode);
                var retryable = (int)response.StatusCode == 429 || (int)response.StatusCode >= 500;
                throw new AiProviderException(
                    $"The AI provider returned HTTP {(int)response.StatusCode}.",
                    retryable);
            }

            try
            {
                using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(
                    JsonOptions,
                    cancellationToken);
                if (document is null
                    || document.RootElement.ValueKind != JsonValueKind.Object
                    || !document.RootElement.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0
                    || choices[0].ValueKind != JsonValueKind.Object
                    || !choices[0].TryGetProperty("message", out var message)
                    || message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("content", out var contentElement)
                    || contentElement.ValueKind != JsonValueKind.String)
                {
                    throw new JsonException("The AI provider response did not contain a completion.");
                }

                var content = contentElement.GetString();
                if (string.IsNullOrWhiteSpace(content))
                {
                    throw new JsonException("The AI provider returned empty content.");
                }

                return content.Trim();
            }
            catch (JsonException exception)
            {
                throw new AiProviderException(
                    "The AI provider returned an invalid response.",
                    retryable: false,
                    exception);
            }
        }
    }

    private static string? GetFeatureValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}

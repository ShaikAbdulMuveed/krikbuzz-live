using System.Net.Http.Json;
using System.Text.Json;

namespace Krikbuzz.Api.Services;

public sealed class GeminiAudioTranscriber(
    HttpClient httpClient,
    IConfiguration configuration) : IAudioTranscriber
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<string> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken)
    {
        if (contentType is not ("audio/webm" or "audio/ogg" or "audio/mp4" or "audio/wav" or "audio/mpeg"))
        {
            throw new AiProviderException(
                "Unsupported voice audio format.",
                retryable: false);
        }

        var apiKey = configuration["AI:Ask:ApiKey"] ?? configuration["AI:ApiKey"];
        var model = configuration["AI:TranscriptionModel"]
            ?? configuration["AI:AskModel"];
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(model))
        {
            throw new AiProviderException(
                "Voice transcription is not configured.",
                retryable: false);
        }

        using var buffer = new MemoryStream();
        await audio.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length is 0 or > 10 * 1024 * 1024)
        {
            throw new AiProviderException(
                "Voice recording is empty or too large.",
                retryable: false);
        }

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new
                        {
                            inlineData = new
                            {
                                mimeType = contentType,
                                data = Convert.ToBase64String(buffer.ToArray())
                            }
                        },
                        new
                        {
                            text = "Transcribe this cricket question exactly. Return only the spoken question as plain text. Do not answer it."
                        }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0
            }
        };
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("x-goog-api-key", apiKey);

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
            throw new AiProviderException(
                "The voice transcription service could not be reached.",
                retryable: true,
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var statusCode = (int)response.StatusCode;
                throw new AiProviderException(
                    statusCode == 429
                        ? "Voice transcription quota is temporarily exhausted. Try again later or type your question."
                        : $"The voice provider returned HTTP {statusCode}.",
                    retryable: statusCode == 429 || statusCode >= 500);
            }

            try
            {
                using var document = await response.Content.ReadFromJsonAsync<JsonDocument>(
                    JsonOptions,
                    cancellationToken);
                var text = ParseTranscript(document);
                if (string.IsNullOrWhiteSpace(text))
                {
                    throw new AiProviderException(
                        "No speech was detected in the recording.",
                        retryable: false);
                }
                return text.Trim();
            }
            catch (JsonException exception)
            {
                throw new AiProviderException(
                    "The voice provider returned an invalid response.",
                    retryable: false,
                    exception);
            }
        }
    }

    internal static string? ParseTranscript(JsonDocument? document)
    {
        if (document is null
            || !document.RootElement.TryGetProperty("candidates", out var candidates)
            || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0)
        {
            return null;
        }

        return candidates[0]
            .GetProperty("content")
            .GetProperty("parts")
            .EnumerateArray()
            .Select(part => part.TryGetProperty("text", out var text) ? text.GetString() : null)
            .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
    }
}

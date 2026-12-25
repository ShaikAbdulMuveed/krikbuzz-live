using System.Net.Http.Headers;
using System.Text.Json;

namespace Krikbuzz.Api.Services;

public sealed class CloudflareAudioTranscriber(
    HttpClient httpClient,
    IConfiguration configuration) : IAudioTranscriber
{
    public async Task<string> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken)
    {
        var accountId = configuration["Voice:CloudflareAccountId"];
        var apiToken = configuration["Voice:ApiKey"];
        var normalizedContentType = NormalizeContentType(contentType);
        if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(apiToken))
        {
            throw new AiProviderException(
                "Cloudflare voice account or token is not configured.",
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

        var endpoint = $"https://api.cloudflare.com/client/v4/accounts/{Uri.EscapeDataString(accountId)}/ai/run/@cf/openai/whisper";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new ByteArrayContent(buffer.ToArray())
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(normalizedContentType);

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
                "The Cloudflare voice service could not be reached.",
                retryable: true,
                exception);
        }

        using (response)
        {
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                throw new AiProviderException(
                    status == 429
                        ? "Cloudflare voice quota is temporarily exhausted. Try again later or type your question."
                        : $"The Cloudflare voice provider returned HTTP {status}.",
                    retryable: status == 429 || status >= 500);
            }

            try
            {
                using var document = JsonDocument.Parse(content);
                var result = document.RootElement.GetProperty("result");
                var text = result.TryGetProperty("text", out var textElement)
                    ? textElement.GetString()
                    : null;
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
                    "The Cloudflare voice provider returned an invalid response.",
                    retryable: false,
                    exception);
            }

        }
    }

    internal static string NormalizeContentType(string contentType)
    {
        var normalized = contentType.Split(';', 2)[0].Trim().ToLowerInvariant();
        return normalized switch
        {
            "audio/webm" or "audio/ogg" or "audio/mp4" or "audio/wav" or "audio/mpeg"
                or "audio/x-wav" => normalized == "audio/x-wav" ? "audio/wav" : normalized,
            _ => normalized
        };
    }
}

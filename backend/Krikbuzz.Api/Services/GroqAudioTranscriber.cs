using System.Net.Http.Headers;
using System.Text.Json;

namespace Krikbuzz.Api.Services;

public sealed class GroqAudioTranscriber(
    HttpClient httpClient,
    IConfiguration configuration) : IAudioTranscriber
{
    public async Task<string> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken)
    {
        var apiKey = configuration["Voice:ApiKey"];
        var model = configuration["Voice:Model"] ?? "whisper-large-v3-turbo";
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiProviderException(
                "Voice transcription is not configured.",
                retryable: false);
        }

        if (contentType is not ("audio/webm" or "audio/ogg" or "audio/mp4" or "audio/wav" or "audio/mpeg"))
        {
            throw new AiProviderException(
                "Unsupported voice audio format.",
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

        buffer.Position = 0;
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.groq.com/openai/v1/audio/transcriptions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(buffer);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", ExtensionFor(contentType));
        form.Add(new StringContent(model), "model");
        form.Add(new StringContent("en"), "language");
        form.Add(new StringContent("json"), "response_format");
        request.Content = form;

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
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                throw new AiProviderException(
                    status == 429
                        ? "Voice transcription quota is temporarily exhausted. Try again later or type your question."
                        : $"The voice provider returned HTTP {status}.",
                    retryable: status == 429 || status >= 500);
            }

            try
            {
                using var document = JsonDocument.Parse(content);
                var text = document.RootElement.GetProperty("text").GetString();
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

    private static string ExtensionFor(string contentType) => contentType switch
    {
        "audio/ogg" => "question.ogg",
        "audio/mp4" => "question.mp4",
        "audio/wav" => "question.wav",
        "audio/mpeg" => "question.mp3",
        _ => "question.webm"
    };
}

namespace Krikbuzz.Api.Services;

public interface IAudioTranscriber
{
    Task<string> TranscribeAsync(
        Stream audio,
        string contentType,
        CancellationToken cancellationToken);
}

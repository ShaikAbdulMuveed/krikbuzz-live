namespace Krikbuzz.Api.Services;

public interface IAiChatCompletionClient
{
    Task<string> CompleteAsync(
        AiFeature feature,
        string model,
        string systemPrompt,
        string userPrompt,
        bool jsonMode,
        CancellationToken cancellationToken);
}

namespace Krikbuzz.Api.Services;

public interface IAiChatCompletionClient
{
    Task<string> CompleteAsync(
        string model,
        string systemPrompt,
        string userPrompt,
        bool jsonMode,
        CancellationToken cancellationToken);
}

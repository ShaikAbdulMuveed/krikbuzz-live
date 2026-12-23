using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Services;
using Microsoft.Extensions.Configuration;

namespace Krikbuzz.Api.Tests;

public sealed class AiCommentaryGeneratorTests
{
    [Fact]
    public async Task GenerateAsyncUsesDeliveryFieldsAndReturnsOneLine()
    {
        var aiClient = new RecordingAiClient("  Arjun scores two runs.\r\nA boundary was not hit.  ");
        var generator = new AiCommentaryGenerator(aiClient, new ConfigurationBuilder().Build());
        var ball = new BallResponse(
            12,
            1,
            2,
            3,
            "Arjun Mehta",
            2,
            0,
            2,
            null,
            false,
            true,
            null,
            DateTimeOffset.UtcNow);

        var commentary = await generator.GenerateAsync(ball, CancellationToken.None);

        Assert.Equal("Arjun scores two runs. A boundary was not hit.", commentary);
        Assert.Contains("Arjun Mehta", aiClient.UserPrompt);
        Assert.Contains("\"batterRuns\":2", aiClient.UserPrompt);
        Assert.Contains("using only the supplied delivery fields", aiClient.SystemPrompt);
        Assert.False(aiClient.JsonMode);
    }

    private sealed class RecordingAiClient(string completion) : IAiChatCompletionClient
    {
        public string SystemPrompt { get; private set; } = string.Empty;

        public string UserPrompt { get; private set; } = string.Empty;

        public bool JsonMode { get; private set; }

        public Task<string> CompleteAsync(
            string model,
            string systemPrompt,
            string userPrompt,
            bool jsonMode,
            CancellationToken cancellationToken)
        {
            SystemPrompt = systemPrompt;
            UserPrompt = userPrompt;
            JsonMode = jsonMode;
            return Task.FromResult(completion);
        }
    }
}

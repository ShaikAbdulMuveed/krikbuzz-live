using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Services;
using Microsoft.Extensions.Configuration;

namespace Krikbuzz.Api.Tests;

public sealed class AiCommentaryGeneratorTests
{
    [Fact]
    public async Task GenerateBatchAsyncReturnsOneLinePerDeliveryInOrder()
    {
        var aiClient = new RecordingAiClient(
            """{"commentary":["Arjun scores two runs.","A single to Rohan."]}""");
        var generator = new AiCommentaryGenerator(aiClient, new ConfigurationBuilder().Build());
        var balls = new[]
        {
            CreateBall(12, "Arjun Mehta", batterRuns: 2, totalRuns: 2),
            CreateBall(13, "Rohan Verma", batterRuns: 0, totalRuns: 1)
        };

        var commentary = await generator.GenerateBatchAsync(balls, CancellationToken.None);

        Assert.Equal(new[] { "Arjun scores two runs.", "A single to Rohan." }, commentary);
        Assert.Contains("\"seq\":12", aiClient.UserPrompt);
        Assert.Contains("\"batterRuns\":2", aiClient.UserPrompt);
        Assert.Contains("one concise line per delivery", aiClient.SystemPrompt);
        Assert.True(aiClient.JsonMode);
        Assert.Equal(AiFeature.Commentary, aiClient.Feature);
    }

    [Fact]
    public async Task GenerateBatchAsyncRejectsWrongCommentaryCount()
    {
        var aiClient = new RecordingAiClient("""{"commentary":["Only one line."]}""");
        var generator = new AiCommentaryGenerator(aiClient, new ConfigurationBuilder().Build());
        var balls = new[]
        {
            CreateBall(12, "Arjun Mehta", batterRuns: 2, totalRuns: 2),
            CreateBall(13, "Rohan Verma", batterRuns: 0, totalRuns: 1)
        };

        var exception = await Assert.ThrowsAsync<AiProviderException>(
            () => generator.GenerateBatchAsync(balls, CancellationToken.None));

        Assert.False(exception.Retryable);
    }

    private static BallResponse CreateBall(
        int seq,
        string batterName,
        int batterRuns,
        int totalRuns) =>
        new(
            seq,
            1,
            2,
            seq - 9,
            batterName,
            batterRuns,
            totalRuns - batterRuns,
            totalRuns,
            null,
            false,
            true,
            null,
            DateTimeOffset.UtcNow,
            BowlerName: "Bowler B");

    private sealed class RecordingAiClient(string completion) : IAiChatCompletionClient
    {
        public string SystemPrompt { get; private set; } = string.Empty;

        public string UserPrompt { get; private set; } = string.Empty;

        public bool JsonMode { get; private set; }

        public AiFeature Feature { get; private set; }

        public Task<string> CompleteAsync(
            AiFeature feature,
            string model,
            string systemPrompt,
            string userPrompt,
            bool jsonMode,
            CancellationToken cancellationToken)
        {
            Feature = feature;
            SystemPrompt = systemPrompt;
            UserPrompt = userPrompt;
            JsonMode = jsonMode;
            return Task.FromResult(completion);
        }
    }
}

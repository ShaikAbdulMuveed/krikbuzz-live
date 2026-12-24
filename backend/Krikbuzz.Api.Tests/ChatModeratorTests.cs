using Krikbuzz.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Krikbuzz.Api.Tests;

public sealed class ChatModeratorTests
{
    [Theory]
    [InlineData("{\"allowed\":true}", true)]
    [InlineData("{\"allowed\":false}", false)]
    public async Task IsAllowedAsyncUsesTheExplicitProviderDecision(string completion, bool expected)
    {
        var moderator = CreateModerator(new StubAiClient(completion));

        var allowed = await moderator.IsAllowedAsync("test message", CancellationToken.None);

        Assert.Equal(expected, allowed);
    }

    [Fact]
    public async Task IsAllowedAsyncFailsClosedOnMalformedProviderOutput()
    {
        var moderator = CreateModerator(new StubAiClient("{}"));

        await Assert.ThrowsAsync<ChatModerationUnavailableException>(() =>
            moderator.IsAllowedAsync("test message", CancellationToken.None));
    }

    private static ChatModerator CreateModerator(IAiChatCompletionClient aiClient)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:ModerationModel"] = "test-model"
            })
            .Build();
        return new ChatModerator(
            aiClient,
            configuration,
            NullLogger<ChatModerator>.Instance);
    }

    private sealed class StubAiClient(string completion) : IAiChatCompletionClient
    {
        public Task<string> CompleteAsync(
            AiFeature feature,
            string model,
            string systemPrompt,
            string userPrompt,
            bool jsonMode,
            CancellationToken cancellationToken) =>
            Task.FromResult(completion);
    }
}

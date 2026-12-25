using Krikbuzz.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Krikbuzz.Api.Tests;

public sealed class ChatModeratorTests
{
    [Theory]
    [InlineData("{\"allowed\":true}", true)]
    [InlineData("{\"allowed\":false}", false)]
    [InlineData("safe", true)]
    [InlineData("unsafe\nS1", false)]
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

    [Fact]
    public async Task ModerateAsyncAllowsAPlainCricketMessageDuringProviderOutage()
    {
        var moderator = CreateModerator(new ThrowingAiClient());

        var result = await moderator.ModerateAsync(
            "What a shot! Great over for the team.",
            CancellationToken.None);

        Assert.True(result.Allowed);
        Assert.Equal(ChatModerationSources.LocalFallback, result.Source);
    }

    [Fact]
    public async Task ModerateAsyncBlocksAInsultEvenWhenAiAllowsIt()
    {
        var moderator = CreateModerator(new StubAiClient("{\"allowed\":true}"));

        var result = await moderator.ModerateAsync(
            "You are an idiot",
            CancellationToken.None);

        Assert.False(result.Allowed);
        Assert.Equal(ChatModerationSources.AiLocalPolicy, result.Source);
    }

    [Theory]
    [InlineData("fuck you")]
    [InlineData("You are an idiot")]
    [InlineData("visit https://spam.example now")]
    [InlineData("call me on 9876543210")]
    public async Task ModerateAsyncBlocksUnsafeTextDuringProviderOutage(string message)
    {
        var moderator = CreateModerator(new ThrowingAiClient());

        var result = await moderator.ModerateAsync(message, CancellationToken.None);

        Assert.False(result.Allowed);
        Assert.Equal(ChatModerationSources.LocalFallback, result.Source);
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

    private sealed class ThrowingAiClient : IAiChatCompletionClient
    {
        public Task<string> CompleteAsync(
            AiFeature feature,
            string model,
            string systemPrompt,
            string userPrompt,
            bool jsonMode,
            CancellationToken cancellationToken) =>
            throw new AiProviderException("Rate limited.", retryable: true);
    }
}

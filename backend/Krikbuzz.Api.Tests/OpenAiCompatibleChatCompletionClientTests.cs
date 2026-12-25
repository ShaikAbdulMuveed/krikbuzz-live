using System.Net;
using System.Text;
using System.Text.Json;
using Krikbuzz.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Krikbuzz.Api.Tests;

public sealed class OpenAiCompatibleChatCompletionClientTests
{
    [Fact]
    public async Task CompleteAsyncReadsCompletionAndRequestsJsonMode()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{\"fact\":\"score\"}"}}]}""");
        var client = CreateClient(handler);

        var completion = await client.CompleteAsync(
            AiFeature.Ask,
            "test-model",
            "Select a fact.",
            "What is the score?",
            jsonMode: true,
            CancellationToken.None);

        Assert.Equal("{\"fact\":\"score\"}", completion);
        using var request = JsonDocument.Parse(handler.RequestBody!);
        Assert.Equal("test-model", request.RootElement.GetProperty("model").GetString());
        Assert.Equal(
            "json_object",
            request.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal("Bearer unit-test-key", handler.Authorization);
    }

    [Fact]
    public async Task CompleteAsyncMarksServerErrorsAsRetryable()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.ServiceUnavailable, "{}"));

        var exception = await Assert.ThrowsAsync<AiProviderException>(() =>
            client.CompleteAsync(
                AiFeature.Ask,
                "test-model",
                "system",
                "user",
                jsonMode: false,
                CancellationToken.None));

        Assert.True(exception.Retryable);
    }

    [Fact]
    public async Task CompleteAsyncRejectsSuccessfulResponsesWithoutCompletionContent()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.OK, """{"choices":[]}"""));

        var exception = await Assert.ThrowsAsync<AiProviderException>(() =>
            client.CompleteAsync(
                AiFeature.Ask,
                "test-model",
                "system",
                "user",
                jsonMode: false,
                CancellationToken.None));

        Assert.False(exception.Retryable);
    }

    [Fact]
    public async Task CompleteAsyncUsesFeatureSpecificProviderWhenConfigured()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{}"}}]}""");
        var client = CreateClient(
            handler,
            new Dictionary<string, string?>
            {
                ["AI:Commentary:ApiKey"] = "commentary-key",
                ["AI:Commentary:ChatCompletionsEndpoint"] =
                    "https://commentary-provider.test/v1/chat/completions"
            });

        await client.CompleteAsync(
            AiFeature.Commentary,
            "commentary-model",
            "system",
            "user",
            jsonMode: true,
            CancellationToken.None);

        Assert.Equal("Bearer commentary-key", handler.Authorization);
        Assert.Equal(
            "https://commentary-provider.test/v1/chat/completions",
            handler.RequestUri?.ToString());
    }

    [Fact]
    public async Task CompleteAsyncFallsBackToSharedKeyWhenFeatureEndpointIsConfigured()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{}"}}]}""");
        var client = CreateClient(
            handler,
            new Dictionary<string, string?>
            {
                ["AI:Commentary:ChatCompletionsEndpoint"] =
                    "https://commentary-provider.test/v1/chat/completions"
            });

        await client.CompleteAsync(
            AiFeature.Commentary,
            "commentary-model",
            "system",
            "user",
            jsonMode: true,
            CancellationToken.None);

        Assert.Equal("Bearer unit-test-key", handler.Authorization);
        Assert.Equal(
            "https://commentary-provider.test/v1/chat/completions",
            handler.RequestUri?.ToString());
    }

    [Fact]
    public async Task CompleteAsyncUsesSingleUserMessageForModeration()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"safe"}}]}""");
        var client = CreateClient(handler);

        await client.CompleteAsync(
            AiFeature.Moderation,
            "llama-guard",
            "Moderate this message.",
            "Great shot!",
            jsonMode: false,
            CancellationToken.None);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        var messages = request.RootElement.GetProperty("messages");
        Assert.Equal(1, messages.GetArrayLength());
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
        Assert.Contains("Moderate this message.", messages[0].GetProperty("content").GetString());
    }

    [Fact]
    public async Task CompleteAsyncUsesCommentarySchemaForCloudflareGranite()
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{\"commentary\":[\"line\"]}"}}]}""");
        var client = CreateClient(handler);

        await client.CompleteAsync(
            AiFeature.Commentary,
            "@cf/ibm-granite/granite-4.0-h-micro",
            "system",
            "user",
            jsonMode: true,
            CancellationToken.None);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        var responseFormat = request.RootElement.GetProperty("response_format");
        Assert.Equal("json_schema", responseFormat.GetProperty("type").GetString());
        Assert.Equal(
            "commentary_batch",
            responseFormat.GetProperty("json_schema").GetProperty("name").GetString());
    }

    private static OpenAiCompatibleChatCompletionClient CreateClient(
        StubHandler handler,
        Dictionary<string, string?>? additionalConfiguration = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["AI:ApiKey"] = "unit-test-key",
            ["AI:ChatCompletionsEndpoint"] = "https://provider.test/v1/chat/completions"
        };
        if (additionalConfiguration is not null)
        {
            foreach (var setting in additionalConfiguration)
            {
                values[setting.Key] = setting.Value;
            }
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
        return new OpenAiCompatibleChatCompletionClient(
            new HttpClient(handler),
            configuration,
            NullLogger<OpenAiCompatibleChatCompletionClient>.Instance);
    }

    private sealed class StubHandler(HttpStatusCode statusCode, string responseBody) : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        public string? Authorization { get; private set; }

        public Uri? RequestUri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            RequestUri = request.RequestUri;
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}

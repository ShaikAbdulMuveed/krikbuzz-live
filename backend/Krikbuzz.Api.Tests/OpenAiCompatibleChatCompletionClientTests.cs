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
                "test-model",
                "system",
                "user",
                jsonMode: false,
                CancellationToken.None));

        Assert.False(exception.Retryable);
    }

    private static OpenAiCompatibleChatCompletionClient CreateClient(StubHandler handler)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AI:ApiKey"] = "unit-test-key",
                ["AI:ChatCompletionsEndpoint"] = "https://provider.test/v1/chat/completions"
            })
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

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}

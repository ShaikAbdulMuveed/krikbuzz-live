using System.Text.Json;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class GeminiAudioTranscriberTests
{
    [Fact]
    public void ParseTranscriptReadsTheFirstTextPart()
    {
        using var document = JsonDocument.Parse(
            """{"candidates":[{"content":{"parts":[{"text":"Who is the top scorer?"}]}}]}""");

        Assert.Equal(
            "Who is the top scorer?",
            GeminiAudioTranscriber.ParseTranscript(document));
    }

    [Fact]
    public void ParseTranscriptReturnsNullForEmptyCandidates()
    {
        using var document = JsonDocument.Parse("""{"candidates":[]}""");

        Assert.Null(GeminiAudioTranscriber.ParseTranscript(document));
    }
}

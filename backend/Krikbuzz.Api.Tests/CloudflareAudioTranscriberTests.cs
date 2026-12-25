using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class CloudflareAudioTranscriberTests
{
    [Theory]
    [InlineData("audio/webm;codecs=opus", "audio/webm")]
    [InlineData("audio/webm", "audio/webm")]
    [InlineData("audio/mp4; codecs=mp4a.40.2", "audio/mp4")]
    [InlineData("audio/x-wav", "audio/wav")]
    public void NormalizeContentTypeRemovesCodecParameters(string input, string expected)
    {
        Assert.Equal(expected, CloudflareAudioTranscriber.NormalizeContentType(input));
    }
}

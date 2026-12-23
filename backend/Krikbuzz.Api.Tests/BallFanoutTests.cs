using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class BallFanoutTests
{
    [Fact]
    public async Task PublishDeliversOnlyToSubscribersForThatMatch()
    {
        var fanout = new BallFanout();
        using var demoSubscription = fanout.Subscribe("demo");
        using var otherSubscription = fanout.Subscribe("other");
        var ball = new BallResponse(1, 1, 1, 1, 0, 0, 0, null, false, true, null, DateTimeOffset.UtcNow);

        fanout.Publish("demo", ball);

        Assert.True(await demoSubscription.Reader.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.True(demoSubscription.Reader.TryRead(out var received));
        Assert.Equal(BallSocketMessage.From(ball), received);
        Assert.False(otherSubscription.Reader.TryRead(out _));
    }
}

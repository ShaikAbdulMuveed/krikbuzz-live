using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Services;

namespace Krikbuzz.Api.Tests;

public sealed class PushNotificationQueueTests
{
    [Fact]
    public async Task EnqueueAddsOnlyWicketDeliveries()
    {
        var queue = new PushNotificationQueue();

        queue.Enqueue(CreateBall(wicket: false));
        queue.Enqueue(CreateBall(wicket: true));

        var wicket = await queue.Reader.ReadAsync();
        Assert.True(wicket.BatterName == "Dismissed batter");
        Assert.Equal("Akeem Joseph", wicket.BowlerName);
        Assert.Equal("Sri Lanka", wicket.BattingTeam);
        Assert.False(queue.Reader.TryRead(out _));
    }

    private static BallResponse CreateBall(bool wicket) => new(
        7,
        1,
        2,
        1,
        "Dilan Fernando",
        0,
        0,
        0,
        null,
        wicket,
        true,
        null,
        DateTimeOffset.UtcNow,
        "Akeem Joseph",
        0,
        "caught",
        "Dismissed batter",
        false,
        "Sri Lanka",
        "West Indies");
}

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
        var ball = new BallResponse(
            1,
            1,
            1,
            1,
            "Arjun Mehta",
            0,
            0,
            0,
            null,
            false,
            true,
            null,
            DateTimeOffset.UtcNow,
            HomeTeam: "India",
            AwayTeam: "Australia");

        fanout.Publish("demo", ball);

        Assert.True(await demoSubscription.Reader.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.True(demoSubscription.Reader.TryRead(out var received));
        Assert.Equal(BallSocketMessage.From(ball), received);
        Assert.False(otherSubscription.Reader.TryRead(out _));
    }

    [Fact]
    public async Task PublishCommentaryDeliversAnUpdateForTheBall()
    {
        var fanout = new BallFanout();
        using var subscription = fanout.Subscribe("demo");
        var commentary = new CommentarySocketMessage("commentary", 7, "A single from the delivery.");

        fanout.PublishCommentary("demo", commentary);

        Assert.True(await subscription.Reader.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.True(subscription.Reader.TryRead(out var received));
        Assert.Equal(commentary, received);
    }

    [Fact]
    public async Task PublishChatDeletedDeliversTheRemovedMessageId()
    {
        var fanout = new BallFanout();
        using var subscription = fanout.Subscribe("demo");
        var deleted = new ChatDeletedSocketMessage("chat_deleted", Guid.NewGuid());

        fanout.PublishChatDeleted("demo", deleted);

        Assert.True(await subscription.Reader.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.True(subscription.Reader.TryRead(out var received));
        Assert.Equal(deleted, received);
    }

    [Fact]
    public async Task PublishLeaderboardDeliversTheUpdatedStandings()
    {
        var fanout = new BallFanout();
        using var subscription = fanout.Subscribe("demo");
        var leaderboard = new LeaderboardSocketMessage(
            "leaderboard",
            [new LeaderboardEntry(1, Guid.NewGuid(), "Fan", 10, 1)]);

        fanout.PublishLeaderboard("demo", leaderboard);

        Assert.True(await subscription.Reader.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.True(subscription.Reader.TryRead(out var received));
        Assert.Equal(leaderboard, received);
    }

    [Fact]
    public async Task PublishIncludesCompletedOverSummaryOnTheFinalBall()
    {
        var fanout = new BallFanout();
        using var subscription = fanout.Subscribe("demo");
        var ball = new BallResponse(
            6,
            1,
            1,
            6,
            "Arjun Mehta",
            0,
            0,
            0,
            null,
            false,
            true,
            null,
            DateTimeOffset.UtcNow);
        var summary = new OverSummaryResponse(
            1,
            1,
            0,
            0,
            2,
            [
                new OverDeliverySummaryResponse(5, "Arjun Mehta", 0, false, null, true, null),
                new OverDeliverySummaryResponse(6, "Arjun Mehta", 0, false, null, true, null)
            ]);
        var liveDetails = new LiveScorecardDetailsResponse(
            [new BatterFiguresResponse("Arjun Mehta", 6, 6, 1, 0, 100, true)],
            null,
            new LastBoundaryResponse(4, 1, 4, 2));

        fanout.Publish("demo", ball, summary, liveDetails);

        Assert.True(await subscription.Reader.WaitToReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(1)));
        Assert.True(subscription.Reader.TryRead(out var received));
        Assert.Equal(BallSocketMessage.From(ball, summary, liveDetails), received);
    }
}

using System.Collections.Concurrent;
using System.Threading.Channels;
using Krikbuzz.Api.Contracts;

namespace Krikbuzz.Api.Services;

public sealed class BallFanout(RedisRealtimeBus? redisBus = null)
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, Channel<object>>> _subscribers =
        new(StringComparer.Ordinal);

    public BallSubscription Subscribe(string matchId)
    {
        var channel = Channel.CreateUnbounded<object>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
        var subscriberId = Guid.NewGuid();
        var matchSubscribers = _subscribers.GetOrAdd(
            matchId,
            _ => new ConcurrentDictionary<Guid, Channel<object>>());
        matchSubscribers.TryAdd(subscriberId, channel);

        return new BallSubscription(channel.Reader, () =>
        {
            if (matchSubscribers.TryRemove(subscriberId, out var removed))
            {
                removed.Writer.TryComplete();
            }
        });
    }

    public void Publish(
        string matchId,
        BallResponse ball,
        OverSummaryResponse? lastCompletedOver = null,
        LiveScorecardDetailsResponse? liveDetails = null)
    {
        PublishMessage(matchId, BallSocketMessage.From(ball, lastCompletedOver, liveDetails));
    }

    public void PublishChat(string matchId, ChatSocketMessage message)
    {
        PublishMessage(matchId, message);
    }

    public void PublishChatDeleted(string matchId, ChatDeletedSocketMessage message)
    {
        PublishMessage(matchId, message);
    }

    public void PublishCommentary(string matchId, CommentarySocketMessage message)
    {
        PublishMessage(matchId, message);
    }

    public void PublishLeaderboard(string matchId, LeaderboardSocketMessage message)
    {
        PublishMessage(matchId, message);
    }

    public void PublishPulse(string matchId, FanPulseResponse message)
    {
        PublishMessage(matchId, message);
    }

    private void PublishMessage(string matchId, object message)
    {
        PublishLocal(matchId, message);
        if (redisBus is not null)
        {
            _ = redisBus.PublishAsync(matchId, message);
        }
    }

    public void PublishLocal(string matchId, object message)
    {
        if (!_subscribers.TryGetValue(matchId, out var matchSubscribers))
        {
            return;
        }

        foreach (var channel in matchSubscribers.Values)
        {
            channel.Writer.TryWrite(message);
        }
    }
}

public sealed class BallSubscription(ChannelReader<object> reader, Action unsubscribe) : IDisposable
{
    public ChannelReader<object> Reader { get; } = reader;

    public void Dispose() => unsubscribe();
}

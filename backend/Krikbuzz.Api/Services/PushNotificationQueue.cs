using System.Threading.Channels;
using Krikbuzz.Api.Contracts;

namespace Krikbuzz.Api.Services;

public sealed record WicketPushEvent(
    string MatchId,
    int Innings,
    int Over,
    int Ball,
    string BatterName,
    string BowlerName,
    string? DismissalType,
    string BattingTeam);

public sealed class PushNotificationQueue
{
    private readonly Channel<WicketPushEvent> _channel =
        Channel.CreateUnbounded<WicketPushEvent>();

    public ChannelReader<WicketPushEvent> Reader => _channel.Reader;

    public void Enqueue(BallResponse ball)
    {
        if (!ball.Wicket)
        {
            return;
        }
        _channel.Writer.TryWrite(new WicketPushEvent(
            DemoMatchSimulator.MatchId,
            ball.Innings,
            ball.Over,
            ball.Ball,
            ball.DismissedBatterName ?? ball.BatterName,
            ball.BowlerName,
            ball.DismissalType,
            ball.Innings % 2 == 1 ? ball.HomeTeam : ball.AwayTeam));
    }
}

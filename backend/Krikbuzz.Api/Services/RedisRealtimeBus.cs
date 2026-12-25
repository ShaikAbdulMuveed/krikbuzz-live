using System.Text.Json;
using Krikbuzz.Api.Contracts;
using StackExchange.Redis;

namespace Krikbuzz.Api.Services;

public sealed class RedisRealtimeBus(
    IConfiguration configuration,
    ILogger<RedisRealtimeBus> logger) : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string ChannelName = "krikbuzz:realtime";
    private readonly string _origin = Guid.NewGuid().ToString("N");
    private ConnectionMultiplexer? _connection;
    private readonly SemaphoreSlim _connectLock = new(1, 1);

    public bool Enabled => !string.IsNullOrWhiteSpace(
        configuration.GetConnectionString("Redis")
        ?? configuration["Redis:ConnectionString"]);

    public async Task PublishAsync(string matchId, object message)
    {
        if (!Enabled)
        {
            return;
        }
        try
        {
            var subscriber = (await GetConnectionAsync()).GetSubscriber();
            var envelope = new RedisRealtimeEnvelope(
                _origin,
                matchId,
                GetKind(message),
                JsonSerializer.Serialize(message, message.GetType(), JsonOptions));
            await subscriber.PublishAsync(
                RedisChannel.Literal(ChannelName),
                JsonSerializer.Serialize(envelope, JsonOptions));
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Redis publish failed for realtime event in match {MatchId}; local fan-out remains active.",
                matchId);
        }
    }

    public async Task SubscribeAsync(
        Func<string, object, Task> handler,
        CancellationToken cancellationToken)
    {
        var subscriber = (await GetConnectionAsync()).GetSubscriber();
        await subscriber.SubscribeAsync(
            RedisChannel.Literal(ChannelName),
            async (_, value) =>
            {
                try
                {
                    var envelope = JsonSerializer.Deserialize<RedisRealtimeEnvelope>(
                        value.ToString(),
                        JsonOptions);
                    if (envelope is null || envelope.Origin == _origin)
                    {
                        return;
                    }
                    var message = Deserialize(envelope);
                    if (message is not null)
                    {
                        await handler(envelope.MatchId, message);
                    }
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Invalid Redis realtime event was ignored.");
                }
            });
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync();
            _connection.Dispose();
        }
        _connectLock.Dispose();
    }

    private async Task<ConnectionMultiplexer> GetConnectionAsync()
    {
        if (_connection is { IsConnected: true })
        {
            return _connection;
        }
        await _connectLock.WaitAsync();
        try
        {
            if (_connection is { IsConnected: true })
            {
                return _connection;
            }
            var connectionString = configuration.GetConnectionString("Redis")
                ?? configuration["Redis:ConnectionString"]
                ?? throw new InvalidOperationException("Redis connection string is not configured.");
            if (_connection is not null)
            {
                await _connection.CloseAsync();
                _connection.Dispose();
            }
            _connection = await ConnectionMultiplexer.ConnectAsync(connectionString);
            return _connection;
        }
        finally
        {
            _connectLock.Release();
        }
    }

    private static string GetKind(object message) => message switch
    {
        BallSocketMessage => "ball",
        ChatSocketMessage => "chat",
        ChatDeletedSocketMessage => "chat_deleted",
        CommentarySocketMessage => "commentary",
        LeaderboardSocketMessage => "leaderboard",
        FanPulseResponse => "fan_pulse",
        _ => throw new ArgumentOutOfRangeException(nameof(message), message.GetType(), "Unsupported realtime event.")
    };

    private static object? Deserialize(RedisRealtimeEnvelope envelope) =>
        envelope.Kind switch
        {
            "ball" => JsonSerializer.Deserialize<BallSocketMessage>(envelope.Payload, JsonOptions),
            "chat" => JsonSerializer.Deserialize<ChatSocketMessage>(envelope.Payload, JsonOptions),
            "chat_deleted" => JsonSerializer.Deserialize<ChatDeletedSocketMessage>(envelope.Payload, JsonOptions),
            "commentary" => JsonSerializer.Deserialize<CommentarySocketMessage>(envelope.Payload, JsonOptions),
            "leaderboard" => JsonSerializer.Deserialize<LeaderboardSocketMessage>(envelope.Payload, JsonOptions),
            "fan_pulse" => JsonSerializer.Deserialize<FanPulseResponse>(envelope.Payload, JsonOptions),
            _ => null
        };
}

public sealed class RedisRealtimeRelay(
    RedisRealtimeBus bus,
    BallFanout fanout,
    ILogger<RedisRealtimeRelay> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!bus.Enabled)
        {
            logger.LogInformation("Redis realtime scale-out is disabled; using in-process fan-out.");
            return;
        }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                logger.LogInformation("Redis realtime scale-out is enabled.");
                await bus.SubscribeAsync(
                    (matchId, message) =>
                    {
                        fanout.PublishLocal(matchId, message);
                        return Task.CompletedTask;
                    },
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Redis realtime subscription failed; retrying in 15 seconds. Local fan-out remains active.");
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
        }
    }
}

public sealed record RedisRealtimeEnvelope(
    string Origin,
    string MatchId,
    string Kind,
    string Payload);

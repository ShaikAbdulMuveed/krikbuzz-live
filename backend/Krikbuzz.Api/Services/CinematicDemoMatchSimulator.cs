namespace Krikbuzz.Api.Services;

public sealed class CinematicDemoMatchSimulator(
    DemoMatchSimulator simulator,
    ILogger<CinematicDemoMatchSimulator> logger) : BackgroundService
{
    public const string MatchId = "demo-cinematic";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            await simulator.SimulateNextBallAsync(MatchId, stoppingToken);
            var delaySeconds = Random.Shared.Next(15, 26);
            logger.LogDebug(
                "Cinematic match {MatchId} will deliver its next ball in {DelaySeconds} seconds.",
                MatchId,
                delaySeconds);
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
        }
    }
}

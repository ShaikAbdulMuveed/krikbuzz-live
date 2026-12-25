using System.Text.Json;
using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore;
using WebPush;

namespace Krikbuzz.Api.Services;

public sealed class PushNotificationWorker(
    PushNotificationQueue queue,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<PushNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var publicKey = configuration["Push:VapidPublicKey"];
        var privateKey = configuration["Push:VapidPrivateKey"];
        var subject = configuration["Push:Subject"];
        if (string.IsNullOrWhiteSpace(publicKey)
            || string.IsNullOrWhiteSpace(privateKey)
            || string.IsNullOrWhiteSpace(subject))
        {
            logger.LogInformation("Web Push is disabled; VAPID settings are not configured.");
            return;
        }

        var client = new WebPushClient();
        var vapid = new VapidDetails(subject, publicKey, privateKey);
        await foreach (var wicket in queue.Reader.ReadAllAsync(stoppingToken))
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MatchDbContext>();
            var subscriptions = await db.WebPushSubscriptions
                .Where(subscription => subscription.MatchId == wicket.MatchId)
                .ToListAsync(stoppingToken);
            var payload = JsonSerializer.Serialize(new
            {
                title = "Wicket! Krikbuzz Live",
                body = $"{wicket.BatterName} is out · {wicket.BattingTeam} · {wicket.Over}.{wicket.Ball}",
                url = "/#match"
            });

            foreach (var saved in subscriptions)
            {
                try
                {
                    await client.SendNotificationAsync(
                        new PushSubscription(saved.Endpoint, saved.P256dh, saved.Auth),
                        payload,
                        vapid,
                        stoppingToken);
                    logger.LogInformation(
                        "Sent wicket Web Push notification for match {MatchId} to subscription {SubscriptionId}.",
                        wicket.MatchId,
                        saved.Id);
                }
                catch (WebPushException exception) when (
                    exception.StatusCode is System.Net.HttpStatusCode.Gone
                    or System.Net.HttpStatusCode.NotFound)
                {
                    db.WebPushSubscriptions.Remove(saved);
                    logger.LogInformation(
                        "Removed expired Web Push subscription {SubscriptionId}.",
                        saved.Id);
                }
                catch (WebPushException exception)
                {
                    logger.LogError(
                        exception,
                        "Web Push failed for subscription {SubscriptionId} with status {StatusCode}.",
                        saved.Id,
                        exception.StatusCode);
                }
                catch (HttpRequestException exception)
                {
                    logger.LogError(
                        exception,
                        "Web Push transport failed for subscription {SubscriptionId}.",
                        saved.Id);
                }
            }
            await db.SaveChangesAsync(stoppingToken);
        }
    }
}

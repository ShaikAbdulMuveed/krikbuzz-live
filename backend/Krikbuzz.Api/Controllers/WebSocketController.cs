using System.Net.WebSockets;
using System.Text.Json;
using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Data;
using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("ws")]
public sealed class WebSocketController(
    MatchDbContext db,
    BallFanout fanout,
    ILogger<WebSocketController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet]
    public async Task<IActionResult> Connect(
        [FromQuery] string? matchId,
        [FromQuery] int since = 0,
        CancellationToken cancellationToken = default)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            return BadRequest(new ProblemDetails { Title = "A WebSocket connection is required." });
        }

        if (string.IsNullOrWhiteSpace(matchId) || since < 0)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid WebSocket subscription",
                Detail = "Provide a matchId and a since value of zero or greater."
            });
        }

        var matchExists = await db.Matches.AsNoTracking()
            .AnyAsync(match => match.Id == matchId, cancellationToken);
        if (!matchExists)
        {
            return NotFound();
        }

        using var subscription = fanout.Subscribe(matchId);
        using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        using var connectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var connectionToken = connectionCancellation.Token;
        var closeTask = ReceiveUntilClosedAsync(socket, connectionToken);

        try
        {
            var replay = await db.Balls.AsNoTracking()
                .Where(ball => ball.MatchId == matchId && ball.Seq > since)
                .OrderBy(ball => ball.Seq)
                .ToListAsync(connectionToken);
            var replayLiveDetails = replay.Count == 0
                ? null
                : await LoadLiveDetailsAsync(replay[^1], connectionToken);

            var lastSentSeq = since;
            for (var index = 0; index < replay.Count; index++)
            {
                var ball = replay[index];
                var response = BallResponse.From(ball);
                var lastCompletedOver = ball.LegalDelivery && ball.BallInOver == 6
                    ? OverSummaryResponse.From(await db.Balls.AsNoTracking()
                        .Where(delivery =>
                            delivery.MatchId == ball.MatchId
                            && delivery.Innings == ball.Innings
                            && delivery.Over == ball.Over)
                        .ToListAsync(connectionToken))
                    : null;
                if (!await SendMessageAsync(
                    socket,
                    BallSocketMessage.From(
                        response,
                        lastCompletedOver,
                        index == replay.Count - 1 ? replayLiveDetails : null),
                    connectionToken))
                {
                    return new EmptyResult();
                }

                lastSentSeq = response.Seq;
            }

            while (socket.State == WebSocketState.Open && !closeTask.IsCompleted)
            {
                var available = subscription.Reader.WaitToReadAsync(connectionToken).AsTask();
                if (await Task.WhenAny(available, closeTask) == closeTask)
                {
                    await closeTask;
                    break;
                }

                if (!await available)
                {
                    break;
                }

                while (subscription.Reader.TryRead(out var message))
                {
                    if (message is BallSocketMessage ball && ball.Seq <= lastSentSeq)
                    {
                        continue;
                    }

                    if (!await SendMessageAsync(socket, message, connectionToken))
                    {
                        return new EmptyResult();
                    }

                    if (message is BallSocketMessage sentBall)
                    {
                        lastSentSeq = sentBall.Seq;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (connectionToken.IsCancellationRequested)
        {
            logger.LogDebug("WebSocket subscription for match {MatchId} ended.", matchId);
        }
        finally
        {
            connectionCancellation.Cancel();
            if (!closeTask.IsCompleted)
            {
                await closeTask;
            }
        }

        return new EmptyResult();
    }

    private async Task<LiveScorecardDetailsResponse> LoadLiveDetailsAsync(
        BallDelivery latestBall,
        CancellationToken cancellationToken)
    {
        var currentInningsBalls = await db.Balls.AsNoTracking()
            .Where(ball =>
                ball.MatchId == latestBall.MatchId
                && ball.Innings == latestBall.Innings
                && ball.Seq <= latestBall.Seq)
            .OrderBy(ball => ball.Seq)
            .ToListAsync(cancellationToken);
        var runs = currentInningsBalls.Sum(ball => ball.TotalRuns);
        var wickets = currentInningsBalls.Count(ball => ball.Wicket);
        var legalBalls = currentInningsBalls.Count(ball => ball.LegalDelivery);
        int? target = null;
        if (latestBall.Innings % 2 == 0)
        {
            var previousInningsRuns = await db.Balls.AsNoTracking()
                .Where(ball =>
                    ball.MatchId == latestBall.MatchId
                    && ball.Innings == latestBall.Innings - 1)
                .SumAsync(ball => ball.BatterRuns + ball.Extras, cancellationToken);
            target = previousInningsRuns + 1;
        }

        var inningsComplete = CricketInningsRules.IsComplete(
            legalBalls,
            wickets,
            runs,
            target);
        var nextBatters = DemoMatchSimulator.GetNextBatters(
            latestBall,
            latestBall.Innings,
            wickets);

        return LiveScorecardDetailsResponse.From(
            currentInningsBalls,
            nextBatters.Striker,
            nextBatters.NonStriker,
            inningsComplete);
    }

    private async Task<bool> SendMessageAsync(
        WebSocket socket,
        object message,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, message.GetType(), JsonOptions);

        try
        {
            await socket.SendAsync(payload, WebSocketMessageType.Text, true, cancellationToken);
            return true;
        }
        catch (WebSocketException exception)
        {
            logger.LogDebug(exception, "WebSocket client disconnected while receiving match balls.");
            return false;
        }
    }

    private async Task ReceiveUntilClosedAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[1024];

        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    if (socket.State == WebSocketState.CloseReceived)
                    {
                        await socket.CloseOutputAsync(
                            WebSocketCloseStatus.NormalClosure,
                            null,
                            cancellationToken);
                    }

                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (WebSocketException exception)
        {
            logger.LogDebug(exception, "WebSocket client disconnected.");
        }
    }
}

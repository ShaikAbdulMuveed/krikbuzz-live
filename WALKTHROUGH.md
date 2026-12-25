# Krikbuzz Live: Detailed 20-Minute Code Walkthrough

## Purpose

Use this as a speaking guide. It gives you:

- the screen or file to open
- the exact line numbers to point to
- the code meaning
- the reason for the code
- the sentence to say
- likely interviewer questions

Live app: <https://krikbuzz-live-ajc0.onrender.com>

## Important evidence and honesty

Verified:

- 156 backend tests passed
- frontend lint and production build passed
- 50 live WebSocket clients received five balls within one second
- 50 clients were distributed across two backend instances
- the latest two-instance maximum delay was 240 ms
- background Web Push delivery was verified while the page was closed

Do not claim that 100,000 concurrent users were tested or that Render Free is production-grade.

## One-sentence explanation

Memorize:

> Krikbuzz Live stores every delivery in PostgreSQL, sends it through WebSockets, uses Redis to connect multiple backend instances, and runs AI in the background so the live score is never blocked.

## Files to open

Open these tabs in this order:

1. `frontend/src/App.tsx`
2. `backend/Krikbuzz.Api/Services/DemoMatchSimulator.cs`
3. `backend/Krikbuzz.Api/Controllers/WebSocketController.cs`
4. `backend/Krikbuzz.Api/Services/RedisRealtimeBus.cs`
5. `backend/Krikbuzz.Api/Services/AskMatchService.cs`
6. `backend/Krikbuzz.Api/Services/BallCommentaryWorker.cs`
7. `backend/Krikbuzz.Api/Controllers/PredictionsController.cs`
8. `backend/Krikbuzz.Api/Controllers/ChatController.cs`
9. `README.md`
10. `ARCHITECTURE.md`

# 0:00-2:00 — Introduce and show the live UI

Point to:

- score, wickets, legal-ball overs, and run rate
- current batters and bowler
- ball-by-ball feed
- predictions and leaderboard
- fan chat and Ask the match

Say:

> The frontend is React and TypeScript. The API is ASP.NET Core 10. PostgreSQL stores users, deliveries, predictions and chat. Native WebSockets provide live updates. Redis connects backend instances. The simulator creates a ball every 2.8 seconds.

Open `DemoMatchSimulator.cs`, line **15**:

```csharp
private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(2800);
```

Explain:

- 2,800 milliseconds equals 2.8 seconds
- the contract requires at least one ball every three seconds
- Fast and Cinematic do not change this server timing

# 2:00-5:00 — The complete ball flow

## Save first, publish second

Open `DemoMatchSimulator.cs`, lines **130-131**:

```csharp
db.Balls.Add(ball);
await db.SaveChangesAsync(cancellationToken);
```

Explain:

- `db.Balls.Add(ball)` adds the delivery to the EF Core database context
- `SaveChangesAsync()` writes it to PostgreSQL
- `await` means publication waits until the database write succeeds

Point to line **164**:

```csharp
fanout.Publish(MatchId, response, lastCompletedOver, liveDetails);
```

Say:

> Save comes before publish. Every fan receives a durable delivery that reconnect logic can read later.

## The client remembers the sequence

Open `frontend/src/App.tsx`, line **695**:

```typescript
const lastSeqRef = useRef(0)
```

- the `ref` stores the latest received sequence
- it is not displayed directly
- it survives normal re-renders

Point to lines **941-943**:

```typescript
setConnection(lastSeqRef.current === 0 ? 'connecting' : 'reconnecting')
const url = `${WS_BASE}/ws?matchId=${encodeURIComponent(matchId)}&since=${lastSeqRef.current}`
socket = new WebSocket(url)
```

Explain:

- first connection has `since=0`
- reconnect sends the last sequence
- the query means “send every ball after this number”

Point to line **960**:

```typescript
lastSeqRef.current = Math.max(lastSeqRef.current, message.seq)
```

Explain `Math.max`:

> The browser never moves its saved sequence backward, even if an older or duplicate message arrives.

# 5:00-9:00 — Reconnect and replay

Open `WebSocketController.cs`.

## Step 1: subscribe before reading history

Line **48**:

```csharp
using var subscription = fanout.Subscribe(matchId);
```

Explain:

- each client gets an in-memory live channel
- the server subscribes before querying history
- this closes the replay/live race

Say:

> If a ball arrives while PostgreSQL history is loading, it waits in this subscription queue. It cannot disappear.

## Step 2: load missed balls

Lines **56-59**:

```csharp
var replay = await db.Balls.AsNoTracking()
    .Where(ball => ball.MatchId == matchId && ball.Seq > since)
    .OrderBy(ball => ball.Seq)
    .ToListAsync(connectionToken);
```

Explain line by line:

- `AsNoTracking`: read-only database query; no updates are needed
- `MatchId == matchId`: only this match
- `Seq > since`: only balls the client missed
- `OrderBy(Seq)`: preserve exact sequence order
- `ToListAsync`: load asynchronously

Example:

> If the client disconnected at sequence 100, the server reads 101, 102, 103 and sends them in order.

## Step 3: remember where replay ended

Line **64**:

```csharp
var lastSentSeq = since;
```

Line **88**:

```csharp
lastSentSeq = response.Seq;
```

Explain:

- `lastSentSeq` starts at the browser's `since`
- it advances after every replay ball is successfully sent

## Step 4: drain queued live events and remove duplicates

Lines **105-119**:

```csharp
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
```

Explain:

- `TryRead` takes the next queued event
- `Seq <= lastSentSeq` means replay already sent this ball
- `continue` skips the duplicate
- `SendMessageAsync` sends the missing event
- `lastSentSeq` advances again

## Exact answer to the reconnect question

Say:

> On reconnect, the browser sends its last sequence. The server subscribes to live delivery first, reads every missed PostgreSQL row in order, sends replay, and then drains the live queue. It skips any queued sequence already sent during replay.

Why not use Redis for replay?

> Redis pub/sub is not the durable history. PostgreSQL is the source of truth, so reconnect reads PostgreSQL.

# 9:00-12:00 — AI commentary that does not block

Open `BallCommentaryWorker.cs`.

## Pending background work

Lines **49-51**:

```csharp
.Where(candidate => candidate.CommentaryStatus == BallCommentaryStatuses.Pending
    && (candidate.CommentaryRetryAfterUtc == null || candidate.CommentaryRetryAfterUtc <= now))
```

Explain:

- only pending commentary jobs are selected
- the retry time prevents immediate repeated provider calls

## Generate the AI batch

Lines **98-101**:

```csharp
commentaries = await generator.GenerateBatchAsync(
    batch.Select(BallResponse.From).ToArray(),
    cancellationToken);
```

Explain:

- AI runs after the live ball has already been published
- `BallResponse.From` contains the stored ball fields
- a completed over is sent as one batch to reduce calls and cost

## Save and publish upgraded commentary

Lines **133-143**:

```csharp
batch[index].Commentary = commentaries[index];
batch[index].CommentaryStatus = BallCommentaryStatuses.Completed;
...
fanout.PublishCommentary(
    ball.MatchId,
    new CommentarySocketMessage("commentary", batch[index].Seq, commentaries[index]));
```

Explain:

- the sentence is attached to the correct sequence
- it is persisted
- a separate `commentary` WebSocket message updates the UI

## Failure behavior

Lines **104-109**:

```csharp
catch (AiProviderException exception)
{
    foreach (var delivery in batch)
    {
        ApplyFailureState(delivery, exception, DateTimeOffset.UtcNow);
    }
```

Explain:

- the score continues
- the ball keeps its factual template
- retryable provider failures are scheduled again
- another player's old AI sentence is not reused

Say:

> AI can fail or be slow without delaying score updates. The ball event is sent first, and AI commentary is an asynchronous upgrade.

# 12:00-15:00 — Grounded Ask

Open `AskMatchService.cs`.

## The AI is restricted

Lines **14-17**:

```csharp
private const string SystemPrompt =
    "You route questions to stored cricket facts. Return only JSON with a single property named fact. " +
    "Choose exactly one of the allowed fact keys only if it directly answers the question. " +
    "Otherwise return {\"fact\":null}. Never create, calculate, or return an answer or any other key.";
```

Explain:

- AI cannot write a free-form final answer
- it can select only one allowed fact key
- it must return JSON

## Build facts from stored data

Lines **38-39**:

```csharp
var facts = MatchFactBuilder.Build(match, balls);
var relevantFacts = AskMatchQuestionRouter.FindRelevantFacts(question, facts);
```

Explain:

- server code builds facts from the stored match
- the router keeps only facts relevant to this question

## Model selects a key

Lines **50-56**:

```csharp
var selection = await aiClient.CompleteAsync(
    AiFeature.Ask,
    model ?? string.Empty,
    systemPrompt,
    $"Question: {question}\nAvailable facts: {JsonSerializer.Serialize(relevantFacts, JsonOptions)}",
    jsonMode: true,
    cancellationToken);
```

Explain:

- the model receives the question and controlled facts
- `jsonMode` requires structured output

## Server returns the actual value

Line **58**:

```csharp
return new AskMatchResponse(AskMatchFactSelector.SelectAnswer(selection, relevantFacts) ?? Refusal);
```

Explain:

> The model might select `topScorer`, but the server looks up the real top-scorer text in `relevantFacts`. The model never supplies the number.

## Provider failure

Line **66**:

```csharp
return new AskMatchResponse(AskMatchFactSelector.SelectFallback(relevantFacts, Refusal));
```

Explain:

- only an unambiguous stored fact is used
- uncertain or unsupported questions receive a refusal

# 15:00-18:00 — Predictions and chat

## Prediction locking

Open `PredictionsController.cs`, line **115**:

```csharp
var match = await db.LockMatchAsync(matchId, cancellationToken);
```

Open `MatchDbContext.cs`, lines **23-26**:

```csharp
public Task<Match?> LockMatchAsync(string matchId, CancellationToken cancellationToken) =>
    Matches.FromSqlInterpolated(
            $"SELECT * FROM \"Matches\" WHERE \"Id\" = {matchId} FOR UPDATE")
        .SingleOrDefaultAsync(cancellationToken);
```

Explain:

- `FOR UPDATE` locks the match row in PostgreSQL
- simulator and prediction use the same lock
- the over cannot start halfway through a prediction transaction

Point to `PredictionsController.cs`, line **132**:

```csharp
if (request.Innings != market.Inns || request.Over != market.LockAtOver)
```

Explain:

- the browser's target is checked against the authoritative server target
- a stale request is rejected

Point to lines **153-159**:

```csharp
var alreadyPredicted = await db.Predictions.AnyAsync(prediction =>
    prediction.MatchId == matchId
    && prediction.UserId == userId
    && prediction.Market == marketId
    && prediction.Innings == request.Innings
    && prediction.Over == request.Over, cancellationToken);
```

Then show `MatchDbContext.cs`, lines **93-100**:

```csharp
entity.HasIndex(prediction => new
{
    prediction.MatchId,
    prediction.UserId,
    prediction.Market,
    prediction.Innings,
    prediction.Over
}).IsUnique();
```

Explain:

- application code checks first
- the unique index is the final database protection
- two simultaneous requests cannot create duplicate predictions

## Chat rate limit

Open `ChatController.cs`, line **67**:

```csharp
[EnableRateLimiting("chat")]
```

Open `Program.cs`, lines **101-102**:

```csharp
PermitLimit = 5,
Window = TimeSpan.FromSeconds(10),
```

Explain:

- each user can send five messages per ten seconds
- the sixth is HTTP 429

## Chat moderation and storage

Point to line **108**:

```csharp
decision = await moderator.ModerateAsync(text, cancellationToken);
```

Point to line **122**:

```csharp
return UnprocessableEntity(...)
```

Explain:

- blocked abuse returns HTTP 422
- that matches the required contract

Point to lines **150-153**:

```csharp
await db.SaveChangesAsync(cancellationToken);

fanout.PublishChat(matchId, ChatSocketMessage.From(response));
```

Say:

> The message is stored first and broadcast second. A later page reload reads it from PostgreSQL.

# 18:00-19:30 — Redis and 100,000 fans

Open `RedisRealtimeBus.cs`.

## Publish live event

Lines **30-37**:

```csharp
var envelope = new RedisRealtimeEnvelope(
    _origin,
    matchId,
    GetKind(message),
    JsonSerializer.Serialize(message, message.GetType(), JsonOptions));
await subscriber.PublishAsync(
    RedisChannel.Literal(ChannelName),
    JsonSerializer.Serialize(envelope, JsonOptions));
```

Explain:

- `_origin` identifies this backend process
- `MatchId` identifies the match
- `GetKind` says ball, chat, commentary, leaderboard, or pulse
- `Payload` is the JSON event

## Prevent duplicate echo

Lines **59-63**:

```csharp
var envelope = JsonSerializer.Deserialize<RedisRealtimeEnvelope>(
    value.ToString(),
    JsonOptions);
if (envelope is null || envelope.Origin == _origin)
{
    return;
}
```

Explain:

> The publishing instance already sent the event to its local clients. Redis also returns that event on the channel, so the origin check prevents sending it twice.

## Deliver in the second instance

Lines **160-166**:

```csharp
logger.LogInformation("Redis realtime scale-out is enabled.");
await bus.SubscribeAsync(
    (matchId, message) =>
    {
        fanout.PublishLocal(matchId, message);
        return Task.CompletedTask;
    },
```

Explain:

- Redis reaches another backend process
- that process sends the event only to its own local WebSockets

## Verified result

Say:

> We tested 50 clients across the primary and follower services. All received the same five consecutive sequences. The final measured maximum was 240 milliseconds.

## What breaks first at 100,000?

Answer:

> The first bottleneck is open WebSocket connections: process memory, file descriptors, CPU, and outbound bandwidth. It is not the 2.8-second database write.

Then give the scaling plan:

1. multiple WebSocket backend instances behind a load balancer
2. connection limit per instance
3. monitor memory and outbound network
4. Redis channel per match or shard
5. bounded replay so reconnect never downloads unlimited history
6. dedicated connection gateway at very large scale

Be honest:

> The two-instance path is implemented and tested. One hundred thousand concurrent connections were not tested.

# 19:30-20:00 — Bonus and close

## Push notification

Open `PushNotificationWorker.cs`, line **47**:

```csharp
await client.SendNotificationAsync(...)
```

Explain:

- subscriptions are persisted
- the simulator queues only wickets
- the worker sends asynchronously through VAPID
- expired subscriptions are removed on 404 or 410

## Authentication

Open `Program.cs`, lines **121-134**:

- JWT token signature, issuer, audience, and lifetime are validated
- the server controls the role claim
- the browser cannot make itself admin

## Final closing

Say:

> The important engineering decisions are: persist before publish, sequence every ball, subscribe before reconnect replay, keep AI outside the critical score path, let the server return grounded facts, enforce prediction uniqueness in PostgreSQL, and use Redis only for cross-instance live fan-out.

End with evidence:

- 156 backend tests
- frontend lint and build
- 50-client live WebSocket test
- 50-client two-instance Redis test
- verified background Web Push
- live API health is OK

# Likely evaluator questions

## “Why subscribe before replay?”

> To prevent a ball arriving during the history query from being missed.

## “Why sequence numbers?”

> They identify every delivery, allow ordered replay, let clients resume after network loss, and allow duplicate suppression.

## “Why PostgreSQL and Redis?”

> PostgreSQL stores durable truth and supports replay. Redis carries temporary live events between instances.

## “How is AI commentary non-blocking?”

> A factual template is sent with the ball immediately. The AI worker upgrades completed-over commentary later.

## “How does Ask avoid hallucination?”

> The model selects an allowed key. The API validates it and returns the server's stored value, not model-generated statistics.

## “How are duplicate predictions prevented?”

> The server locks the match row, rechecks the active over, checks existing rows, and relies on a unique database index.

## “How are roles protected?”

> Roles come from validated JWT claims issued by the server. Controllers use server-side authorization attributes.

# Rehearsal checklist

Practice these short sentences:

1. “Persist before publish.”
2. “Client sends `since`.”
3. “Subscribe, replay, skip duplicates, continue live.”
4. “AI is asynchronous.”
5. “Model selects a fact key; server returns the stored value.”
6. “Row lock plus unique index protects predictions.”
7. “Redis carries live events; PostgreSQL carries history.”
8. “At 100,000, long-lived connections are the first bottleneck.”

Point to the line first. Read the key code. Then explain why it exists.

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

# Required pre-recording setup

## Open the application and verify it is warm

Before recording:

1. Open <https://krikbuzz-live-ajc0.onrender.com/api/health>.
2. Confirm it returns:

```json
{"status":"ok"}
```

3. Open the main live URL.
4. Wait until a new ball arrives before starting the recording.
5. Keep the browser at desktop width for the main demo.
6. Have a separate 375 px mobile browser or responsive developer-tools view ready if the evaluator asks about mobile UX.

Why warm the app?

> Render Free can spin down after inactivity. Warming the API prevents the recording from beginning with a cold-start delay.

## The required contract map

Use this table if the evaluator asks “show me every required endpoint.”

| Required behavior | File and line | What it does |
|---|---|---|
| `GET /api/health` | `HealthController.cs:7-18` | Returns `{"status":"ok"}` and a server-time header |
| Signup | `AuthController.cs:22` | Validates email/name, hashes password, creates fan, sends OTP |
| Login | `AuthController.cs:250` | Verifies password and email activation, then returns JWT |
| Matches | `MatchesController.cs:15` | Builds the current score, situation, batters, bowler and over summary |
| Balls after sequence | `MatchesController.cs:83` | Returns every persisted `Seq > since` |
| WebSocket | `WebSocketController.cs:21` | Connects `/ws`, then replay and live delivery |
| Prediction | `PredictionsController.cs:82` | Validates market, target, lock state and uniqueness |
| Leaderboard | `LeaderboardController.cs:14` | Reads scored persisted predictions |
| Chat | `ChatController.cs:65` | Rate-limits, moderates, stores and broadcasts |
| Ask | `AskMatchController.cs:15` | Routes question through grounded stored facts |
| Admin simulate | `MatchesController.cs:148-149` | Requires the server-issued admin role |

## Startup and dependency wiring

Open `backend/Krikbuzz.Api/Program.cs`.

Point to lines **155-163**:

```csharp
await db.Database.MigrateAsync();
if (!await db.Matches.AnyAsync(match => match.Id == DemoMatchSimulator.MatchId))
{
    db.Matches.Add(new Match
    {
        Id = DemoMatchSimulator.MatchId,
```

Explain:

- `MigrateAsync()` applies checked-in EF Core migrations at startup
- the app checks whether match ID `demo` exists
- if it is absent, the app creates it
- this makes a fresh database operational automatically

Point to lines **225-229**:

```csharp
app.UseWebSockets();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
```

Explain the order:

- WebSocket support is enabled
- the JWT is authenticated
- rate limiting is applied
- role authorization is checked
- controller routes are mapped

Say:

> The API, frontend, WebSocket route, authentication, and rate limiter are all one deployable service, but each concern has its own middleware or worker.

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

# Mandatory deep-dive: auth and server roles

Open `AuthController.cs`.

## Signup: validate, hash, assign fan

At line **22**, show the signup endpoint.

Point to the password and role code around lines **128-136**:

```csharp
var user = new AppUser
{
    ...
    Role = UserRoles.Fan,
    CreatedAtUtc = DateTimeOffset.UtcNow
};
user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
```

Explain:

- public signup always assigns `fan`
- signup cannot choose `admin`
- `HashPassword` stores a password hash, not plaintext
- the verifier should not find a user password in the repository or browser

Say:

> The browser sends the password over HTTPS. The server hashes it with ASP.NET's password hasher and stores only the hash.

## Email verification

Point to `AuthController.cs` lines **228-244**:

```csharp
if (!user.EmailVerified)
{
    ...
    user.EmailVerified = true;
    await db.SaveChangesAsync(cancellationToken);
}
```

Explain:

- signup first sends a six-digit OTP
- the account becomes usable after correct code confirmation
- unverified users cannot use prediction, chat, or protected account actions

## Login

Open `AuthController.cs`, line **250**.

Explain:

1. Email or display name identifies the account.
2. `VerifyHashedPassword` checks the password.
3. Unverified users receive HTTP 403.
4. A valid user receives the JWT and public user response.

Say:

> Wrong credentials do not reveal whether an email exists; both missing user and wrong password return an unauthorized login response.

## JWT contents

Open `JwtTokenService.cs`, lines **16-26**:

```csharp
new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
new Claim(JwtRegisteredClaimNames.Email, user.Email),
new Claim(ClaimTypes.Name, user.Name),
new Claim(ClaimTypes.Role, user.Role),
new Claim("email_verified", user.EmailVerified ? "true" : "false"),
```

Explain:

- `sub` is the internal user ID
- email and name identify the account
- role is either `fan` or `admin`
- `email_verified` is explicit
- the token expires after 24 hours and is HMAC-signed

## Admin bootstrap and admin-only simulation

Open `Program.cs`, lines **172-202**.

Explain:

- admin is created only from server deployment secrets
- a public signup never executes this code
- if the configured email already belongs to a fan, startup fails instead of upgrading silently

Show `MatchesController.cs`, lines **148-149**:

```csharp
[Authorize(Roles = UserRoles.Admin)]
[HttpPost("{id}/simulate")]
```

Say:

> This endpoint can be tested with a fan token: authorization rejects it before the simulator method runs.

# Mandatory deep-dive: scorecard correctness

Open `ScorecardResponse.cs`.

Point to lines **14-22**:

```csharp
var legalBalls = inningsBalls.Count(ball => ball.LegalDelivery);
var runs = inningsBalls.Sum(ball => ball.TotalRuns);
var wickets = inningsBalls.Count(ball => ball.Wicket);
var overs = $"{legalBalls / 6}.{legalBalls % 6}";
var runRate = legalBalls == 0
    ? 0
    : Math.Round((decimal)runs * 6 / legalBalls, 2, MidpointRounding.AwayFromZero);
```

Explain:

- wides and no-balls are deliveries but not legal balls
- overs count only `LegalDelivery` rows
- total runs include batter runs and extras
- wickets count stored wicket flags
- `legalBalls / 6` gives completed overs
- `legalBalls % 6` gives balls into the current over
- run rate is `runs x 6 / legalBalls`

Say:

> This is why 7.4 overs means 46 legal balls. It is not based on the number of stored wide/no-ball events.

Open `DemoMatchSimulator.cs`, lines **118-127**:

```csharp
var legalBallsAfterDelivery = (ball.Over - 1) * 6
    + (ball.LegalDelivery ? ball.BallInOver : ball.BallInOver - 1);
...
var inningsComplete = CricketInningsRules.IsComplete(
    legalBallsAfterDelivery,
    wicketsBeforeDelivery + (ball.Wicket ? 1 : 0),
    runsBeforeDelivery + ball.TotalRuns,
    target);
```

Explain:

- the code calculates legal balls before checking innings completion
- an innings can finish at 120 legal balls, 10 wickets, or a completed chase
- these stored values drive the next match state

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

# Complete frontend data flow

## Initial page load

Open `frontend/src/App.tsx`.

Explain the frontend sequence in order:

1. `GET /api/matches` loads the selected match and live scorecard.
2. `GET /api/matches/demo/balls/recent` loads a bounded recent feed.
3. The last sequence initializes `lastSeqRef`.
4. The client opens the WebSocket with that `since`.
5. Reconnect uses the same latest sequence.

Why use recent balls instead of all history?

> The API's main history endpoint remains available for replay, but the UI uses a bounded recent query so the page does not load the full lifetime of the demo match.

## State and failure UX

Explain these visible states:

- loading: “Finding the live match” before initial data
- WebSocket reconnecting: the score remains visible while the client retries
- empty leaderboard/chat: specific empty messages
- API errors: visible inline errors rather than silent success
- disabled controls: prediction/chat unavailable until a verified fan is signed in
- keyboard support: controls are real buttons, links and form fields
- screen readers: labels, status messages, dialog roles, and descriptive delivery labels

Say:

> The UI does not assume the network or API always succeeds. Every important area has loading, empty, disabled, or error behavior.

## Prediction race handling

Open the `submitPrediction` function in `frontend/src/App.tsx`, around line **1465**.

Explain:

1. It refreshes the current markets at click time.
2. If the simulator moved the target, it submits to the newly active target.
3. If the first POST gets HTTP 409, it fetches markets again and retries once only when the target really changed.
4. On success, the UI disables the controls and says “Your call is locked.”

Say:

> The 2.8-second timer creates a real race at an over boundary. The client resolves that race by refreshing the authoritative target before submission and retrying only a genuine target change.

# Full API contract demonstration

If the evaluator asks to see the HTTP contract, explain that `README.md` contains the implemented endpoint list, then show:

```text
GET  /api/health
POST /api/auth/signup
POST /api/auth/login
GET  /api/matches
GET  /api/matches/{id}/balls?since={seq}
GET  /api/matches/{id}/leaderboard
POST /api/matches/{id}/predictions
POST /api/matches/{id}/chat
POST /api/matches/{id}/ask
POST /api/matches/{id}/simulate
WS   /ws?matchId={id}&since={seq}
```

Describe the most important contract:

- health returns exactly `{"status":"ok"}`
- ball history returns `{ "balls": [...] }`
- WebSocket ball events include `type: "ball"` and an integer `seq`
- a prediction payload contains `innings`, `over`, and `bucket`
- Ask returns `{ "answer": "..." }`
- fan cannot access admin-only simulation

Use the live pages:

- `GET /api/health`
- `GET /api/matches`
- `GET /api/matches/demo/balls?since=0`
- `GET /api/matches/demo/leaderboard`
- `GET /api/matches/demo/predictions/markets`

Warning:

> Do not call `?since=0` for very long during the walkthrough because the demo keeps accumulating history. Use a recent sequence from `GET /api/matches`.

# PWA and offline scorecard

Open `frontend/src/main.tsx`, lines **12-16**:

```typescript
if ('serviceWorker' in navigator && import.meta.env.PROD) {
  window.addEventListener('load', () => {
    void navigator.serviceWorker.register('/sw.js')
  })
}
```

Explain:

- service workers are registered only in a production build
- development mode does not install a confusing stale cache

Open `frontend/public/sw.js`.

Point to lines **1-14**:

- install caches the app shell
- activate deletes old cache versions

Point to lines **19-39**:

- match/leaderboard/recent-ball requests use network first
- a successful network response is cached
- offline failure returns the last cached response

Point to lines **43-52**:

- page navigation falls back to the cached shell

Say:

> The PWA does not pretend that live balls continue offline. It shows the latest cached scorecard and delivery snapshot, and reconnects for fresh data when the network returns.

# Voice Ask code path

Open `frontend/src/App.tsx`, lines **1716-1805**.

Explain:

1. `getUserMedia` asks for microphone access.
2. `MediaRecorder` records up to eight seconds.
3. The audio is collected as a `Blob`.
4. A multipart `FormData` field named `audio` is posted.
5. The backend transcribes it.
6. The transcript goes through the same grounded Ask service.
7. The answer can be read aloud with speech synthesis.

Open `AskMatchController.cs`, lines **38-70**.

Show:

```csharp
await using var stream = audio.OpenReadStream();
var question = await transcriber.TranscribeAsync(
    stream,
    audio.ContentType,
    cancellationToken);
var response = await askMatchService.AskAsync(
    matchId,
    question,
    cancellationToken);
```

Say:

> Voice does not bypass the safety rules. Voice is only a different input method. After transcription, it uses the exact same grounded Ask service as typed questions.

Explain fallback:

- supported recording APIs use Cloudflare transcription
- a browser without recorder support can use browser speech recognition
- errors are shown instead of silently submitting an empty question

# Background Web Push full path

Open `frontend/src/App.tsx`, lines **1220-1257**.

Explain:

1. Wait for the service worker.
2. Check for an existing subscription.
3. Request browser notification permission.
4. Fetch the VAPID public key.
5. Subscribe through `pushManager`.
6. Store the endpoint and encryption keys through the authenticated API.

Point to `PushNotificationWorker.cs`, lines **47-64**:

```csharp
await client.SendNotificationAsync(...);
logger.LogInformation(
    "Sent wicket Web Push notification for match {MatchId} to subscription {SubscriptionId}.",
```

Explain:

- this is a server background worker
- the simulator enqueues only persisted wickets
- notification sending does not delay ball transaction or WebSocket fan-out
- expired 404/410 subscriptions are deleted

Open `frontend/public/sw.js`, lines **72-108**:

- `push` displays the notification
- `notificationclick` focuses an existing app window or opens the match

Say:

> Background push is different from the in-page notification. The service worker receives the event while the application tab is closed.

# AI innings summary

Open `InningsSummaryService.cs`, lines **56-113**.

Explain:

1. The service builds three facts from persisted deliveries.
2. It provides those three facts to AI.
3. The AI may rewrite titles and language only.
4. The service validates exactly three results.
5. The factual `text` is replaced from the original server fact list.
6. AI or JSON failure falls back to the three grounded highlights.

Say:

> The summary model cannot add a fourth highlight or invent a stat because the final text comes from the three server-built facts.

# Complete failure and recovery discussion

## If PostgreSQL is temporarily unavailable

- the simulator transaction cannot continue
- no unpersisted ball is published
- once the database returns, the persistent sequence remains authoritative

## If Redis fails

- `RedisRealtimeBus` catches publication failure
- the current instance still delivers locally
- `RedisRealtimeRelay` retries subscription every 15 seconds
- reconnect replay can still use PostgreSQL
- cross-instance live delivery is temporarily degraded, not silently claimed as healthy

## If AI commentary fails

- score delivery is already complete
- factual template remains
- the worker retries retryable failures up to its configured attempt limit

## If moderation fails

- explicit local policy still blocks known abuse
- retryable provider failure may use audited conservative fallback
- unavailable moderation never becomes unrestricted chat

## If WebSocket disconnects

- the UI reconnects using `lastSeqRef`
- PostgreSQL replays missed sequences
- live events arriving during replay are queued and duplicates removed

## If a push subscription expires

- the Web Push provider returns Gone or Not Found
- the backend removes that persisted subscription

# Engineering validation evidence

Open `README.md` and show the Validation log.

Explain each category:

- unit tests cover scorecard, predictions, grounded Ask, commentary, moderation, Redis serialization and push queue
- integration-style checks cover auth, admin authorization, replay ordering and predictions
- frontend validation runs `npm run lint` and `npm run build`
- live WebSocket test connects 50 clients
- two-instance test distributes clients across primary and follower
- live push test uses normal Chrome with the app tab closed

Say:

> Tests do not prove every future failure is impossible. They cover the required behaviors and protect the important code paths from regression.

# Deployment explanation

## Production path

- Docker image builds React and ASP.NET
- the API serves the built frontend from the same origin
- Render provides HTTPS
- PostgreSQL is the persistent database
- Redis is the cross-instance realtime bus
- secrets are Render environment variables, not repository files

## Follower instance

Explain:

- the primary runs simulator, commentary, and push workers
- the follower sets `Runtime__BackgroundProducersEnabled=false`
- the follower still serves API and Redis WebSocket relay
- this prevents duplicate balls or push notifications during the two-instance test

## Main limitations

Be honest:

- Render Free can sleep
- it can have cold-start delay
- the database is free-tier and not a production SLA
- provider AI quotas can throttle
- 100,000 concurrent connections were not tested
- production deployment would use always-on instances and a paid persistent database

# Final complete walkthrough order

When presenting, keep this sequence:

1. live UI
2. simulator and persist-before-publish
3. frontend sequence tracking
4. WebSocket replay and race protection
5. scorecard arithmetic
6. predictions
7. chat moderation and rate limit
8. auth and admin roles
9. asynchronous commentary
10. grounded Ask
11. Redis cross-instance flow
12. 100,000-user answer
13. PWA, voice, push and summaries
14. tests and limitations
15. final summary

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

# Krikbuzz Live: 20-Minute Walkthrough Guide

Use this guide as your speaking script. You do not need to memorize every line. Open the live app first, keep the files below ready, and explain the ideas in your own words.

Live app: <https://krikbuzz-live-ajc0.onrender.com>

## Before you start

Keep these six files open in VS Code:

1. `backend/Krikbuzz.Api/Controllers/WebSocketController.cs`
2. `backend/Krikbuzz.Api/Services/RedisRealtimeBus.cs`
3. `backend/Krikbuzz.Api/Services/AskMatchService.cs`
4. `backend/Krikbuzz.Api/Services/BallCommentaryWorker.cs`
5. `backend/Krikbuzz.Api/Controllers/PredictionsController.cs`
6. `backend/Krikbuzz.Api/Controllers/ChatController.cs`

Also keep:

- `README.md` for validation evidence
- `ARCHITECTURE.md` for the system diagram
- the live Krikbuzz page

Important: say only what is verified. We verified 50 clients and two backend instances. Do not claim that 100,000 concurrent connections were tested.

## The one-line project explanation

Memorize this:

> Krikbuzz Live is a mobile-first cricket match centre where a simulator persists every delivery, PostgreSQL stores the match truth, WebSockets update fans in real time, and AI adds grounded commentary, chat moderation, and match questions.

## Minute-by-minute speaking plan

## 0:00-2:00 — Introduce the problem and stack

Show the live scorecard.

Say:

> I built the full web client and API. The client is React and TypeScript. The backend is ASP.NET Core 10. PostgreSQL stores users, deliveries, predictions, and chat. Native WebSockets provide live updates. Redis connects multiple backend instances. The demo match uses the ID `demo` and produces a delivery every 2.8 seconds.

Show:

- live score
- runs, wickets, legal-ball overs, and run rate
- current batters and bowler
- delivery feed

Simple explanation:

> One ball is stored first. Only after it is safely stored is it sent to fans.

## 2:00-5:00 — Demo the main product

Move through the UI:

1. Let one or two balls update live.
2. Open Predictions and explain next-over and longer-term markets.
3. Show the leaderboard.
4. Show Fan Chat.
5. Open “Ask the match”.
6. Mention PWA, voice Ask, and background wicket push as bonus features.

Say:

> The live score, prediction target, leaderboard, and chat are connected to the real backend. They are not hard-coded UI screens.

If a viewer asks about the “Fast/Cinematic” control:

> Both modes use the same match and the same 2.8-second server feed. The toggle only changes the presentation.

## 5:00-9:00 — Explain reconnect and replay

Open `backend/Krikbuzz.Api/Controllers/WebSocketController.cs`.

Explain the four steps:

1. The browser sends its last seen sequence:
   `/ws?matchId=demo&since=<last sequence>`
2. The server subscribes this fan to the live queue first.
3. The server reads every PostgreSQL ball where `Seq > since`, ordered from oldest to newest.
4. The replay balls are sent, then queued live balls are drained.

Say:

> Subscribing first is important. If a new ball arrives while history is being queried, it waits in the live queue and is not lost.

Then explain duplicate protection:

> The server remembers the last sequence it sent. If a queued live ball has the same or an older sequence than replay, the server skips it.

This is the key answer:

> PostgreSQL is the replay authority. Redis is only for live cross-instance delivery.

Possible follow-up: “What if the network disconnects?”

> The browser reconnects using its last sequence. The API returns every missed persisted ball in order before continuing with live events.

## 9:00-12:00 — Explain commentary without blocking

Open `backend/Krikbuzz.Api/Services/BallCommentaryWorker.cs`.

Explain:

1. The simulator persists the delivery and immediately creates a factual template from its ball data.
2. The WebSocket ball is published without waiting for AI.
3. The background worker processes completed overs.
4. Only validated AI lines replace the templates.
5. If AI fails, the factual template remains and the worker retries safely.

Say:

> AI can be slow or unavailable without delaying the score. That is why commentary is asynchronous.

Important point:

> We do not reuse another player’s old AI sentence. If AI fails, the current ball keeps its own generated template, so the displayed player and outcome remain accurate.

Possible follow-up: “Is every ball given AI commentary?”

> Every ball immediately has grounded commentary. When a completed over is processed successfully, those lines are upgraded to AI-generated commentary. The worker validates the batch before publishing it.

## 12:00-15:00 — Explain grounded “Ask the match”

Open `backend/Krikbuzz.Api/Services/AskMatchService.cs`.

Explain:

1. The server loads only persisted match and ball data.
2. It builds a controlled list of facts, such as top scorer, score, target, wickets, and last delivery.
3. The question is routed to only relevant fact keys.
4. The AI is allowed to return only a key, not a generated answer.
5. The server returns the value already stored in the facts.
6. Unsupported questions receive a refusal.

Say:

> The model chooses which stored fact is relevant. It never supplies the score or invents a number.

Example:

- Question: “Who is the top scorer?”
- The AI may select `topScorer`.
- The server returns the stored top-scorer name and runs.

Possible follow-up: “What if the AI provider is down?”

> A deterministic fallback can still select an unambiguous relevant fact. If there is no supported fact, the app refuses.

## 15:00-18:00 — Explain predictions, locking, and chat

Open `backend/Krikbuzz.Api/Controllers/PredictionsController.cs`.

For predictions, explain:

1. A PostgreSQL row lock serializes prediction submission with the simulator.
2. The API checks the currently available market and target.
3. The target must still be the exact innings and over being submitted.
4. A unique database index allows only one prediction per user, market, innings, and over.
5. Scoring runs when the target completes.

Say:

> A fan cannot predict an over after it has started, and the database prevents duplicate calls even if two requests arrive together.

Open `backend/Krikbuzz.Api/Controllers/ChatController.cs`.

For chat, explain:

1. Fans must be signed in and email-verified.
2. A five-message-per-ten-second server rate limit applies.
3. AI moderation and conservative local rules inspect the message.
4. Blocked abuse returns HTTP 422.
5. Accepted messages are saved before WebSocket broadcast.

## 18:00-19:30 — Explain Redis and 100,000 fans

Open `backend/Krikbuzz.Api/Services/RedisRealtimeBus.cs`.

Say:

> Each backend instance first delivers an event to its own local WebSocket clients. It also publishes that event to Redis. Other backend instances receive it and deliver it to their own clients.

Important details:

- Every instance has an origin ID.
- An instance ignores the Redis event that it published itself.
- This prevents duplicate local delivery.
- Redis does not store the match history; PostgreSQL does.
- Redis is only the live bridge between instances.

Verified result:

> We tested 50 clients across two Render instances: 25 on each. All clients received the same five consecutive balls, and the slowest measured delivery was 240 milliseconds.

If asked “What breaks first at 100,000 fans?”

Give this answer:

> The first limit is the number of long-lived connections and the memory/network capacity of each backend instance, not PostgreSQL writes. At 100,000 fans, use many WebSocket instances behind a load balancer, tune OS socket limits, monitor per-instance memory and outbound bandwidth, shard matches, and keep PostgreSQL replay traffic bounded. Redis pub/sub must also be monitored or split by match/channel. A separate connection gateway and event fan-out tier would be the next step.

Be honest:

> The architecture is ready to scale horizontally, but 100,000 concurrent users were not load-tested in this demo.

## 19:30-20:00 — Close with validation

Say:

> The project meets the required contract and mandatory flows. It also includes Redis scale-out, AI innings summaries, PWA score caching, voice Ask, fan engagement, and verified background wicket push.

List the strongest evidence:

- 156 backend tests passed
- frontend lint and production build passed
- live health, matches, replay, predictions, leaderboard, chat, and Ask checked
- 50 clients passed the under-one-second WebSocket test
- two-instance Redis test passed at 240 ms maximum delivery
- normal Chrome received background wicket push while the app was closed

Finish:

> The main engineering decisions were to persist before publishing, use sequence-based replay, keep AI outside the score delivery path, validate all AI output against stored facts, and use Redis only for live cross-instance fan-out.

## Likely questions and short answers

### Why PostgreSQL?

It provides durable storage, ordered queries, transactions, row locking, foreign keys, and unique constraints needed for scores, predictions, and duplicate prevention.

### Why ASP.NET Core?

It provides strong WebSocket support, JWT role authorization, background workers, Entity Framework, and a clear service/controller structure.

### Why does the WebSocket subscribe before replay?

To close the replay/live race. Balls created during the history query are queued and delivered after replay.

### Why use Redis if PostgreSQL has every ball?

PostgreSQL is the durable history. Redis is a fast temporary live bridge between backend processes. Loading every ball from PostgreSQL for every fan would be inefficient.

### How do you prevent Redis duplicates?

Each process stamps messages with an origin ID and ignores its own Redis message.

### Does AI block a score update?

No. The ball is persisted and published first. AI commentary runs in a separate background worker.

### How do you stop Ask from inventing statistics?

The model receives controlled stored facts and returns only a fact key. The API returns the stored value. Free-form numeric answers from the model are not used.

### How are duplicate predictions stopped?

The match row lock serializes the timing boundary, and a unique database index rejects duplicates.

### Is chat fail-open or fail-closed?

Explicit abuse, threats, links, and contact details are blocked. A conservative local fallback is used only when the configured AI provider is temporarily unavailable.

### What is the main production limitation?

The demo uses Render Free resources. A cold start can delay connections, and the live simulator pauses while the service sleeps. A production deployment would use paid always-on instances and a paid database.

## Your rehearsal checklist

Practice this twice:

1. Explain the app in one sentence.
2. Demonstrate one live ball.
3. Explain reconnect with five words: “subscribe, replay, skip duplicates, continue.”
4. Explain AI grounding with five words: “model selects, server returns fact.”
5. Explain Redis with five words: “local first, publish, relay, subscribe.”
6. Answer the 100,000-fan question honestly.
7. Close by listing the verified tests.

Do not apologize for using AI tools. Explain your architecture confidently and accurately.

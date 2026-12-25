# Architecture

## Current system

```mermaid
flowchart LR
    Browser["React + TypeScript client"] -->|HTTP + bearer JWT| API["ASP.NET Core 10 API"]
    Browser <-->|"/ws?matchId&since"| WS["WebSocket endpoint"]
    API --> DB["PostgreSQL"]
    Simulator["2.8-second T20 demo simulator"] -->|persist then publish| DB
    Simulator --> Fanout["In-process match fan-out"]
    Fanout --> WS
    Fanout --> Redis["Redis realtime bus"]
    Redis -->|"cross-instance event"| Fanout
    API -->|moderation and grounded Q&A| LLM["Feature-routed OpenAI-compatible providers"]
    CommentaryWorker["Background commentary worker"] -->|delivery facts only| LLM
```

The React + TypeScript frontend is connected to the API and native WebSocket feed. Its match page loads a bounded recent-ball window, initializes from the current scorecard and live batter/bowler figures, and applies new sequenced deliveries as they arrive. Snapshots and replay/live ball messages carry the current batters, current-over markers, and last-boundary context. The production deployment has Redis pub/sub enabled while still running one API instance.

## Data model

| Table | Purpose |
|---|---|
| `Matches` | Match identity, current fixture, and live status; the demo match has id `demo`. |
| `Balls` | Persisted deliveries with a per-match increasing `Seq`, the fixture's team names, batter/non-striker/bowler identities, batter runs, extras, completed runs, dismissal details, free-hit state, legal-delivery flag, and commentary job state. |
| `Users` | Normalized unique email, password hash, display name, and server-controlled role (`fan` or `admin`). |
| `Predictions` | One prediction per match/user/innings/over; stores the outcome and points after scoring. |
| `ChatMessages` | Accepted, moderated messages associated with a match and user. |

Migrations are checked into `backend/Krikbuzz.Api/Data/Migrations`.

## Realtime and replay

The simulator writes a ball to PostgreSQL before publishing it to connected clients. A WebSocket subscription is registered before history is queried. The server sends persisted balls after the client’s `since` sequence, then drains queued live events and skips any ball whose sequence was already replayed. This closes the replay/live handoff race for a single API instance.

The standard ball-history endpoint returns every ball after `since` for reconnect replay. The UI uses a separate bounded recent-history endpoint (`/api/matches/{id}/balls/recent?limit=...`) so its initial page load does not grow with the lifetime of the demo match.

The in-process channel provides immediate local delivery. Redis pub/sub carries live events across API instances, with an origin identifier preventing each publishing process from replaying its own event. PostgreSQL remains the replay authority.

Each persisted delivery receives a deterministic, ball-data-only commentary template before its live event is published. The UI labels that source explicitly. After an over completes, a database-backed worker requests one validated AI line per delivery; successful lines replace the templates through separate WebSocket events. If the provider is unavailable or returns invalid output, the factual template remains visible and the worker logs the failure. Commentary is never reused from another player's delivery.

Ask-the-match sends only server-computed match facts to the model. The model selects an allowed fact key; the API formats and returns the stored fact itself, and refuses questions outside the supported facts.

Commentary, Ask, and moderation can each override the shared OpenAI-compatible API key and chat-completions endpoint with `AI:{Feature}:ApiKey` and `AI:{Feature}:ChatCompletionsEndpoint`. Each feature falls back to the shared `AI:ApiKey` and `AI:ChatCompletionsEndpoint` settings, so existing single-provider configurations continue to work.

## Predictions and locking

Prediction writes and simulator deliveries take a PostgreSQL row lock on the match record. A prediction can only target the next not-yet-started over. This serializes the prediction/start boundary, while a unique database index enforces one prediction per user and over. The simulator scores predictions after the sixth legal delivery or when an innings ends early, counting extras toward over runs.

## Authentication and moderation

Passwords are hashed with ASP.NET Core Identity's `PasswordHasher`. Public signup always creates a `fan`; the bootstrap admin is provisioned only from server-side configuration. JWT role claims are validated by ASP.NET Core authorization.

Chat history is read publicly through a bounded endpoint. Posting uses a per-user sliding-window limit in the API process and requires the configured AI moderation provider. If moderation is unavailable, chat fails closed with a service-unavailable response instead of accepting an unmoderated message. Admins can delete messages; a `chat_deleted` WebSocket event removes them from every connected viewer. The rate limiter is process-local and must be replaced or coordinated for multi-instance deployment.

## Current trade-offs and follow-up

- PostgreSQL is the source of truth for users, deliveries, predictions, and chat.
- The simulator uses a 2.8-second interval to stay within the three-second requirement while leaving a more natural pace than the original two-second interval.
- A simulated T20 match has two innings: the second side chases the first innings total plus one and can finish early on reaching that target; otherwise innings end at 10 wickets or 20 completed overs. Completed matches roll into the next fixture without resetting the globally increasing delivery sequence. Fixtures rotate through distinct national sides, with fictional generated rosters.
- The match response and live UI show the current match/innings, first-innings total and target during a chase, runs and balls remaining, required run rate, and a current-run-rate projection. Team names are snapshotted on each delivery so the live fixture can rotate without rewriting history.
- A tied chase is reported as a tie; Super Overs and competition-specific tie-breakers are not simulated.
- Wides and no-balls are illegal deliveries, byes and leg-byes count as legal deliveries, extras contribute to team totals, and strike changes use completed runs. A no-ball grants a free hit; only a run-out can be generated on it. Five fictional bowlers rotate so no bowler exceeds four overs.
- Current bowling figures are derived from persisted deliveries: byes/leg-byes are not charged to the bowler, wides/no-balls are, and run-outs are not credited as bowler wickets.
- Outcomes and player names are generated for the demo, not sourced from real match data. This is not a complete Laws engine: it omits several rare dismissal/fielding cases and some wide/no-ball run-out details.
- Redis pub/sub is live-configured for cross-instance fan-out; a sustained two-instance test is still an operational verification item.
- Moderation, commentary, and Q&A require configured provider models and an API key. Ask and moderation are live-verified; free-provider quota remains a reliability constraint for continuous commentary.
- AI innings summaries and wicket Web Push are implemented. The production Redis path is configured but still needs a sustained two-instance load run before claiming the scale result as verified.

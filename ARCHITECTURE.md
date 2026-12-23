# Architecture

## Current system

```mermaid
flowchart LR
    Browser["React + TypeScript client"] -->|HTTP + bearer JWT| API["ASP.NET Core 10 API"]
    Browser <-->|"/ws?matchId&since"| WS["WebSocket endpoint"]
    API --> DB["PostgreSQL"]
    Simulator["2-second demo simulator"] -->|persist then publish| DB
    Simulator --> Fanout["In-process match fan-out"]
    Fanout --> WS
    API -->|chat moderation request| LLM["Configured OpenAI-compatible provider"]
```

The frontend is scaffolded but not yet integrated with the API. The WebSocket hub and demo simulator currently run in one API process.

## Data model

| Table | Purpose |
|---|---|
| `Matches` | Match identity, teams, and live status; the demo match has id `demo`. |
| `Balls` | Persisted deliveries with a per-match increasing `Seq`, innings/over position, batter runs, extras, wicket, and legal-delivery flag. |
| `Users` | Normalized unique email, password hash, display name, and server-controlled role (`fan` or `admin`). |
| `Predictions` | One prediction per match/user/innings/over; stores the outcome and points after scoring. |
| `ChatMessages` | Accepted, moderated messages associated with a match and user. |

Migrations are checked into `backend/Krikbuzz.Api/Data/Migrations`.

## Realtime and replay

The simulator writes a ball to PostgreSQL before publishing it to connected clients. A WebSocket subscription is registered before history is queried. The server sends persisted balls after the client’s `since` sequence, then drains queued live events and skips any ball whose sequence was already replayed. This closes the replay/live handoff race for a single API instance.

The in-process channel fan-out is intentionally simple for the first version. It does not provide cross-instance delivery; Redis pub/sub is still required to scale the WebSocket hub horizontally.

## Predictions and locking

Prediction writes and simulator deliveries take a PostgreSQL row lock on the match record. A prediction can only target the next not-yet-started over. This serializes the prediction/start boundary, while a unique database index enforces one prediction per user and over. The simulator scores predictions after the sixth legal delivery, counting extras toward over runs.

## Authentication and moderation

Passwords are hashed with ASP.NET Core Identity's `PasswordHasher`. Public signup always creates a `fan`; the bootstrap admin is provisioned only from server-side configuration. JWT role claims are validated by ASP.NET Core authorization.

Chat uses a per-user sliding-window limit in the API process and requires the configured AI moderation provider. If moderation is unavailable, chat fails closed with a service-unavailable response instead of accepting an unmoderated message. The rate limiter is process-local and must be replaced or coordinated for multi-instance deployment.

## Current trade-offs and follow-up

- PostgreSQL is the source of truth for users, deliveries, predictions, and chat.
- The simulator uses a two-second interval to stay within the three-second requirement.
- The current realtime hub is single-instance; Redis pub/sub is a scale-out follow-up.
- AI moderation is implemented behind configuration; AI commentary and data-grounded Q&A remain to be built.
- Runtime and test execution are not yet verified in the current Windows environment because Application Control blocks locally built assemblies.

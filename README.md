# Krikbuzz Live

Krikbuzz Live is a mobile-first cricket match centre being built for the Round 2 Full Stack Developer challenge. The project uses React + TypeScript, ASP.NET Core 10, PostgreSQL, and native WebSockets.

## Current status

| Area | Status |
|---|---|
| API health, signup/login, JWT roles | Implemented; health, auth, and fan/admin authorization verified locally |
| Persistent `demo` match and ball simulator | Implemented; persistent history and admin simulation verified locally |
| Scorecard and sequenced ball history | Implemented; ordering and `since` history verified locally |
| WebSocket ball fan-out and reconnect replay | Implemented; replay-before-live ordering verified locally; 50-client timing test pending |
| Predictions, scoring, leaderboard | Implemented; prediction creation, duplicate rejection, and leaderboard verified locally; live scoring pending |
| Chat persistence, rate limit, AI moderation | Implemented; rate limit and fail-closed behavior verified; provider key required to verify moderation and persistence |
| AI commentary and “Ask the match” | Not implemented yet |
| Finished responsive product UI | Not implemented yet; frontend is currently the Vite starter |
| Redis, PWA, notifications | Not implemented |

This is an in-progress project, not a production-ready deployment. Do not use real personal data or production credentials.

## Requirements

- .NET 10 SDK
- Node.js 20.19+ and npm
- PostgreSQL 18 (or a compatible supported PostgreSQL release)
- An OpenAI-compatible chat-completions provider and API key for chat moderation

## Local setup

Create a PostgreSQL database named `krikbuzz_live`, then configure secrets with .NET user-secrets (values belong only in your local secret store):

```powershell
dotnet user-secrets init --project .\backend\Krikbuzz.Api
dotnet user-secrets set "ConnectionStrings:Krikbuzz" "Host=localhost;Port=5432;Database=krikbuzz_live;Username=postgres;Password=<local-password>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "Jwt:Secret" "<random-secret-at-least-32-bytes>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "BootstrapAdmin:Email" "<local-admin-email>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "BootstrapAdmin:Password" "<strong-local-admin-password>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "AI:ApiKey" "<provider-api-key>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "AI:ModerationModel" "<provider-model-id>" --project .\backend\Krikbuzz.Api
```

The API applies EF Core migrations and seeds the `demo` match on startup. Start it with:

```powershell
dotnet run --project .\backend\Krikbuzz.Api --launch-profile http
```

Start the frontend in a second terminal:

```powershell
npm --prefix .\frontend ci
npm --prefix .\frontend run dev
```

The frontend is not yet connected to the API. `.env.example` lists deployment configuration keys; replace placeholders through your local secret store or deployment platform, and never commit a populated `.env` file.

## API contract implemented so far

- `GET /api/health`
- `POST /api/auth/signup`
- `POST /api/auth/login`
- `GET /api/matches`
- `GET /api/matches/{id}/balls?since=<seq>`
- `GET /api/matches/{id}/leaderboard`
- `POST /api/matches/{id}/predictions`
- `POST /api/matches/{id}/chat`
- `POST /api/matches/{id}/simulate` (admin role required)
- WebSocket `/ws?matchId=<id>&since=<seq>`

The API test project contains focused scorecard, prediction-scoring, and fan-out tests.

## Test logins

- **Fan:** sign up through `POST /api/auth/signup`; public signup always assigns the `fan` role.
- **Local admin:** configured through `BootstrapAdmin:Email` and `BootstrapAdmin:Password` user-secrets. No password is stored in this repository.
- **Live demo credentials:** not configured yet; add dedicated demo accounts before publishing a live link.

## Validation log

- `dotnet test .\KrikbuzzLive.sln` — passed (13 tests).
- Local API integration checks — passed for health, signup/login, fan/admin authorization, sequenced history, admin simulation, prediction creation/duplicate rejection, leaderboard, and WebSocket replay-before-live ordering.
- Chat checks — the configured 5-per-10-second limit returned HTTP 429 on the sixth request; without an AI provider key, moderation correctly fails closed with HTTP 503.
- `dotnet build .\KrikbuzzLive.sln` and `npm --prefix .\frontend run build` — passed.

## AI usage log

- Copilot assisted with project scaffolding and implementation.
- The chat-moderation adapter uses an OpenAI-compatible chat-completions API configured through secrets. No provider key is committed.
- Per-ball AI commentary and grounded match Q&A are not implemented yet.

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the current model, realtime flow, and design trade-offs.

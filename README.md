# Krikbuzz Live

Krikbuzz Live is a mobile-first cricket match centre being built for the Round 2 Full Stack Developer challenge. The project uses React + TypeScript, ASP.NET Core 10, PostgreSQL, and native WebSockets.

## Current status

| Area | Status |
|---|---|
| API health, signup/login, JWT roles | Implemented; runtime verification pending |
| Persistent `demo` match and ball simulator | Implemented; runtime verification pending |
| Scorecard and sequenced ball history | Implemented; runtime verification pending |
| WebSocket ball fan-out and reconnect replay | Implemented; runtime verification pending |
| Predictions, scoring, leaderboard | Implemented; runtime verification pending |
| Chat persistence, rate limit, AI moderation | Implemented; requires an AI provider key; runtime verification pending |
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

- `dotnet build .\KrikbuzzLive.sln` — passed.
- `npm --prefix .\frontend run build` — passed.
- Test execution and API runtime checks — pending. Windows Application Control blocked locally built assemblies in the current environment (`0x800711C7`); they must be rerun in a policy-approved environment.

## AI usage log

- Copilot assisted with project scaffolding and implementation.
- The chat-moderation adapter uses an OpenAI-compatible chat-completions API configured through secrets. No provider key is committed.
- Per-ball AI commentary and grounded match Q&A are not implemented yet.

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the current model, realtime flow, and design trade-offs.

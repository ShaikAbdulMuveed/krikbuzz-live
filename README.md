# Krikbuzz Live

Krikbuzz Live is a mobile-first cricket match centre being built for the Round 2 Full Stack Developer challenge. The project uses React + TypeScript, ASP.NET Core 10, PostgreSQL, and native WebSockets.

## Current status

| Area | Status |
|---|---|
| API health, signup/login, JWT roles | Implemented; health, auth, and fan/admin authorization verified locally |
| Persistent `demo` match and ball simulator | Implemented; complete two-innings T20 cycles, chase targets/results, projected totals and required run rate, rotating distinct international-team fixtures, plus legal-ball extras, free hits, and bowling figures; outcomes and rosters are fictional |
| Scorecard and sequenced ball history | Implemented; ordering and `since` history verified locally |
| WebSocket ball fan-out and reconnect replay | Implemented; replay-before-live ordering verified locally; 50-client timing test pending |
| Predictions, scoring, leaderboard | Implemented; one prediction per fan/over, locked at over start, scored after the over or innings ends, leaderboard exposed |
| Chat persistence, rate limit, AI moderation | Implemented; rate limit and moderation behavior verified with a mock provider; real provider key required for deployment |
| AI commentary and “Ask the match” | Implemented with grounded fact selection and asynchronous commentary; mock-provider integration verified; real provider key required for deployment |
| Responsive match-centre UI | Implemented and connected to the API/WebSocket; local browser checks passed |
| Redis, PWA, notifications | Not implemented |

This is an in-progress project, not a production-ready deployment. Do not use real personal data or production credentials.

## Requirements

- .NET 10 SDK
- Node.js 20.19+ and npm
- PostgreSQL 18 (or a compatible supported PostgreSQL release)
- An OpenAI-compatible chat-completions provider and API key for moderation, commentary, and Ask the match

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
dotnet user-secrets set "AI:AskModel" "<provider-model-id>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "AI:CommentaryModel" "<provider-model-id>" --project .\backend\Krikbuzz.Api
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

The frontend API base defaults to `http://localhost:5120`. For another API URL, copy `frontend\.env.example` to `frontend\.env` and set `VITE_API_BASE_URL`. Never commit credentials or populated environment files.

## API contract implemented so far

- `GET /api/health`
- `POST /api/auth/signup`
- `POST /api/auth/login`
- `GET /api/matches` (current scorecard, innings situation, chase target, projections, and bowling figures)
- `GET /api/matches/{id}/balls?since=<seq>`
- `GET /api/matches/{id}/balls/recent?limit=<1-100>` (bounded history for the UI)
- `GET /api/matches/{id}/leaderboard`
- `POST /api/matches/{id}/predictions`
- `POST /api/matches/{id}/chat`
- `POST /api/matches/{id}/ask`
- `POST /api/matches/{id}/simulate` (admin role required)
- WebSocket `/ws?matchId=<id>&since=<seq>`

The API test project covers scorecards, prediction scoring, fan-out, grounded question routing, commentary generation, and moderation decisions.

## Test logins

- **Fan:** sign up through `POST /api/auth/signup`; public signup always assigns the `fan` role.
- **Local admin:** configured through `BootstrapAdmin:Email` and `BootstrapAdmin:Password` user-secrets. No password is stored in this repository.
- **Live demo credentials:** not configured yet; add dedicated demo accounts before publishing a live link.

## Validation log

- `dotnet test .\KrikbuzzLive.sln` — passed (67 tests), including innings limits, chase calculations, fixture rotation, free-hit restrictions, extras, dismissal outcomes, bowler allocation, and bowling figures.
- Local simulator timing check — two consecutive deliveries were persisted 2.79 seconds apart.
- Local migration check — new bowler, dismissal, completed-run, and free-hit fields loaded from PostgreSQL successfully.
- Local API integration checks — passed for health, signup/login, fan/admin authorization, sequenced history, admin simulation, prediction creation/duplicate rejection, leaderboard, and WebSocket replay-before-live ordering.
- Browser check — match centre loaded, the live sequence advanced over WebSocket, and the 375px mobile viewport had no horizontal overflow.
- Chat checks — the configured 5-per-10-second limit returned HTTP 429 on the sixth request; without an AI provider key, moderation correctly fails closed with HTTP 503.
- Local mock-provider integration — Ask returned the stored top-scorer fact; commentary arrived after the ball event; allowed chat was broadcast, abusive chat returned HTTP 422, and the sixth request returned HTTP 429. Without an AI key, Ask/moderation return HTTP 503 while live ball delivery continues.
- `dotnet build .\KrikbuzzLive.sln` and `npm --prefix .\frontend run build` — passed.

## AI usage log

- Copilot assisted with project scaffolding and implementation.
- The chat-moderation adapter uses an OpenAI-compatible chat-completions API configured through secrets. No provider key is committed.
- The AI adapter supports moderation, grounded fact selection for Q&A, and asynchronous per-ball commentary. No provider key is committed; live AI behavior needs a configured key.

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the current model, realtime flow, and design trade-offs.

The demo follows the ICC's 20-over T20 format at a high level and uses live-score conventions such as showing the target, runs/balls remaining, and required rate. See [ICC formats](https://www.icc-cricket.com/about/cricket/game-formats/the-three-formats), [ICC playing conditions](https://www.icc-cricket.com/about/cricket/rules-and-regulations/playing-conditions), and the [Cricbuzz live scores example](https://www.cricbuzz.com/cricket-match/live-scores). This is a simulator, not a real-score feed or a full implementation of every playing condition.

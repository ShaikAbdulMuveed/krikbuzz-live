# Krikbuzz Live

Krikbuzz Live is a mobile-first cricket match centre built with React + TypeScript, ASP.NET Core 10, PostgreSQL, and native WebSockets.

For the evaluation presentation, use the step-by-step [20-minute walkthrough guide](./WALKTHROUGH.md).

## Current status

| Area | Status |
|---|---|
| API health, signup/login, JWT roles | Implemented; health, auth, and fan/admin authorization verified locally |
| Persistent `demo` match and ball simulator | Implemented; complete two-innings T20 cycles, chase targets/results, projected totals and required run rate, rotating distinct international-team fixtures, plus legal-ball extras, free hits, and bowling figures; outcomes and rosters are fictional |
| Scorecard and sequenced ball history | Implemented; ordering and `since` history verified locally |
| WebSocket ball fan-out and reconnect replay | Implemented; replay-before-live ordering verified locally; run the included 50-client timing check before deployment |
| Predictions, scoring, leaderboard | Implemented; tabbed next-over, milestone, winner, top-batter and top-bowler markets show the relevant team, lock at their target, and score from persisted deliveries; leaderboard updates through WebSocket |
| Chat persistence, history, rate limit, AI moderation | Implemented and live; public viewers can read bounded history, fans can post, and admins can delete messages |
| AI commentary and “Ask the match” | Every live delivery receives immediate ball-data commentary; validated AI batches replace it when available, while failed provider calls retain the factual template instead of reusing unrelated player text. Ask remains grounded in stored facts |
| Responsive match-centre UI | Implemented and connected to the API/WebSocket; includes both active batters, current bowler, current/last-over markers, and last-boundary context |
| Fan engagement | Fan Pulse provides a persistent, one-vote-per-over crowd momentum poll with realtime percentages; spectators can view it and verified fans can vote |
| Fan hub | Verified fans get prediction accuracy, streaks and earned badges, settled crowd-pulse history, shareable call/match moments, and completed-innings summaries with exactly three stored-data-grounded highlights |
| PWA, voice Ask, live alerts | Implemented; the PWA caches score snapshots, the browser records voice questions, Cloudflare Workers AI transcribes them, grounded Ask can read answers aloud, and user-enabled wicket/boundary alerts provide sound and browser notifications while the app is open |
| Redis and background Web Push | Implemented and live-configured; Redis pub/sub is enabled in Render, while VAPID-backed wicket push was verified from a normal browser with the Krikbuzz tab closed |

The UI and API are deployed as a [Render demo](https://krikbuzz-live-ajc0.onrender.com). Admin bootstrap, Ask, moderation, commentary, Redis, and Web Push provider settings are configured in the deployment environment; secrets are not published in this repository. Redis pub/sub is enabled for multi-instance WebSocket fan-out, but a two-instance production load test remains an operational verification item. Verified fans can opt into VAPID-backed wicket push notifications that are delivered in the background; background delivery was verified. The PWA caches the latest scorecard and delivery snapshot for offline viewing. An isolated [Cloudflare infrastructure spike](https://krikbuzz-live-spike.abdulmuveed.workers.dev) is also public, but it contains only sample balls and health/replay endpoints—not the Krikbuzz Live UI or full API. Do not use real personal data or production credentials.

## Requirements

- .NET 10 SDK
- Node.js 20.19+ and npm
- PostgreSQL 18 (or a compatible supported PostgreSQL release)
- An OpenAI-compatible chat-completions provider and API key for moderation, Ask and live commentary; ball-data templates remain only the final emergency fallback
- Optional Brevo API credentials and a verified single sender email for email verification and password reset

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
dotnet user-secrets set "Email:ApiKey" "<brevo-api-key>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "Email:From" "<verified-sender@gmail.com>" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "Email:FromName" "Krikbuzz Live" --project .\backend\Krikbuzz.Api
dotnet user-secrets set "Email:OtpSecret" "<random-secret-at-least-32-bytes>" --project .\backend\Krikbuzz.Api
```

For different providers per feature, optionally override the shared AI key and endpoint with settings such as `AI:Commentary:ApiKey` and `AI:Commentary:ChatCompletionsEndpoint`. Equivalent `AI:Ask:*` and `AI:Moderation:*` settings are supported. Each feature-specific setting falls back to the shared `AI:ApiKey` or `AI:ChatCompletionsEndpoint` when omitted; model IDs remain configured independently with `AI:CommentaryModel`, `AI:AskModel`, and `AI:ModerationModel`. Keep all provider keys in user-secrets or deployment secrets, never in the repository.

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

## Temporary Render deployment

The root `render.yaml` describes the Free Render web service and PostgreSQL database in Singapore. The Docker image serves the React UI and ASP.NET API from one HTTPS origin; it keeps the existing .NET backend and uses the Render database connection securely. The live demo is [krikbuzz-live-ajc0.onrender.com](https://krikbuzz-live-ajc0.onrender.com).

For a horizontal-scale smoke test, a follower instance should set `Runtime__BackgroundProducersEnabled=false`. It still serves the API and Redis WebSocket relay, but it does not run the simulator, commentary generation, or Web Push worker, preventing duplicate writes and notifications.

The Blueprint was created from the public repository URL, so pushes do not automatically deploy; use Render's Manual sync after future changes. Both resources are on the Free plan, and no payment details were entered. Render generated the JWT secret and wired the database connection. The bootstrap admin, Gemini key, endpoint, and feature model IDs are configured through the Render dashboard—not this repository. Brevo credentials and the verified sender email are deployment-only settings and can be added as `Email__ApiKey`, `Email__From`, `Email__FromName`, and `Email__OtpSecret`. The service health endpoint returns `{"status":"ok"}`.

This is suitable only as a temporary demo host: Render may sleep the web service after 15 minutes without inbound traffic and take about a minute to wake it. A cold start can delay WebSocket connections; wait for the service to wake before running the load check. The live simulator pauses while the service sleeps. Free Render PostgreSQL has a 1 GB limit and expires after 30 days. See [Render Free limitations](https://render.com/docs/free).

## Oracle Cloud VM deployment

The Oracle deployment package runs the existing ASP.NET Core API, serves the built React UI from the same origin, and stores PostgreSQL data in a persistent Docker volume. The app binds only to `127.0.0.1:8080`; use an HTTPS reverse proxy or Cloudflare Tunnel for public access rather than exposing the container port directly.

On an Oracle Cloud Always Free Linux VM, install Docker Engine with the Compose plugin, clone this repository using your own authorized GitHub access, then create the deployment environment file:

```bash
cp deploy/oracle/.env.example deploy/oracle/.env
openssl rand -hex 32
```

Set distinct generated secrets for `POSTGRES_PASSWORD` and `JWT_SECRET` in `deploy/oracle/.env`. Set the bootstrap admin credentials. To enable Ask the match and AI moderation, also set the provider API key, chat-completions endpoint, and the Ask/moderation model IDs. Keep this file private; it is ignored by Git and Docker build context.

Start the app and database from the repository root:

```bash
docker compose --env-file deploy/oracle/.env -f deploy/oracle/compose.yaml up -d --build
```

The app applies database migrations on startup. It is reachable only from the VM at `http://127.0.0.1:8080`; check `http://127.0.0.1:8080/api/health`. For a temporary HTTPS URL without a domain, run Cloudflare Tunnel on the VM with `cloudflared tunnel --url http://127.0.0.1:8080` and keep that process running. A Quick Tunnel URL is temporary and changes if the tunnel is recreated; use a named tunnel and a domain you control for a stable URL.

Oracle Always Free capacity and account eligibility are not guaranteed. Stay within the Always Free resource limits, and check Oracle's current account and billing terms before provisioning. This repository change prepares the container deployment; it does not create an Oracle account or deploy resources.

## WebSocket fan-out check

With the API and persistent demo simulator running, use Node.js 22.4+ (for its built-in WebSocket client) to connect 50 local clients, observe five new balls, and check that every connected client receives each measured ball within one second:

```powershell
node .\scripts\websocket-load-test.mjs
```

The app itself requires Node.js 20.19+; the standalone load-test script requires Node.js 22.4+ for its built-in WebSocket client. The script defaults to `http://localhost:5120`, match `demo`, 50 clients, 5 balls, and a 1000 ms latency limit. It uses the health response's `X-Server-Time-Ms` header to compensate for client/server clock skew. Options can be set as `--url=http://localhost:5120`, `--urls=https://instance-a,https://instance-b`, `--match=demo`, `--clients=50`, `--balls=5`, `--max-latency-ms=1000`, and `--connection-timeout-ms=15000`. With `--urls`, clients are distributed round-robin across the configured instances. Only run this check against an environment you own or are authorized to test. A successful local run does not replace a test on the deployed link.

## API contract implemented so far

- `GET /api/health`
- `POST /api/auth/signup`
- `POST /api/auth/login`
- `GET /api/matches` (current scorecard, innings situation, chase target, projections, and bowling figures)
- `GET /api/matches/{id}/balls?since=<seq>`
- `GET /api/matches/{id}/balls/recent?limit=<1-100>` (bounded history for the UI)
- `GET /api/matches/{id}/leaderboard`
- `GET /api/matches/{id}/chat?limit=<1-100>` (public bounded chat history)
- `PATCH /api/account/profile`
- `POST /api/account/password`
- `POST /api/account/email/verification`
- `POST /api/account/email/verification/confirm`
- `POST /api/account/email/change`
- `POST /api/account/email/change/confirm`
- `POST /api/auth/password/forgot`
- `POST /api/auth/password/reset`
- `POST /api/matches/{id}/predictions`
- `GET /api/matches/{id}/predictions/markets` (anonymous market definitions and current locks)
- `GET /api/matches/{id}/predictions` (verified fan's own prediction history)
- `GET /api/matches/{id}/pulse` (public current-over crowd momentum poll)
- `POST /api/matches/{id}/pulse` (verified fan vote; one vote per poll)
- `GET /api/matches/{id}/fan/stats` (verified fan accuracy, streaks and badges)
- `GET /api/matches/{id}/fan/pulse-history` (completed crowd polls and actual over totals)
- `GET /api/matches/{id}/fan/innings-summaries` (completed innings with exactly three grounded highlights)
- `POST /api/matches/{id}/chat`
- `DELETE /api/matches/{id}/chat/{messageId}` (admin role required)
- `POST /api/matches/{id}/ask`
- `POST /api/matches/{id}/ask/voice` (multipart `audio`; returns the transcript and grounded answer)
- `POST /api/matches/{id}/simulate` (admin role required)
- WebSocket `/ws?matchId=<id>&since=<seq>`

Signup immediately sends a six-digit email OTP. The contract-compatible response still contains `token` and `user`, plus `verificationRequired` and `message`, but the frontend does not sign the user in. That pending token can only be used for email verification; chat, predictions, profile, password, and email changes require a verified account. Display names are case-insensitively unique and checked before signup; profile changes and the database index enforce the same rule. Login accepts either the account email or its unique display name and rejects unverified users. Auth endpoints are rate-limited per client IP.

The API test project covers scorecards, prediction scoring, fan-out, grounded question routing, commentary generation, and moderation decisions.

Public fan spectatorship is intentional: display names, points, and moderated chat are readable without login, while internal user IDs stay private. Chat and prediction writes require a verified fan account. An authenticated leaderboard request privately marks the current user's row without exposing that marker in anonymous or WebSocket payloads.

### Test Logins

#### Demo Fan Account

Live URL: https://krikbuzz-live-ajc0.onrender.com

Username: TestUser
Password: 12345678
Role: Fan

Evaluators can use these credentials to log in
without creating a new account.

Alternatively, evaluators can sign up using
their own email and complete OTP verification.

Note: This is a public demo account with no
administrative privileges or sensitive data.

## Validation log

- `dotnet test .\KrikbuzzLive.sln` — passed (156 tests), including innings limits, chase calculations, fixture rotation, free-hit restrictions, extras, dismissal outcomes, bowler allocation, live scorecard details, PostgreSQL URI normalization, bowling figures, batched commentary validation, feature-specific AI provider routing, grounded Ask fallback, voice response parsing, expanded stored-match facts, chat-deletion fan-out, realtime leaderboard fan-out, branded email templates, strict email validation, dynamic prediction ranges, prediction locking, Redis, push queue, and prediction market validation.
- Local simulator timing check — two consecutive deliveries were persisted 2.79 seconds apart.
- Local migration check — new bowler, dismissal, completed-run, and free-hit fields loaded from PostgreSQL successfully.
- Local API integration checks — passed for health, signup/login, fan/admin authorization, sequenced history, admin simulation, prediction creation/duplicate rejection, leaderboard, and WebSocket replay-before-live ordering.
- Browser check — match centre loaded, the live sequence advanced over WebSocket, and the 375px mobile viewport had no horizontal overflow.
- Scorecard browser checks — live batter and over figures updated; replay included scorecard details; desktop and narrow mobile layouts had no horizontal overflow.
- Local WebSocket load check — 50 connected clients received the same five consecutive ball events; maximum measured receipt delay was 34 ms. This is a local check, not a deployed-link performance claim.
- Cloudflare infrastructure spike — health, 2.8-second simulator cadence, ordered replay, and 50-client WebSocket fan-out passed remotely; maximum measured delay was 194.5 ms. This is not a deployment of the full app.
- Cloudflare Workers AI — production commentary is configured with Granite 4.0 H Micro using feature-specific provider settings and structured JSON output. A six-delivery structured test returned exactly six factual lines in 2.7 seconds for about 1.13 Neurons, approximately 5,800 Neurons/day at the current cadence. A later completed-over sample returned 13 `ai` lines in 18 recent deliveries, with 5 current-over deliveries waiting in template state and no cache fallback required. Chat moderation uses Llama Guard plus the conservative local policy; Ask and voice remain on their existing grounded/transcription paths. Daily usage still includes Ask, moderation, voice and retries, so the 10,000-Neuron allowance must be monitored.
- Chat checks — the configured 5-per-10-second limit returned HTTP 429 on the sixth request. AI moderation blocks abuse with HTTP 422; on a retryable provider outage, normal cricket chat uses audited conservative local moderation while explicit abuse, threats, links and contact details remain blocked.
- Local mock-provider integration — Ask returned the stored top-scorer fact; commentary arrived after the ball event; allowed chat was broadcast, abusive chat returned HTTP 422, and the sixth request returned HTTP 429. Without an AI key, Ask uses only an unambiguous grounded stored fact, moderation fails closed, and live ball delivery continues.
- Gemini provider smoke test — using the locally configured key through Gemini's OpenAI-compatible endpoint, a sample commentary batch returned six JSON entries in order (253 prompt and 97 completion tokens); Ask selected the supplied `topScorer` fact; moderation allowed a neutral message and blocked a mild harassing one (210 tokens total for those three calls). This tested the provider contract directly, not the full API endpoints. The AI Studio dashboard shows Gemini 3.5 Flash-Lite limits of 15 RPM, 250,000 TPM, and 500 RPD. The current per-over cadence needs about 5,143 commentary requests/day, so this Free quota cannot support it (before Ask/moderation). A full-payload 78-delivery batch returned 78 JSON lines in 2.82 seconds (6,574 prompt and 840 completion tokens), but one line exceeded the eight-word prompt target. At that batch size, usage would be about 396 requests/day with commentary delayed by up to roughly 3.6 minutes, leaving 104 daily requests for Ask, moderation, and retries. This is a single successful sample, not a production-ready alternative; an earlier compact-batch attempt returned HTTP 503 before succeeding on retry. See the [AI Studio rate-limit dashboard](https://aistudio.google.com/rate-limit?timeRange=last-28-days); limits are project-specific.
- `dotnet build .\KrikbuzzLive.sln` and `npm --prefix .\frontend run build` — passed.
- Render live WebSocket check — 50 connected clients received five consecutive balls; maximum measured delay was 184 ms. The first check ran during cold start and hit the script's five-second connection timeout; after the service warmed, the full check passed.
- Latest Render WebSocket check — 50 connected clients received five consecutive balls after warmup; measured delays were 52 ms, 45 ms, 202 ms, 385 ms and 117 ms. Render Free can still exceed the script's five-second connection timeout during cold start.
- Render Redis check — the live backend logs `Redis realtime scale-out is enabled` against the provisioned Key Value service.
- Render Web Push check — a normal Chrome session with notifications allowed was subscribed, the Krikbuzz tab was closed, and multiple real wicket events produced successful delivery logs.
- Render two-instance Redis check — 50 clients were distributed round-robin across the producer and a Redis-relay follower; both sets received the same five consecutive balls, and the maximum measured delivery delay was 239 ms.

## AI usage log

- Copilot assisted with project scaffolding and implementation.
- The chat-moderation adapter uses an OpenAI-compatible chat-completions API configured through secrets. No provider key is committed.
- The AI adapter supports moderation, grounded fact selection for Q&A, and asynchronous per-ball commentary. No provider key is committed; live AI behavior needs a configured key.

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the current model, realtime flow, and design trade-offs.

The demo follows the ICC's 20-over T20 format at a high level and uses live-score conventions such as showing the target, runs/balls remaining, and required rate. See [ICC formats](https://www.icc-cricket.com/about/cricket/game-formats/the-three-formats), [ICC playing conditions](https://www.icc-cricket.com/about/cricket/rules-and-regulations/playing-conditions), and the [Cricbuzz live scores example](https://www.cricbuzz.com/cricket-match/live-scores). This is a simulator, not a real-score feed or a full implementation of every playing condition.

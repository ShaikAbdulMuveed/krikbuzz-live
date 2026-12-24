# Cloudflare feasibility spike

This isolated prototype tests the pieces most relevant to a no-card Cloudflare deployment: a Durable Object alarm-driven simulator, SQLite persistence, sequenced HTTP replay, and WebSocket fan-out. It does not replace or change the ASP.NET Core/PostgreSQL application.

## Run locally

From the repository root:

```powershell
Set-Location .\cloudflare-spike
npm install
npm run dev
```

In another terminal:

```powershell
Set-Location .\cloudflare-spike
npm run typecheck
npm run check
npm run replay
npm run load
```

The local checks use Wrangler and `workerd`; they do not create a Cloudflare account, deploy code, or exercise remote free-tier quotas. `npm run load` uses the repository's 50-client WebSocket test.

## Scope and limits

- Implements only health, the minimal `demo` match response, persisted balls, replay, and the `/ws` fan-out contract.
- The React UI, authentication, admin roles, predictions, chat, moderation, grounded Q&A, and AI commentary are not implemented in this spike.
- The worker currently uses deterministic sample deliveries to isolate hosting mechanics. This is not a substitute for the real cricket simulator or AI commentary.
- The deployed endpoint is a public infrastructure test, not the Krikbuzz Live application or a challenge-ready demo.
- The public Worker has no AI binding. Three local-only tests verified remote Workers AI inference; sustained AI usage and daily free-tier storage usage remain unverified.

## Published free-tier budget to validate

At a 2.8-second simulator interval, the match produces about 30,857 deliveries per day:

- One alarm schedule plus one inserted ball per delivery is about 61,714 Durable Object SQLite row writes/day.
- Persisting a separate commentary update for every ball adds about 30,857 writes/day, for roughly 92,571 writes/day before chat, predictions, and other writes. The published free limit is 100,000 row writes/day, so persisting every commentary would leave little headroom.
- Cloudflare Workers AI Free includes 10,000 Neurons/day. A one-call test on 2026-12-24, using `@cf/meta/llama-3.3-70b-instruct-fp8-fast`, took 1.37 seconds and reported 72 prompt tokens, 21 completion tokens, and 6.221 Neurons. At that exact usage across 30,857 balls/day, commentary would consume about 191,962 Neurons/day, far above the free allocation. This model and prompt are not viable for AI commentary on every ball under the Free allowance.
- A one-request-per-over test using `@cf/ibm-granite/granite-4.0-h-micro` returned six commentary lines in 4.31 seconds and used 607 prompt tokens, 68 completion tokens, and 1.627 Neurons. The sample contained six delivery rows, including one wide (so it was not a complete six-legal-ball over). Assuming roughly six rows per batch, that projects to about 8,365 Neurons/day, leaving about 1,635 for Ask, moderation, and usage variation. This is a rough projection from one sample, not a daily test; the output was grounded but somewhat repetitive. Prompt compaction and a larger free-quota margin need validation.
- A compact-array prompt test used 277 prompt tokens but generated 122 completion tokens, consumed 1.666 Neurons, and returned seven lines for six deliveries. The backend rejects a mismatched line count, so this compact encoding was not retained; it saved no measured Neurons and produced invalid output for the batch.
- A sequence-keyed JSON-object prompt using the same Granite model returned six correctly ordered strings but ignored the requested `seq`/`text` objects. It used 623 prompt tokens, 112 completion tokens, and 2.098 Neurons, a rough projection of about 10,791 Neurons/day at six rows per batch. This single sample exceeds the Free daily allowance for commentary alone. Cloudflare's [JSON Mode documentation](https://developers.cloudflare.com/workers-ai/features/json-mode/) does not list Granite among the models supporting JSON Schema, so sequence-keyed schema enforcement is not available for this tested model.
- A follow-up sequence-prefixed JSON-array format returned six items with the expected sequence IDs on a compact sample (287 prompt tokens, 121 completion tokens, 1.672 Neurons). With all fields sent by the production generator, it again returned six IDs in order, but cost 647 prompt tokens, 137 completion tokens, and 2.389 Neurons—about 12,287 Neurons/day at 5,143 six-delivery calls. The model copied the literal `text` placeholder and produced lines longer than the requested eight-word limit, so this is not production-ready even apart from exceeding the Free daily allowance.
- A compact tuple-encoded payload cost 1.511 Neurons in one sample but returned only one commentary array item for six deliveries. Exact output shape and daily cost are not reliable enough to route production commentary through Workers AI.
- A sequence-tagged 12-delivery batch hit its 260-token output cap, returned truncated JSON, and used 3.734 Neurons. Larger batches are not a safe way to reduce the daily request cost with this prompt/model combination.
- A shorter prompt used 268 prompt tokens, 80 completion tokens, and 1.226 Neurons, returning six strings (about 6,304 Neurons/day at six rows per batch). It added an unsupported celebration and redundant wording, so the lower estimate is not an acceptable production result. A stricter prompt capped at 96 output tokens used 1.407 Neurons but hit the token limit and returned truncated JSON. The compact approach is not production-ready; exact-count validation must continue rejecting malformed output.
- Over batching delays commentary until the over is complete; for a 2.8-second simulator that can mean roughly 17 seconds plus model latency after the first ball. The score and ball feed remain immediate. This approach meets the per-ball coverage goal only if the product accepts delayed commentary.
- An earlier estimate used `@cf/meta/llama-3.2-1b-instruct`; Cloudflare reports that model was deprecated on 2026-11-20, so that estimate should not guide a deployment decision. A currently supported lower-cost model, shorter prompt/output, or a different provider would need evaluation.

The free tier also documents 100,000 Worker requests/day, 5 million Durable Object SQLite row reads/day, and 5 GB of total Durable Object SQLite storage. Durable Object alarms execute at or after their scheduled time, so cadence must be measured on a deployed account; the platform does not promise a three-second maximum delay.

## Local results

Validated locally with Wrangler 4.177.0:

- Five consecutive persisted balls arrived 2,802–2,832 ms apart and replayed in sequence.
- A reconnecting WebSocket received the expected stored sequence in order.
- 50 WebSocket clients received five consecutive balls; maximum measured receipt delay was 145 ms.
- The persisted sequence continued from 185 to 190 after restarting the local Worker.
- `npx wrangler deploy --dry-run` bundled successfully without deploying.

## Remote results

The spike is deployed on the Cloudflare Free plan at [krikbuzz-live-spike.abdulmuveed.workers.dev](https://krikbuzz-live-spike.abdulmuveed.workers.dev). No paid plan or payment method was enabled. The public Worker remains without an AI binding; all AI tests used local Wrangler development bindings and exposed no public AI route.

Validated remotely on 2026-12-24:

- Health endpoint returned `{ "status": "ok" }` from both the local client and an external web fetch.
- Five consecutive persisted balls were 2,800 ms apart; HTTP replay returned all balls in sequence.
- WebSocket reconnect replay returned the expected ordered sequence.
- 50 WebSocket clients received five consecutive balls with a maximum measured delay of 194.5 ms, below the 1,000 ms target.
- The test synchronized the local and Cloudflare clocks; the raw local clock was about 27 seconds ahead, which initially produced a false latency failure.
- Local-only Workers AI tests compared a per-ball Llama 3.3 request with verbose, compact, sequence-keyed, and capped-output six-delivery Granite batches. The verbose output had six lines for 1.627 Neurons; compact prompts either added unsupported embellishment or produced seven lines; the sequence-keyed request ignored the requested object shape; and the strict capped response was truncated. No test route or AI binding was added to the deployed Worker.
- Follow-up local-only tests tried sequence-prefixed JSON-array output and a compact tuple payload. The sequence IDs were preserved in two samples, but the production-shaped prompt exceeded the daily Free Neuron budget when extrapolated, and the tuple prompt returned the wrong item count. No provider routing or AI test route was added to the deployed Worker.
- OAuth used `account:read`, `user:read`, `workers_scripts:write`, and `ai:write`; no billing scope was granted.

These results demonstrate the hosting mechanics for this minimal spike, not the full product. AI measurements are one-sample estimates, not sustained-load tests; daily free-tier storage usage also remains unverified. The Cloudflare Free plan has no uptime guarantee, and alarm execution is at or after its scheduled time.

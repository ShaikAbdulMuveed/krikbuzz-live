const baseUrl = (process.env.BASE_URL ?? "http://127.0.0.1:8787").replace(/\/+$/, "")
const expectedBalls = 5
const timeoutMs = 30_000
const pollIntervalMs = 100

const healthResponse = await fetch(`${baseUrl}/api/health`)
if (!healthResponse.ok || (await healthResponse.json()).status !== "ok") {
  throw new Error("Worker health check failed.")
}

const matchResponse = await fetch(`${baseUrl}/api/matches`)
if (!matchResponse.ok) {
  throw new Error(`Could not initialize the demo match: HTTP ${matchResponse.status}.`)
}
const [match] = await matchResponse.json()
const startSeq = match.lastSeq
const deadline = Date.now() + timeoutMs
let balls = []

while (balls.length < expectedBalls && Date.now() < deadline) {
  const response = await fetch(`${baseUrl}/api/matches/demo/balls?since=${startSeq}`)
  if (!response.ok) {
    throw new Error(`Could not read persisted balls: HTTP ${response.status}.`)
  }
  const result = await response.json()
  balls = result.balls
  await new Promise((resolve) => setTimeout(resolve, pollIntervalMs))
}

if (balls.length < expectedBalls) {
  throw new Error(`Expected ${expectedBalls} new balls, received ${balls.length}.`)
}

balls = balls.slice(0, expectedBalls)
for (let index = 0; index < balls.length; index += 1) {
  const expectedSeq = startSeq + index + 1
  if (balls[index].seq !== expectedSeq) {
    throw new Error(`Expected sequence ${expectedSeq}; received ${balls[index].seq}.`)
  }

  if (index > 0) {
    const previousAt = Date.parse(balls[index - 1].deliveredAtUtc)
    const currentAt = Date.parse(balls[index].deliveredAtUtc)
    const intervalMs = currentAt - previousAt
    if (intervalMs <= 0 || intervalMs > 3000) {
      throw new Error(`Ball interval ${intervalMs} ms is outside the 1-3000 ms requirement.`)
    }
  }
}

const replayResponse = await fetch(`${baseUrl}/api/matches/demo/balls?since=${startSeq}`)
if (!replayResponse.ok) {
  throw new Error(`Replay check failed with HTTP ${replayResponse.status}.`)
}
const replay = (await replayResponse.json()).balls.slice(0, expectedBalls)
if (replay.length !== expectedBalls || replay.some((ball, index) => ball.seq !== balls[index].seq)) {
  throw new Error("Persisted replay did not return the same ordered ball sequence.")
}

console.log(JSON.stringify({
  result: "passed",
  ballsObserved: balls.length,
  intervalMs: balls.slice(1).map((ball, index) =>
    Date.parse(ball.deliveredAtUtc) - Date.parse(balls[index].deliveredAtUtc)),
  replaySequences: replay.map((ball) => ball.seq),
}, null, 2))

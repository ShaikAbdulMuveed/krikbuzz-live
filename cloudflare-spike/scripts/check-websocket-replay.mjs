const baseUrl = (process.env.BASE_URL ?? "http://127.0.0.1:8787").replace(/\/+$/, "")
const matchResponse = await fetch(`${baseUrl}/api/matches`)
if (!matchResponse.ok) {
  throw new Error(`Could not load the demo match: HTTP ${matchResponse.status}.`)
}

const [match] = await matchResponse.json()
const since = Math.max(0, match.lastSeq - 3)
if (match.lastSeq - since < 3) {
  throw new Error("The demo match needs at least three stored balls to test replay.")
}

const socketUrl = `${baseUrl.replace(/^http/, "ws")}/ws?matchId=demo&since=${since}`
const socket = new WebSocket(socketUrl)
const expectedNextSeq = since + 1
const received = []

try {
  await new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error("Timed out waiting for replayed balls.")), 5000)
    socket.addEventListener("message", (event) => {
      const ball = JSON.parse(event.data)
      const expectedSeq = expectedNextSeq + received.length
      if (ball.type !== "ball" || ball.seq !== expectedSeq) {
        clearTimeout(timer)
        reject(new Error(`Expected replay sequence ${expectedSeq}; received ${ball.seq}.`))
        return
      }

      received.push(ball.seq)
      if (received.length === 3) {
        clearTimeout(timer)
        resolve()
      }
    })
    socket.addEventListener("error", () => {
      clearTimeout(timer)
      reject(new Error("WebSocket replay connection failed."))
    })
  })

  console.log(JSON.stringify({
    result: "passed",
    since,
    replaySequences: received,
  }, null, 2))
} finally {
  socket.close()
}

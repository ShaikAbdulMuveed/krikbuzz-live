#!/usr/bin/env node

import { setDefaultResultOrder } from 'node:dns'

setDefaultResultOrder('ipv4first')

const options = Object.fromEntries(
  process.argv.slice(2).map((argument) => {
    const [key, ...value] = argument.replace(/^--/, '').split('=')
    return [key, value.join('=')]
  }),
)

const apiBase = (options.url ?? 'http://localhost:5120').replace(/\/+$/, '')
const apiBases = (options.urls ?? apiBase)
  .split(',')
  .map((url) => url.trim().replace(/\/+$/, ''))
  .filter(Boolean)
const clientCount = Number(options.clients ?? 50)
const ballCount = Number(options.balls ?? 5)
const maxLatencyMs = Number(options['max-latency-ms'] ?? 1000)
const connectionTimeoutMs = Number(options['connection-timeout-ms'] ?? 15000)
const matchId = options.match ?? 'demo'

if (!Number.isInteger(clientCount) || clientCount < 1 || clientCount > 200) {
  throw new Error('--clients must be an integer between 1 and 200.')
}
if (!Number.isInteger(ballCount) || ballCount < 1 || ballCount > 100) {
  throw new Error('--balls must be an integer between 1 and 100.')
}
if (!Number.isFinite(maxLatencyMs) || maxLatencyMs < 1) {
  throw new Error('--max-latency-ms must be a positive number.')
}
if (!Number.isFinite(connectionTimeoutMs) || connectionTimeoutMs < 1) {
  throw new Error('--connection-timeout-ms must be a positive number.')
}

async function getServerClockOffset(baseUrl) {
  let bestSample
  for (let attempt = 0; attempt < 5; attempt += 1) {
    const requestStartedAt = Date.now()
    const response = await fetch(`${baseUrl}/api/health`, { cache: 'no-store' })
    const responseReceivedAt = Date.now()
    if (!response.ok) {
      throw new Error(`Health check failed with HTTP ${response.status}.`)
    }

    const health = await response.json()
    if (health.status !== 'ok') {
      throw new Error('API health response did not contain status "ok".')
    }

    const serverTimeMs = Number(response.headers.get('X-Server-Time-Ms'))
    if (!Number.isFinite(serverTimeMs)) {
      throw new Error('Health response is missing the X-Server-Time-Ms header.')
    }

    const roundTripMs = responseReceivedAt - requestStartedAt
    const offsetMs = serverTimeMs - (requestStartedAt + responseReceivedAt) / 2
    if (!bestSample || roundTripMs < bestSample.roundTripMs) {
      bestSample = { offsetMs, roundTripMs }
    }
  }

  return bestSample
}

const clockSyncs = await Promise.all(apiBases.map(getServerClockOffset))
const clockSync = clockSyncs.reduce((best, current) =>
  current.roundTripMs < best.roundTripMs ? current : best)

async function getMatch() {
  const response = await fetch(`${apiBases[0]}/api/matches`)
  if (!response.ok) {
    throw new Error(`Could not load matches: HTTP ${response.status}.`)
  }
  const matches = await response.json()
  const match = matches.find((item) => item.id === matchId)
  if (!match) {
    throw new Error(`Match "${matchId}" was not found.`)
  }
  return match
}

function openClient(baseUrl, since, sockets) {
  return new Promise((resolve, reject) => {
    const socketUrl = `${baseUrl.replace(/^http/, 'ws')}/ws?matchId=${encodeURIComponent(matchId)}&since=${since}`
    const socket = new WebSocket(socketUrl)
    sockets.push(socket)
    const received = new Map()
    const waiters = new Set()
    let settled = false
    const connectionTimer = setTimeout(() => {
      if (settled) return
      settled = true
      reject(new Error('WebSocket connection did not open within 5 seconds.'))
      socket.close()
    }, connectionTimeoutMs)

    const client = {
      socket,
      received,
      waiters,
      close() {
        socket.close()
      },
      waitForBallAfter(sequence, timeoutMs) {
        const existing = [...received.values()]
          .filter((ball) => ball.seq > sequence)
          .sort((left, right) => left.seq - right.seq)[0]
        if (existing) return Promise.resolve(existing)

        return new Promise((resolveBall, rejectBall) => {
          const waiter = {
            sequence,
            resolve: (ball) => {
              clearTimeout(timer)
              waiters.delete(waiter)
              resolveBall(ball)
            },
            reject: (error) => {
              clearTimeout(timer)
              waiters.delete(waiter)
              rejectBall(error)
            },
          }
          const timer = setTimeout(() => {
            waiters.delete(waiter)
            rejectBall(new Error(`No ball arrived within ${timeoutMs} ms after seq ${sequence}.`))
          }, timeoutMs)
          waiters.add(waiter)
        })
      },
    }

    socket.addEventListener('open', () => {
      if (settled) return
      settled = true
      clearTimeout(connectionTimer)
      resolve(client)
    }, { once: true })

    socket.addEventListener('message', (event) => {
      let message
      try {
        message = JSON.parse(event.data)
      } catch {
        return
      }
      if (message.type !== 'ball' || !Number.isInteger(message.seq)) return

      received.set(message.seq, message)
      for (const waiter of waiters) {
        if (message.seq > waiter.sequence) waiter.resolve(message)
      }
    })

    socket.addEventListener('error', () => {
      if (!settled) {
        settled = true
        clearTimeout(connectionTimer)
        reject(new Error('WebSocket connection failed.'))
      }
      for (const waiter of waiters) {
        waiter.reject(new Error('WebSocket connection failed.'))
      }
    })
  })
}

const clients = []
const sockets = []
try {
  const beforeConnect = await getMatch()
  const requestedSince = beforeConnect.lastSeq
  const connections = await Promise.all(
    Array.from(
      { length: clientCount },
      (_, index) => openClient(apiBases[index % apiBases.length], requestedSince, sockets),
    ),
  )
  clients.push(...connections)

  const barrier = await getMatch()
  let sequence = barrier.lastSeq
  const measurements = []

  for (let index = 0; index < ballCount; index += 1) {
    const deliveries = await Promise.all(
      clients.map((client) => client.waitForBallAfter(sequence, 5000)),
    )
    const nextSequence = deliveries[0].seq
    if (nextSequence !== sequence + 1) {
      throw new Error(`Expected ball seq ${sequence + 1}, received seq ${nextSequence}.`)
    }
    if (deliveries.some((ball) => ball.seq !== nextSequence)) {
      throw new Error('Connected clients did not receive the same next ball sequence.')
    }

    const missingClients = clients.filter((client) => !client.received.has(nextSequence)).length
    if (missingClients !== 0) {
      throw new Error(`${missingClients} clients missed ball seq ${nextSequence}.`)
    }

    const deliveredAtMs = Date.parse(deliveries[0].deliveredAtUtc)
    if (!Number.isFinite(deliveredAtMs)) {
      throw new Error(`Ball seq ${nextSequence} has an invalid deliveredAtUtc timestamp.`)
    }
    const rawLatencyMs = Date.now() + clockSync.offsetMs - deliveredAtMs
    const latencyMs = Math.max(0, rawLatencyMs)
    measurements.push({ seq: nextSequence, latencyMs, rawLatencyMs })
    if (rawLatencyMs > maxLatencyMs) {
      throw new Error(
        `Ball seq ${nextSequence} reached clients in ${latencyMs} ms; limit is ${maxLatencyMs} ms.`,
      )
    }
    sequence = nextSequence
  }

  console.log(JSON.stringify({
    result: 'passed',
    matchId,
    clients: clientCount,
    instances: apiBases,
    ballsObserved: measurements.length,
    maxLatencyMs,
    clockSync,
    measuredBalls: measurements,
  }, null, 2))
} finally {
  for (const socket of sockets) socket.close()
}

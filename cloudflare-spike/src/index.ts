import { DurableObject } from "cloudflare:workers";

const SIMULATOR_INTERVAL_MS = 2_800;

interface Env {
  MATCH_ROOM: DurableObjectNamespace<MatchRoom>;
}

interface BallEvent {
  type: "ball";
  seq: number;
  deliveredAtUtc: string;
  innings: number;
  over: number;
  ball: number;
  totalRuns: number;
}

interface StoredBall extends Record<string, SqlStorageValue> {
  seq: number;
  payload: string;
}

function jsonResponse(value: unknown, status = 200): Response {
  return Response.json(value, { status });
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);

    if (url.pathname === "/api/health" && request.method === "GET") {
      const response = jsonResponse({ status: "ok" });
      response.headers.set("X-Server-Time-Ms", Date.now().toString());
      return response;
    }

    if (url.pathname === "/ws" && request.method === "GET") {
      const matchId = url.searchParams.get("matchId");
      if (matchId !== "demo") {
        return jsonResponse({ title: "Match not found." }, 404);
      }

      return env.MATCH_ROOM.getByName(matchId).fetch(request);
    }

    if (
      url.pathname === "/api/matches"
      || url.pathname === "/api/matches/demo/balls"
    ) {
      return env.MATCH_ROOM.getByName("demo").fetch(request);
    }

    return jsonResponse({ title: "Not found." }, 404);
  },

  async scheduled(_controller: ScheduledController, env: Env): Promise<void> {
    const room = env.MATCH_ROOM.getByName("demo");
    const response = await room.fetch("https://internal/start");
    if (!response.ok) {
      throw new Error(`Could not start the demo simulator: HTTP ${response.status}.`);
    }
  },
};

export class MatchRoom extends DurableObject<Env> {
  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    this.ctx.storage.sql.exec(`
      CREATE TABLE IF NOT EXISTS balls (
        seq INTEGER PRIMARY KEY,
        payload TEXT NOT NULL
      )
    `);
  }

  async fetch(request: Request): Promise<Response> {
    const url = new URL(request.url);

    if (url.pathname === "/internal/start" && request.method === "GET") {
      await this.ensureSimulatorStarted();
      return new Response(null, { status: 204 });
    }

    if (url.pathname === "/api/matches" && request.method === "GET") {
      await this.ensureSimulatorStarted();
      const lastSeq = this.getLastSeq();
      return jsonResponse([
        {
          id: "demo",
          homeTeam: "India",
          awayTeam: "Australia",
          status: "live",
          lastSeq,
        },
      ]);
    }

    if (url.pathname === "/api/matches/demo/balls" && request.method === "GET") {
      await this.ensureSimulatorStarted();
      const sinceText = url.searchParams.get("since") ?? "0";
      const since = Number(sinceText);
      if (!Number.isSafeInteger(since) || since < 0) {
        return jsonResponse({ title: "since must be a non-negative integer." }, 400);
      }

      return jsonResponse({ balls: this.readBallsAfter(since) });
    }

    if (url.pathname === "/ws" && request.method === "GET") {
      if (request.headers.get("Upgrade")?.toLowerCase() !== "websocket") {
        return jsonResponse({ title: "A WebSocket connection is required." }, 400);
      }

      const sinceText = url.searchParams.get("since") ?? "0";
      const since = Number(sinceText);
      if (!Number.isSafeInteger(since) || since < 0) {
        return jsonResponse({ title: "since must be a non-negative integer." }, 400);
      }

      await this.ensureSimulatorStarted();
      const pair = new WebSocketPair();
      const client = pair[0];
      const server = pair[1];
      this.ctx.acceptWebSocket(server);

      for (const ball of this.readBallsAfter(since)) {
        server.send(JSON.stringify(ball));
      }

      return new Response(null, { status: 101, webSocket: client });
    }

    return jsonResponse({ title: "Not found." }, 404);
  }

  async alarm(): Promise<void> {
    const seq = this.getLastSeq() + 1;
    const ball: BallEvent = {
      type: "ball",
      seq,
      deliveredAtUtc: new Date().toISOString(),
      innings: 1,
      over: Math.floor((seq - 1) / 6) + 1,
      ball: ((seq - 1) % 6) + 1,
      totalRuns: [0, 1, 2, 4, 6][(seq - 1) % 5],
    };

    this.ctx.storage.sql.exec(
      "INSERT INTO balls (seq, payload) VALUES (?, ?)",
      ball.seq,
      JSON.stringify(ball),
    );

    const payload = JSON.stringify(ball);
    for (const socket of this.ctx.getWebSockets()) {
      try {
        socket.send(payload);
      } catch (error) {
        console.warn("Could not send a ball to a WebSocket client.", error);
      }
    }

    this.ctx.storage.setAlarm(Date.now() + SIMULATOR_INTERVAL_MS);
  }

  webSocketClose(socket: WebSocket, code: number, reason: string): void {
    if (code === 1000 || (code >= 3000 && code <= 4999)) {
      socket.close(code, reason);
      return;
    }

    socket.close();
  }

  private async ensureSimulatorStarted(): Promise<void> {
    if (await this.ctx.storage.getAlarm() === null) {
      this.ctx.storage.setAlarm(Date.now() + SIMULATOR_INTERVAL_MS);
    }
  }

  private getLastSeq(): number {
    const row = this.ctx.storage.sql
      .exec<{ lastSeq: number }>("SELECT COALESCE(MAX(seq), 0) AS lastSeq FROM balls")
      .toArray()[0];
    return row?.lastSeq ?? 0;
  }

  private readBallsAfter(since: number): BallEvent[] {
    const rows = this.ctx.storage.sql
      .exec<StoredBall>("SELECT seq, payload FROM balls WHERE seq > ? ORDER BY seq", since)
      .toArray();
    return rows.map(({ payload }) => JSON.parse(payload) as BallEvent);
  }
}

const configuredApiBase = import.meta.env.VITE_API_BASE_URL

export const API_BASE = (
  configuredApiBase ?? (import.meta.env.DEV ? 'http://localhost:5120' : '')
)
  .replace(/\/+$/, '')

export const WS_BASE = API_BASE
  ? API_BASE.replace(/^http/, 'ws')
  : `${window.location.protocol === 'https:' ? 'wss:' : 'ws:'}//${window.location.host}`

export interface Scorecard {
  innings: number
  runs: number
  wickets: number
  legalBalls: number
  overs: string
  runRate: number
}

export interface MatchSituation {
  inningsNumber: number
  firstInningsScore: number | null
  target: number | null
  runsToWin: number | null
  ballsRemaining: number
  requiredRunRate: number | null
  projectedScore: number | null
  result: string | null
}

export interface BowlerFigures {
  name: string
  legalBalls: number
  overs: string
  runsConceded: number
  wickets: number
}

export interface BatterFigures {
  name: string
  runs: number
  ballsFaced: number
  fours: number
  sixes: number
  strikeRate: number
  onStrike: boolean
}

export interface LastBoundary {
  runs: number
  over: number
  ball: number
  ballsAgo: number
}

export interface OverDeliverySummary {
  ball: number
  batterName: string
  totalRuns: number
  wicket: boolean
  dismissedBatterName: string | null
  dotBall: boolean
  extraType: string | null
}

export interface OverSummary {
  innings: number
  over: number
  runs: number
  wickets: number
  dotBalls: number
  deliveries: OverDeliverySummary[]
}

export interface LiveScorecardDetails {
  currentBatters: BatterFigures[]
  currentOver: OverSummary | null
  lastBoundary: LastBoundary | null
}

export interface Match {
  id: string
  homeTeam: string
  awayTeam: string
  status: string
  lastSeq: number
  scorecard: Scorecard
  situation: MatchSituation
  currentBowler: BowlerFigures | null
  bowlingFigures: BowlerFigures[]
  lastCompletedOver: OverSummary | null
  liveDetails: LiveScorecardDetails
}

export interface Ball {
  seq: number
  homeTeam: string
  awayTeam: string
  innings: number
  over: number
  ball: number
  batterName: string
  bowlerName: string
  batterRuns: number
  extras: number
  completedRuns: number
  totalRuns: number
  extraType: string | null
  wicket: boolean
  dismissalType: string | null
  dismissedBatterName: string | null
  isFreeHit: boolean
  legalDelivery: boolean
  commentary: string | null
  commentarySource?: CommentarySource | null
  deliveredAtUtc: string
}

export type CommentarySource = 'ai' | 'ai-cache' | 'template'

export interface BallEvent extends Ball {
  type: 'ball'
  lastCompletedOver?: OverSummary | null
  liveDetails?: LiveScorecardDetails | null
}

export interface CommentaryEvent {
  type: 'commentary'
  seq: number
  commentary: string
  source?: CommentarySource
}

export interface ChatMessage {
  id: string
  name: string
  text: string
  createdAtUtc: string
}

export interface ChatEvent extends ChatMessage {
  type: 'chat'
}

export interface ChatDeletedEvent {
  type: 'chat_deleted'
  id: string
}

export interface LeaderboardEvent {
  type: 'leaderboard'
  entries: LeaderboardEntry[]
}

export interface FanPulseOption {
  id: string
  label: string
  votes: number
  percentage: number
}

export interface FanPulseResponse {
  type: 'fan_pulse'
  pollId: string
  question: string
  innings: number
  over: number
  totalVotes: number
  options: FanPulseOption[]
  currentUserOption: string | null
}

export type MatchEvent =
  | BallEvent
  | CommentaryEvent
  | ChatEvent
  | ChatDeletedEvent
  | LeaderboardEvent
  | FanPulseResponse

export interface LeaderboardEntry {
  rank: number
  name: string
  points: number
  predictions: number
  isCurrentUser: boolean
}

export interface User {
  id: string
  email: string
  name: string
  role: 'fan' | 'admin'
  emailVerified: boolean
}

export interface AuthResponse {
  token: string
  user: User
}

export interface SignupPendingResponse extends AuthResponse {
  verificationRequired: true
  message: string
}

export interface PredictionResponse {
  id: string
  innings: number
  over: number
  bucket: string
  actualRuns: number | null
  pointsScored: number | null
  createdAtUtc: string
  market: string
  selection: string
  result: string | null
  scoredAtUtc: string | null
  teamName: string
}

export interface FanBadge {
  id: string
  label: string
  description: string
}

export interface FanStats {
  totalPoints: number
  predictions: number
  scoredPredictions: number
  exactCalls: number
  accuracyPercent: number
  currentStreak: number
  bestStreak: number
  badges: FanBadge[]
}

export interface FanPulseHistory {
  pollId: string
  question: string
  innings: number
  over: number
  totalVotes: number
  crowdPick: string
  crowdPercentage: number
  actualRuns: number
}

export interface InningsHighlight {
  title: string
  text: string
}

export interface InningsSummary {
  innings: number
  team: string
  runs: number
  wickets: number
  overs: string
  highlights: InningsHighlight[]
}

export interface PredictionMarketOption {
  value: string
  label: string
}

export interface PredictionMarket {
  id: string
  label: string
  prompt: string
  inns: number
  lockAtOver: number
  locked: boolean
  options: PredictionMarketOption[]
  teamName: string
}

export interface AskResponse {
  answer: string
}

export interface AskVoiceResponse extends AskResponse {
  question: string
}

export class ApiRequestError extends Error {
  readonly status: number

  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiRequestError'
    this.status = status
  }
}

export async function apiRequest<T>(
  path: string,
  init: RequestInit = {},
  token?: string,
): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }
  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }

  const response = await fetch(`${API_BASE}${path}`, { ...init, headers })
  if (!response.ok) {
    let message = `Request failed (${response.status})`
    try {
      const body: unknown = await response.json()
      if (body && typeof body === 'object') {
        const problem = body as { detail?: unknown; title?: unknown }
        if (typeof problem.detail === 'string') message = problem.detail
        else if (typeof problem.title === 'string') message = problem.title
      }
    } catch {
      message = `Request failed (${response.status})`
    }
    throw new ApiRequestError(message, response.status)
  }

  const content = await response.text()
  return (content ? JSON.parse(content) : undefined) as T
}

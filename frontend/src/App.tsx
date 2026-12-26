import { useEffect, useRef, useState, type CSSProperties, type FormEvent, type KeyboardEvent } from 'react'
import {
  API_BASE,
  WS_BASE,
  ApiRequestError,
  apiRequest,
  type AskResponse,
  type AskVoiceResponse,
  type AuthResponse,
  type Ball,
  type BowlerFigures,
  type ChatMessage,
  type CommentarySource,
  type FanPulseResponse,
  type FanStats,
  type FanPulseHistory,
  type InningsSummary,
  type LeaderboardEntry,
  type LiveScorecardDetails,
  type Match,
  type MatchEvent,
  type OverSummary,
  type PredictionResponse,
  type PredictionMarket,
  type Scorecard,
  type SignupPendingResponse,
} from './api'
import './App.css'

type LoadState = 'loading' | 'ready' | 'error'
type ConnectionState = 'connecting' | 'connected' | 'reconnecting'
type PredictionBucket = '0-5' | '6-10' | '11+'
type DeliveryPace = 'fast' | 'cinematic'
type MatchAlert = {
  kind: 'wicket' | 'boundary'
  headline: string
  message: string
  over: string
}
type DeliveryStage = {
  label: string
  detail: string
  kind: 'flight' | 'reaction' | 'reset' | 'ready' | 'wicket'
  progress: number
}

const recentBallLimit = 24
const wicketsPerInnings = 10
const legalBallsPerInnings = 120
const authStorageKey = 'krikbuzz.auth'

function getStoredAuth(): AuthResponse | null {
  try {
    const stored = sessionStorage.getItem(authStorageKey)
    if (!stored) return null
    const parsed = JSON.parse(stored) as AuthResponse
    const payload = JSON.parse(atob(parsed.token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: number }
    if (!parsed.user || !parsed.token || (payload.exp && payload.exp * 1000 <= Date.now())) {
      sessionStorage.removeItem(authStorageKey)
      return null
    }
    return parsed
  } catch {
    sessionStorage.removeItem(authStorageKey)
    return null
  }
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function isOverSummary(value: unknown): value is OverSummary {
  return isObject(value)
    && typeof value.innings === 'number'
    && typeof value.over === 'number'
    && typeof value.runs === 'number'
    && typeof value.wickets === 'number'
    && typeof value.dotBalls === 'number'
    && Array.isArray(value.deliveries)
    && value.deliveries.every((delivery) => isObject(delivery)
      && typeof delivery.ball === 'number'
      && typeof delivery.batterName === 'string'
      && typeof delivery.totalRuns === 'number'
      && typeof delivery.wicket === 'boolean'
      && (delivery.dismissedBatterName === null || typeof delivery.dismissedBatterName === 'string')
      && typeof delivery.dotBall === 'boolean'
      && (delivery.extraType === null || typeof delivery.extraType === 'string'))
}

function isLiveScorecardDetails(value: unknown): value is LiveScorecardDetails {
  return isObject(value)
    && Array.isArray(value.currentBatters)
    && value.currentBatters.every((batter) => isObject(batter)
      && typeof batter.name === 'string'
      && typeof batter.runs === 'number'
      && typeof batter.ballsFaced === 'number'
      && typeof batter.fours === 'number'
      && typeof batter.sixes === 'number'
      && typeof batter.strikeRate === 'number'
      && typeof batter.onStrike === 'boolean')
    && (value.currentOver === null || isOverSummary(value.currentOver))
    && (value.lastBoundary === null || isObject(value.lastBoundary)
      && typeof value.lastBoundary.runs === 'number'
      && typeof value.lastBoundary.over === 'number'
      && typeof value.lastBoundary.ball === 'number'
      && typeof value.lastBoundary.ballsAgo === 'number')
}

function isMatchEvent(value: unknown): value is MatchEvent {
  if (!isObject(value)) return false

  if (value.type === 'ball') {
    return typeof value.seq === 'number'
      && typeof value.homeTeam === 'string'
      && typeof value.awayTeam === 'string'
      && typeof value.innings === 'number'
      && typeof value.over === 'number'
      && typeof value.ball === 'number'
      && typeof value.batterName === 'string'
      && typeof value.bowlerName === 'string'
      && typeof value.batterRuns === 'number'
      && typeof value.extras === 'number'
      && typeof value.completedRuns === 'number'
      && typeof value.totalRuns === 'number'
      && (value.extraType === null || typeof value.extraType === 'string')
      && typeof value.wicket === 'boolean'
      && (value.dismissalType === null || typeof value.dismissalType === 'string')
      && (value.dismissedBatterName === null || typeof value.dismissedBatterName === 'string')
      && typeof value.isFreeHit === 'boolean'
      && typeof value.legalDelivery === 'boolean'
      && (value.commentary === null || typeof value.commentary === 'string')
      && (value.commentarySource === undefined
        || value.commentarySource === null
        || value.commentarySource === 'ai'
        || value.commentarySource === 'ai-cache'
        || value.commentarySource === 'template')
      && (value.lastCompletedOver === undefined
        || value.lastCompletedOver === null
        || isOverSummary(value.lastCompletedOver))
      && (value.liveDetails === undefined
        || value.liveDetails === null
        || isLiveScorecardDetails(value.liveDetails))
      && typeof value.deliveredAtUtc === 'string'
  }

  if (value.type === 'commentary') {
    return typeof value.seq === 'number'
      && typeof value.commentary === 'string'
      && (value.source === undefined
        || value.source === 'ai'
        || value.source === 'ai-cache'
        || value.source === 'template')
  }

  if (value.type === 'chat') {
    return typeof value.id === 'string'
      && typeof value.name === 'string'
      && typeof value.text === 'string'
      && typeof value.createdAtUtc === 'string'
  }

  if (value.type === 'chat_deleted') {
    return typeof value.id === 'string'
  }

  if (value.type === 'leaderboard') {
    return Array.isArray(value.entries)
      && value.entries.every((entry) => isObject(entry)
        && typeof entry.rank === 'number'
        && typeof entry.name === 'string'
        && typeof entry.points === 'number'
        && typeof entry.predictions === 'number'
        && typeof entry.isCurrentUser === 'boolean')
  }

  if (value.type === 'fan_pulse') {
    return typeof value.pollId === 'string'
      && typeof value.question === 'string'
      && typeof value.innings === 'number'
      && typeof value.over === 'number'
      && typeof value.totalVotes === 'number'
      && Array.isArray(value.options)
      && value.options.every((option) => isObject(option)
        && typeof option.id === 'string'
        && typeof option.label === 'string'
        && typeof option.votes === 'number'
        && typeof option.percentage === 'number')
  }

  return false
}

function getErrorMessage(error: unknown, fallback: string): string {
  return error instanceof Error ? error.message : fallback
}

function addBallToScorecard(scorecard: Scorecard, ball: Ball): Scorecard {
  const startingScore: Scorecard = ball.innings === scorecard.innings
    ? scorecard
    : {
        innings: ball.innings,
        runs: 0,
        wickets: 0,
        legalBalls: 0,
        overs: '0.0',
        runRate: 0,
      }
  const legalBalls = startingScore.legalBalls + (ball.legalDelivery ? 1 : 0)
  const runs = startingScore.runs + ball.totalRuns

  return {
    innings: ball.innings,
    runs,
    wickets: startingScore.wickets + (ball.wicket ? 1 : 0),
    legalBalls,
    overs: `${Math.floor(legalBalls / 6)}.${legalBalls % 6}`,
    runRate: legalBalls === 0 ? 0 : Math.round((runs * 6 / legalBalls) * 100) / 100,
  }
}

function getMatchSituation(
  scorecard: Scorecard,
  homeTeam: string,
  awayTeam: string,
  firstInningsScore: number | null,
): Match['situation'] {
  const inningsNumber = (scorecard.innings - 1) % 2 + 1
  const firstScore = inningsNumber === 2 ? firstInningsScore : null
  const target = firstScore === null ? null : firstScore + 1
  const runsToWin = target === null ? null : Math.max(0, target - scorecard.runs)
  const ballsRemaining = Math.max(0, legalBallsPerInnings - scorecard.legalBalls)
  const requiredRunRate = target !== null && ballsRemaining > 0
    ? Math.round(((runsToWin ?? 0) * 6 / ballsRemaining) * 100) / 100
    : null
  const inningsComplete = scorecard.wickets >= wicketsPerInnings
    || scorecard.legalBalls >= legalBallsPerInnings
  const projectedScore = inningsNumber === 1 && !inningsComplete && scorecard.legalBalls > 0
    ? Math.round(scorecard.runs * legalBallsPerInnings / scorecard.legalBalls)
    : null
  let result: string | null = null

  if (target !== null
    && (scorecard.wickets >= wicketsPerInnings
      || scorecard.legalBalls >= legalBallsPerInnings
      || scorecard.runs >= target)) {
    if (scorecard.runs >= target) {
      const wicketsRemaining = wicketsPerInnings - scorecard.wickets
      result = wicketsRemaining > 0
        ? `${awayTeam} won by ${wicketsRemaining} wickets`
        : `${awayTeam} won the match`
    } else if (scorecard.runs === target - 1) {
      result = 'Match tied'
    } else {
      result = `${homeTeam} won by ${target - 1 - scorecard.runs} runs`
    }
  }

  return {
    inningsNumber,
    firstInningsScore: firstScore,
    target,
    runsToWin,
    ballsRemaining,
    requiredRunRate: result === null ? requiredRunRate : null,
    projectedScore: result === null ? projectedScore : null,
    result,
  }
}

function applyBallToMatch(
  match: Match,
  ball: Ball,
  liveDetails?: LiveScorecardDetails | null,
): Match {
  const homeTeam = ball.homeTeam || match.homeTeam
  const awayTeam = ball.awayTeam || match.awayTeam
  const startsNewInnings = ball.innings !== match.scorecard.innings
  const inningsNumber = (ball.innings - 1) % 2 + 1
  const firstInningsScore = inningsNumber === 2
    ? startsNewInnings
      ? match.scorecard.runs
      : match.situation.firstInningsScore
    : null
  const scorecard = addBallToScorecard(match.scorecard, ball)
  const updated = {
    ...match,
    homeTeam,
    awayTeam,
    lastSeq: ball.seq,
    scorecard,
    situation: getMatchSituation(scorecard, homeTeam, awayTeam, firstInningsScore),
    lastCompletedOver: startsNewInnings ? null : match.lastCompletedOver,
    liveDetails: liveDetails ?? match.liveDetails,
  }

  return {
    ...updated,
    ...addBallToBowlingFigures(match, ball),
  }
}

function addBallToBowlingFigures(match: Match, ball: Ball): Pick<Match, 'currentBowler' | 'bowlingFigures'> {
  if (ball.bowlerName === 'Unrecorded bowler') {
    return {
      currentBowler: match.currentBowler,
      bowlingFigures: match.bowlingFigures,
    }
  }

  const existingFigures = ball.innings === match.scorecard.innings
    ? match.bowlingFigures
    : []
  const previousFigures = existingFigures.find((figures) => figures.name === ball.bowlerName)
  const legalBalls = (previousFigures?.legalBalls ?? 0) + (ball.legalDelivery ? 1 : 0)
  const runsConceded = (previousFigures?.runsConceded ?? 0)
    + ball.batterRuns
    + (ball.extraType === 'wide' || ball.extraType === 'noBall' ? ball.extras : 0)
  const bowlerCreditedDismissal = ball.dismissalType === 'bowled'
    || ball.dismissalType === 'caught'
    || ball.dismissalType === 'lbw'
    || ball.dismissalType === 'stumped'
  const figures: BowlerFigures = {
    name: ball.bowlerName,
    legalBalls,
    overs: `${Math.floor(legalBalls / 6)}.${legalBalls % 6}`,
    runsConceded,
    wickets: (previousFigures?.wickets ?? 0) + (ball.wicket && bowlerCreditedDismissal ? 1 : 0),
  }

  return {
    currentBowler: figures,
    bowlingFigures: [
      ...existingFigures.filter((item) => item.name !== figures.name),
      figures,
    ].sort((left, right) => left.name.localeCompare(right.name)),
  }
}

function mergeBall(current: Ball[], incoming: Ball): Ball[] {
  const existingIndex = current.findIndex((ball) => ball.seq === incoming.seq)
  const next = [...current]

  if (existingIndex >= 0) {
    next[existingIndex] = { ...next[existingIndex], ...incoming }
  } else {
    next.push(incoming)
  }

  return next.sort((left, right) => left.seq - right.seq).slice(-recentBallLimit)
}

function formatDismissalType(value: string): string {
  switch (value) {
    case 'bowled': return 'Bowled'
    case 'caught': return 'Caught'
    case 'lbw': return 'LBW'
    case 'runOut': return 'Run out'
    case 'stumped': return 'Stumped'
    default: return value
  }
}

function getDeliveryStage(ball: Ball, elapsed: number, durationMs: number): DeliveryStage {
  const progress = Math.min(1, Math.max(0, elapsed / durationMs))
  const stageElapsed = progress * 2800
  if (ball.wicket) {
    if (stageElapsed < 850) {
      return {
        label: 'Appeal building',
        detail: `${ball.bowlerName} appeals for ${formatDismissalType(ball.dismissalType ?? 'wicket')}`,
        kind: 'wicket',
        progress,
      }

    }
    if (stageElapsed < 1700) {
      return {
        label: 'Wicket confirmed',
        detail: `${ball.dismissedBatterName ?? ball.batterName} has to go`,
        kind: 'reaction',
        progress,
      }
    }
    if (stageElapsed < 2450) {
      return {
        label: 'Batting change',
        detail: 'The next batter is walking in',
        kind: 'reset',
        progress,
      }
    }
  } else if (ball.batterRuns === 6) {
    if (stageElapsed < 700) {
      return {
        label: 'Ball in the air',
        detail: `${ball.batterName} launches it high`,
        kind: 'flight',
        progress,
      }
    }
    if (stageElapsed < 1500) {
      return {
        label: 'Clears the rope',
        detail: 'Six! The crowd is up',
        kind: 'reaction',
        progress,
      }
    }
    if (stageElapsed < 2300) {
      return {
        label: 'Ball retrieved',
        detail: 'Fielder brings the ball back',
        kind: 'reset',
        progress,
      }
    }
  } else if (ball.batterRuns === 4) {
    if (stageElapsed < 650) {
      return {
        label: 'Racing to the rope',
        detail: `${ball.batterName} finds the gap`,
        kind: 'flight',
        progress,
      }
    }
    if (stageElapsed < 1450) {
      return {
        label: 'Four signalled',
        detail: 'The fielder cannot cut it off',
        kind: 'reaction',
        progress,
      }
    }
    if (stageElapsed < 2300) {
      return {
        label: 'Field resetting',
        detail: 'Ball coming back to the bowler',
        kind: 'reset',
        progress,
      }
    }
  } else {
    if (stageElapsed < 750) {
      return {
        label: ball.totalRuns === 0 ? 'Ball defended' : 'Batters running',
        detail: ball.totalRuns === 0
          ? `${ball.batterName} plays it to the fielder`
          : `${ball.totalRuns} run${ball.totalRuns === 1 ? '' : 's'} in motion`,
        kind: 'flight',
        progress,
      }
    }
    if (stageElapsed < 1600) {
      return {
        label: ball.totalRuns === 0 ? 'Fielded cleanly' : 'Runs completed',
        detail: ball.totalRuns === 0
          ? `${ball.bowlerName} receives the ball`
          : 'The batters are safely home',
        kind: 'reaction',
        progress,
      }
    }
    if (stageElapsed < 2350) {
      return {
        label: 'Bowler walking back',
        detail: 'Field setting for the next ball',
        kind: 'reset',
        progress,
      }
    }
  }

  return {
    label: 'Next delivery ready',
    detail: `${ball.bowlerName} is at the top of the mark`,
    kind: 'ready',
    progress,
  }
}

function formatBallOutcome(ball: Ball): string {
  if (ball.wicket) {
    return ball.dismissalType
      ? `Wicket · ${formatDismissalType(ball.dismissalType)}`
      : 'Wicket'
  }
  if (ball.extraType === 'wide') return `Wide · ${ball.totalRuns} run${ball.totalRuns === 1 ? '' : 's'}`
  if (ball.extraType === 'noBall') return `No-ball · ${ball.totalRuns} run${ball.totalRuns === 1 ? '' : 's'}`
  if (ball.extraType === 'bye') return `Bye · ${ball.totalRuns} run${ball.totalRuns === 1 ? '' : 's'}`
  if (ball.extraType === 'legBye') return `Leg bye · ${ball.totalRuns} run${ball.totalRuns === 1 ? '' : 's'}`
  if (ball.totalRuns === 0) return 'Dot ball'
  return `${ball.totalRuns} run${ball.totalRuns === 1 ? '' : 's'}`
}

function DeliveryField({
  ball,
  stage,
  compact = false,
}: {
  ball: Ball
  stage: DeliveryStage
  compact?: boolean
}) {
  const boundary = ball.batterRuns >= 4
  const eventClass = ball.wicket
    ? 'field-wicket'
    : ball.batterRuns === 6
      ? 'field-six'
      : boundary
        ? 'field-four'
        : ''
  return (
    <div
      className={`mini-field ${eventClass} ${compact ? 'mini-field-compact' : ''}`}
      aria-hidden="true"
      data-stage={stage.kind}
    >
      <span className="field-ring" />
      <span className="field-pitch">
        <span className="field-stumps stumps-top" />
        <span className="field-stumps stumps-bottom" />
        <span className="field-batter field-batter-one" />
        <span className="field-batter field-batter-two" />
      </span>
      {!compact && Array.from({ length: 8 }, (_, index) => (
        <span className={`field-fielder fielder-${index + 1}`} key={index} />
      ))}
      <span className="field-bowler" />
      <span className="field-ball">
        <span />
      </span>
      {boundary && <span className="field-boundary-flash" />}
    </div>
  )
}

function getDeliveryMarkerLabel(delivery: OverSummary['deliveries'][number]): string {
  if (delivery.wicket) return 'W'
  if (delivery.extraType === 'wide') return `Wd${delivery.totalRuns ? `+${delivery.totalRuns}` : ''}`
  if (delivery.extraType === 'noBall') return `Nb${delivery.totalRuns ? `+${delivery.totalRuns}` : ''}`
  if (delivery.extraType === 'bye') return `B${delivery.totalRuns ? `+${delivery.totalRuns}` : ''}`
  if (delivery.extraType === 'legBye') return `Lb${delivery.totalRuns ? `+${delivery.totalRuns}` : ''}`
  return delivery.dotBall ? '•' : String(delivery.totalRuns)
}

function getDeliveryMarkerDescription(
  delivery: OverSummary['deliveries'][number],
  over: number,
): string {
  const runs = `${delivery.totalRuns} run${delivery.totalRuns === 1 ? '' : 's'}`
  const result = delivery.wicket
    ? `Wicket, ${runs}${delivery.dismissedBatterName ? `, ${delivery.dismissedBatterName} out` : ''}`
    : delivery.extraType
      ? `${delivery.extraType}, ${runs}`
      : delivery.dotBall
        ? 'Dot ball'
        : runs
  return `Over ${over}, ball ${delivery.ball}: ${result} by ${delivery.batterName}`
}

function getDeliveryMarkerClass(delivery: OverSummary['deliveries'][number]): string {
  if (delivery.wicket) return 'score-ball-marker score-ball-wicket'
  if (delivery.dotBall) return 'score-ball-marker score-ball-dot'
  if (delivery.extraType) return 'score-ball-marker score-ball-extra'
  if (delivery.totalRuns === 4 || delivery.totalRuns === 6) {
    return 'score-ball-marker score-ball-boundary'
  }
  return 'score-ball-marker'
}

function getPlayerInitials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toUpperCase())
    .join('')
}

function formatTime(value: string): string {
  const date = new Date(value)
  return Number.isNaN(date.getTime())
    ? ''
    : new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit' }).format(date)
}

function formatInningsLabel(innings: number): string {
  const inningsNumber = (innings - 1) % 2 + 1
  return `${inningsNumber === 1 ? '1st' : '2nd'} innings`
}

function App() {
  const [loadState, setLoadState] = useState<LoadState>('loading')
  const [loadError, setLoadError] = useState('')
  const [match, setMatch] = useState<Match | null>(null)
  const [balls, setBalls] = useState<Ball[]>([])
  const [leaderboard, setLeaderboard] = useState<LeaderboardEntry[]>([])
  const [leaderboardError, setLeaderboardError] = useState('')
  const [connection, setConnection] = useState<ConnectionState>('connecting')
  const [auth, setAuth] = useState<AuthResponse | null>(getStoredAuth)
  const [authOpen, setAuthOpen] = useState(false)
  const [profileOpen, setProfileOpen] = useState(false)
  const [settingsOpen, setSettingsOpen] = useState(false)
  const [resetOpen, setResetOpen] = useState(false)
  const [authMode, setAuthMode] = useState<'login' | 'signup'>('login')
  const [authName, setAuthName] = useState('')
  const [authEmail, setAuthEmail] = useState('')
  const [authPassword, setAuthPassword] = useState('')
  const [authBusy, setAuthBusy] = useState(false)
  const [authError, setAuthError] = useState('')
  const [authMessage, setAuthMessage] = useState('')
  const [displayNameAvailable, setDisplayNameAvailable] = useState<boolean | null>(null)
  const [displayNameChecking, setDisplayNameChecking] = useState(false)
  const [signupPending, setSignupPending] = useState<SignupPendingResponse | null>(null)
  const [signupCode, setSignupCode] = useState('')
  const [emailTouched, setEmailTouched] = useState(false)
  const [profileName, setProfileName] = useState('')
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [profileBusy, setProfileBusy] = useState(false)
  const [profileError, setProfileError] = useState('')
  const [profileMessage, setProfileMessage] = useState('')
  const [verificationCode, setVerificationCode] = useState('')
  const [verificationPending, setVerificationPending] = useState(false)
  const [newEmail, setNewEmail] = useState('')
  const [emailChangeCode, setEmailChangeCode] = useState('')
  const [emailChangePending, setEmailChangePending] = useState(false)
  const [resetEmail, setResetEmail] = useState('')
  const [resetCode, setResetCode] = useState('')
  const [resetPassword, setResetPassword] = useState('')
  const [resetCodeSent, setResetCodeSent] = useState(false)
  const [resetBusy, setResetBusy] = useState(false)
  const [resetError, setResetError] = useState('')
  const [resetMessage, setResetMessage] = useState('')
  const [bucket, setBucket] = useState<PredictionBucket>('0-5')
  const [predictionMarkets, setPredictionMarkets] = useState<PredictionMarket[]>([])
  const [activeMarketId, setActiveMarketId] = useState('next-over')
  const [marketSelection, setMarketSelection] = useState('')
  const [prediction, setPrediction] = useState<PredictionResponse | null>(null)
  const [predictionBusy, setPredictionBusy] = useState(false)
  const [predictionMessage, setPredictionMessage] = useState('')
  const [predictionError, setPredictionError] = useState('')
  const [predictionsOpen, setPredictionsOpen] = useState(false)
  const [fanHubTab, setFanHubTab] = useState<'overview' | 'calls' | 'pulse' | 'innings'>('overview')
  const [predictionHistory, setPredictionHistory] = useState<PredictionResponse[]>([])
  const [fanStats, setFanStats] = useState<FanStats | null>(null)
  const [pulseHistory, setPulseHistory] = useState<FanPulseHistory[]>([])
  const [inningsSummaries, setInningsSummaries] = useState<InningsSummary[]>([])
  const [fanHubMessage, setFanHubMessage] = useState('')
  const [predictionHistoryLoading, setPredictionHistoryLoading] = useState(false)
  const [predictionHistoryError, setPredictionHistoryError] = useState('')
  const [fanPulse, setFanPulse] = useState<FanPulseResponse | null>(null)
  const [fanPulseBusy, setFanPulseBusy] = useState(false)
  const [fanPulseError, setFanPulseError] = useState('')
  const [question, setQuestion] = useState('')
  const [answer, setAnswer] = useState('')
  const [askBusy, setAskBusy] = useState(false)
  const [askError, setAskError] = useState('')
  const [voiceListening, setVoiceListening] = useState(false)
  const [voiceSupported] = useState(() => {
    const voiceWindow = window as typeof window & {
      SpeechRecognition?: unknown
      webkitSpeechRecognition?: unknown
    }
    return Boolean(
      (Boolean(navigator.mediaDevices?.getUserMedia) && typeof MediaRecorder !== 'undefined')
      || voiceWindow.SpeechRecognition
      || voiceWindow.webkitSpeechRecognition)
  })
  const [chatText, setChatText] = useState('')
  const [chatMessages, setChatMessages] = useState<ChatMessage[]>([])
  const [chatBusy, setChatBusy] = useState(false)
  const [chatError, setChatError] = useState('')
  const [askOpen, setAskOpen] = useState(false)
  const [matchAlertsEnabled, setMatchAlertsEnabled] = useState(false)
  const [pushSubscribed, setPushSubscribed] = useState(false)
  const [pushBusy, setPushBusy] = useState(false)
  const [pushError, setPushError] = useState('')
  const [pushSupported] = useState(() => (
    'serviceWorker' in navigator
    && 'PushManager' in window
    && 'Notification' in window
  ))
  const [liveAlert, setLiveAlert] = useState<MatchAlert | null>(null)
  const [readAnswersAloud, setReadAnswersAloud] = useState(() => (
    localStorage.getItem('krikbuzz.readAnswersAloud') !== 'false'
  ))
  const [answerSpeaking, setAnswerSpeaking] = useState(false)
  const speechSupported = 'speechSynthesis' in window && 'SpeechSynthesisUtterance' in window
  const [showStickyScorebar, setShowStickyScorebar] = useState(false)
  const [deliveryPace, setDeliveryPace] = useState<DeliveryPace>('fast')
  const [deliveryBeat, setDeliveryBeat] = useState<{ seq: number; startedAt: number } | null>(null)
  const [deliveryClock, setDeliveryClock] = useState(() => performance.now())
  const lastSeqRef = useRef(0)
  const scoredSeqRef = useRef(0)
  const pendingCommentariesRef = useRef(new Map<number, {
    commentary: string
    source: CommentarySource
  }>())
  const scorecardRef = useRef<HTMLDivElement>(null)
  const askQuestionRef = useRef<HTMLInputElement>(null)
  const askLauncherRef = useRef<HTMLButtonElement>(null)
  const wasAskOpenRef = useRef(false)
  const profileMenuRef = useRef<HTMLDivElement>(null)
  const audioContextRef = useRef<AudioContext | null>(null)
  const matchAlertsEnabledRef = useRef(matchAlertsEnabled)
  const alertTimerRef = useRef<number | null>(null)
  const announcementTimerRef = useRef<number | null>(null)
  const authDialogRef = useRef<HTMLDivElement>(null)
  const authLauncherRef = useRef<HTMLButtonElement>(null)
  const authNameRef = useRef<HTMLInputElement>(null)
  const authEmailRef = useRef<HTMLInputElement>(null)
  const wasAuthOpenRef = useRef(false)

  const matchId = match?.id
  const latestBall = balls[balls.length - 1]
  const currentOver = match?.liveDetails.currentOver ?? null
  const lastCompletedOver = match?.lastCompletedOver ?? null
  const isFan = auth?.user.role === 'fan'
  const activeMarket = predictionMarkets.find((market) => market.id === activeMarketId)
  const activeMarketPrediction = activeMarket
    ? predictionHistory.find((item) =>
      item.market === activeMarket.id
      && item.innings === activeMarket.inns
      && item.over === activeMarket.lockAtOver)
    : undefined
  const activeMarketLocked = Boolean(activeMarket?.locked || activeMarketPrediction)
  const activeMatchId = 'demo'
  const deliveryStageDuration = 2800
  const isAdmin = auth?.user.role === 'admin'
  const battingTeam = match
    ? (match.scorecard.innings % 2 === 1 ? match.homeTeam : match.awayTeam)
    : ''
  const bowlingTeam = match
    ? (match.scorecard.innings % 2 === 1 ? match.awayTeam : match.homeTeam)
    : ''
  const deliveryStage = latestBall && deliveryBeat?.seq === latestBall.seq
    ? getDeliveryStage(latestBall, deliveryClock - deliveryBeat.startedAt, deliveryStageDuration)
    : latestBall
      ? getDeliveryStage(latestBall, deliveryStageDuration, deliveryStageDuration)
      : null

  useEffect(() => {
    if (!deliveryBeat) return
    const interval = window.setInterval(() => setDeliveryClock(performance.now()), 100)
    return () => window.clearInterval(interval)
  }, [deliveryBeat])
  useEffect(() => {
    matchAlertsEnabledRef.current = matchAlertsEnabled
  }, [matchAlertsEnabled])

  useEffect(() => {
    if (!auth || !pushSupported) return
    let active = true
    void navigator.serviceWorker.ready
      .then((registration) => registration.pushManager.getSubscription())
      .then((subscription) => {
        if (active) setPushSubscribed(Boolean(subscription))
      })
      .catch(() => {
        if (active) setPushSubscribed(false)
      })
    return () => {
      active = false
    }
  }, [auth, pushSupported])

  useEffect(() => () => {
    if (alertTimerRef.current !== null) window.clearTimeout(alertTimerRef.current)
    if (announcementTimerRef.current !== null) window.clearTimeout(announcementTimerRef.current)
    window.speechSynthesis?.cancel()
    void audioContextRef.current?.close()
  }, [])

  useEffect(() => {
    if (!profileOpen) return
    const closeProfileMenu = (event: PointerEvent) => {
      if (!profileMenuRef.current?.contains(event.target as Node)) setProfileOpen(false)
    }
    window.addEventListener('pointerdown', closeProfileMenu)
    return () => window.removeEventListener('pointerdown', closeProfileMenu)
  }, [profileOpen])

  useEffect(() => {
    if (authMode !== 'signup' || authName.trim().length === 0) {
      return
    }

    const controller = new AbortController()
    const timer = window.setTimeout(async () => {
      setDisplayNameChecking(true)
      try {
        const response = await apiRequest<{ available: boolean }>(
          `/api/auth/display-name-availability?name=${encodeURIComponent(authName.trim())}`,
          { signal: controller.signal },
        )
        if (!controller.signal.aborted) setDisplayNameAvailable(response.available)
      } catch (error) {
        if (!(error instanceof DOMException && error.name === 'AbortError')) {
          setDisplayNameAvailable(null)
        }
      } finally {
        if (!controller.signal.aborted) setDisplayNameChecking(false)
      }
    }, 350)

    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [authMode, authName])

  useEffect(() => {
    const scorecard = scorecardRef.current
    if (!scorecard) return

    const observer = new IntersectionObserver((entries) => {
      const [entry] = entries
      if (entry) setShowStickyScorebar(!entry.isIntersecting)
    })
    observer.observe(scorecard)

    return () => observer.disconnect()
  }, [loadState])

  useEffect(() => {
    if (askOpen) {
      askQuestionRef.current?.focus({ preventScroll: true })
    } else if (wasAskOpenRef.current) {
      askLauncherRef.current?.focus({ preventScroll: true })
    }

    wasAskOpenRef.current = askOpen
  }, [askOpen])

  useEffect(() => {
    const closeAuthOnEscape = (event: globalThis.KeyboardEvent) => {
      if (event.key === 'Escape') setAuthOpen(false)
    }

    if (authOpen) {
      const focusTarget = authMode === 'signup' ? authNameRef.current : authEmailRef.current
      focusTarget?.focus({ preventScroll: true })
      document.body.classList.add('modal-open')
      window.addEventListener('keydown', closeAuthOnEscape)
    } else {
      document.body.classList.remove('modal-open')
      if (wasAuthOpenRef.current) authLauncherRef.current?.focus({ preventScroll: true })
    }

    wasAuthOpenRef.current = authOpen
    return () => {
      document.body.classList.remove('modal-open')
      window.removeEventListener('keydown', closeAuthOnEscape)
    }
  }, [authMode, authOpen])

  useEffect(() => {
    if (!settingsOpen && !resetOpen && !predictionsOpen) return
    document.body.classList.add('modal-open')
    const closeSettings = (event: globalThis.KeyboardEvent) => {
      if (event.key === 'Escape') {
        setSettingsOpen(false)
        setResetOpen(false)
        setPredictionsOpen(false)
      }
    }
    window.addEventListener('keydown', closeSettings)
    return () => {
      document.body.classList.remove('modal-open')
      window.removeEventListener('keydown', closeSettings)
    }
  }, [predictionsOpen, resetOpen, settingsOpen])

  useEffect(() => {
    let active = true

    async function loadMatchCentre() {
      setLoadState('loading')
      setLoadError('')
      setMatch(null)
      try {
        const [matches, recent, chatHistory] = await Promise.all([
          apiRequest<Match[]>('/api/matches'),
          apiRequest<{ balls: Ball[] }>(`/api/matches/${activeMatchId}/balls/recent?limit=${recentBallLimit}`),
          apiRequest<ChatMessage[]>(`/api/matches/${activeMatchId}/chat?limit=50`),
        ])
        const demoMatch = matches.find((item) => item.id === activeMatchId)
        if (!demoMatch) {
          throw new Error('The selected demo match is not available yet.')
        }

        const orderedBalls = [...recent.balls].sort((left, right) => left.seq - right.seq)
        let loadedMatch = demoMatch
        let scoredSequence = demoMatch.lastSeq
        for (const ball of orderedBalls) {
          if (ball.seq > scoredSequence) {
            loadedMatch = applyBallToMatch(loadedMatch, ball)
            scoredSequence = ball.seq
          }
        }

        if (!active) return
        const latestSequence = Math.max(
          demoMatch.lastSeq,
          orderedBalls[orderedBalls.length - 1]?.seq ?? 0,
        )
        lastSeqRef.current = demoMatch.lastSeq
        scoredSeqRef.current = scoredSequence
        setBalls(orderedBalls)
        setChatMessages(chatHistory)
        setMatch({ ...loadedMatch, lastSeq: latestSequence })
        const lastBall = orderedBalls[orderedBalls.length - 1]
        if (lastBall) {
          const startedAt = performance.now()
          setDeliveryBeat({ seq: lastBall.seq, startedAt })
          setDeliveryClock(startedAt)
        }
        setLoadState('ready')
      } catch (error) {
        if (!active) return
        setLoadError(getErrorMessage(error, 'Could not load the live match.'))
        setLoadState('error')
      }
    }

    void loadMatchCentre()
    return () => {
      active = false
    }
  }, [activeMatchId])

  useEffect(() => {
    if (!matchId) return
    let active = true
    let reconnectTimer: number | undefined
    let socket: WebSocket | null = null

    const connect = () => {
      if (!active) return
      setConnection(lastSeqRef.current === 0 ? 'connecting' : 'reconnecting')
      const url = `${WS_BASE}/ws?matchId=${encodeURIComponent(matchId)}&since=${lastSeqRef.current}`
      socket = new WebSocket(url)

      socket.onopen = () => {
        if (active) setConnection('connected')
      }

      socket.onmessage = (event: MessageEvent<string>) => {
        let parsed: unknown
        try {
          parsed = JSON.parse(event.data)
        } catch {
          return
        }
        if (!isMatchEvent(parsed)) return
        const message = parsed

        if (message.type === 'ball') {
          lastSeqRef.current = Math.max(lastSeqRef.current, message.seq)
          const pendingCommentary = pendingCommentariesRef.current.get(message.seq)
          if (pendingCommentary) pendingCommentariesRef.current.delete(message.seq)
          setBalls((current) => mergeBall(
            current,
            pendingCommentary
              ? {
                  ...message,
                  commentary: pendingCommentary.commentary,
                  commentarySource: pendingCommentary.source,
                }
              : message,
          ))
          if (message.seq > scoredSeqRef.current) {
            notifyLiveBall(message)
            scoredSeqRef.current = message.seq
            const startedAt = performance.now()
            setDeliveryBeat({ seq: message.seq, startedAt })
            setDeliveryClock(startedAt)
          }
          setMatch((current) => {
            if (!current) return current

            let updated = message.seq > current.lastSeq
              ? applyBallToMatch(current, message, message.liveDetails)
              : current
            if (message.liveDetails) {
              updated = { ...updated, liveDetails: message.liveDetails }
            }
            if (message.lastCompletedOver) {
              updated = { ...updated, lastCompletedOver: message.lastCompletedOver }
            }
            return updated
          })
        } else if (message.type === 'commentary') {
          const source = message.source ?? 'ai'
          setBalls((current) => {
            if (!current.some((ball) => ball.seq === message.seq)) {
              pendingCommentariesRef.current.set(message.seq, { commentary: message.commentary, source })
              return current
            }
            return current.map((ball) => ball.seq === message.seq
              ? { ...ball, commentary: message.commentary, commentarySource: source }
              : ball)
          })
        } else if (message.type === 'chat') {
          setChatMessages((current) => current.some((item) => item.id === message.id)
            ? current
            : [...current, message].slice(-40))
        } else if (message.type === 'chat_deleted') {
          setChatMessages((current) => current.filter((item) => item.id !== message.id))
        } else if (message.type === 'leaderboard') {
          setLeaderboard(message.entries)
          setLeaderboardError('')
          if (auth?.token) {
            void apiRequest<LeaderboardEntry[]>(
              `/api/matches/${encodeURIComponent(matchId)}/leaderboard`,
              {},
              auth.token,
            ).then(setLeaderboard).catch(() => undefined)
          }
        } else if (message.type === 'fan_pulse') {
          setFanPulse((current) => current?.pollId === message.pollId
            ? { ...message, currentUserOption: current.currentUserOption }
            : current)
        }
      }

      socket.onerror = () => socket?.close()
      socket.onclose = () => {
        if (!active) return
        setConnection('reconnecting')
        reconnectTimer = window.setTimeout(connect, 2000)
      }
    }

    connect()
    return () => {
      active = false
      if (reconnectTimer !== undefined) window.clearTimeout(reconnectTimer)
      socket?.close()
    }
  }, [auth?.token, matchId])

  useEffect(() => {
    if (!matchId) return
    let active = true
    const loadPulse = async () => {
      try {
        const response = await apiRequest<FanPulseResponse>(
          `/api/matches/${encodeURIComponent(matchId)}/pulse`,
          {},
          auth?.token,
        )
        if (active) {
          setFanPulse(response)
          setFanPulseError('')
        }
      } catch (error) {
        if (active) setFanPulseError(getErrorMessage(error, 'Fan pulse is unavailable.'))
      }
    }
    void loadPulse()
    return () => {
      active = false
    }
  }, [auth?.token, latestBall?.over, latestBall?.innings, matchId])

  useEffect(() => {
    if (!matchId) return
    let active = true
    const refreshMarkets = async () => {
      try {
        const rows = await apiRequest<PredictionMarket[]>(
          `/api/matches/${encodeURIComponent(matchId)}/predictions/markets`,
        )
        if (!active) return
        setPredictionMarkets(rows)
        setActiveMarketId((current) => rows.some((market) => market.id === current)
          ? current
          : rows[0]?.id ?? 'next-over')
      } catch {
        if (active) setPredictionMarkets([])
      }
    }
    void refreshMarkets()
    const interval = window.setInterval(() => void refreshMarkets(), 15000)
    return () => {
      active = false
      window.clearInterval(interval)
    }
  }, [latestBall?.seq, matchId])

  useEffect(() => {
    if (!matchId || !auth?.token || !isFan) return
    let active = true
    void apiRequest<PredictionResponse[]>(
      `/api/matches/${encodeURIComponent(matchId)}/predictions`,
      {},
      auth.token,
    ).then((history) => {
      if (active) setPredictionHistory(history)
    }).catch((error) => {
      if (active) {
        setPredictionHistoryError(getErrorMessage(error, 'Could not load your prediction locks.'))
      }
    })
    return () => {
      active = false
    }
  }, [auth?.token, isFan, matchId])

  useEffect(() => {
    if (!matchId) return
    let active = true

    const refreshLeaderboard = async () => {
      try {
        const rows = await apiRequest<LeaderboardEntry[]>(
          `/api/matches/${encodeURIComponent(matchId)}/leaderboard`,
          {},
          auth?.token,
        )
        if (active) {
          setLeaderboard(rows)
          setLeaderboardError('')
        }
      } catch (error) {
        if (active) setLeaderboardError(getErrorMessage(error, 'Leaderboard is unavailable.'))
      }
    }

    void refreshLeaderboard()
    const interval = window.setInterval(() => void refreshLeaderboard(), 60000)
    return () => {
      active = false
      window.clearInterval(interval)
    }
  }, [auth?.token, matchId])

  async function submitAuth(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setAuthBusy(true)
    setAuthError('')
    setAuthMessage('')
    try {
      const response = await apiRequest<AuthResponse | SignupPendingResponse>(
        `/api/auth/${authMode === 'signup' ? 'signup' : 'login'}`,
        {
          method: 'POST',
          body: JSON.stringify(authMode === 'signup'
            ? { email: authEmail, password: authPassword, name: authName }
            : { email: authEmail, password: authPassword }),
        },
      )
      if ('verificationRequired' in response) {
        setSignupPending(response)
        setSignupCode('')
        setAuthMessage(response.message)
        return
      }
      setAuth(response)
      sessionStorage.setItem(authStorageKey, JSON.stringify(response))
      setAuthPassword('')
      setAuthMessage(`Welcome, ${response.user.name}.`)
      setAuthOpen(false)
    } catch (error) {
      setAuthError(getErrorMessage(error, 'Could not sign you in.'))
    } finally {
      setAuthBusy(false)
    }
  }

  async function toggleMatchAlerts() {
    if (matchAlertsEnabled) {
      disableMatchAlerts()
      return
    }

    try {
      if (!audioContextRef.current) audioContextRef.current = new AudioContext()
      await audioContextRef.current.resume()
    } catch {
      setLiveAlert({
        kind: 'boundary',
        headline: 'VISUAL ALERTS ON',
        message: 'Sound is unavailable in this browser, but match effects are still enabled.',
        over: 'READY',
      })
    }
    if ('Notification' in window && Notification.permission === 'default') {
      await Notification.requestPermission()
    }
    matchAlertsEnabledRef.current = true
    setMatchAlertsEnabled(true)
  }

  function disableMatchAlerts() {
    matchAlertsEnabledRef.current = false
    setMatchAlertsEnabled(false)
    if (alertTimerRef.current !== null) window.clearTimeout(alertTimerRef.current)
    if (announcementTimerRef.current !== null) window.clearTimeout(announcementTimerRef.current)
    alertTimerRef.current = null
    announcementTimerRef.current = null
    setLiveAlert(null)
    window.speechSynthesis?.cancel()
  }

  function urlBase64ToUint8Array(value: string) {
    const padded = `${value}${'='.repeat((4 - value.length % 4) % 4)}`
    const base64 = padded.replace(/-/g, '+').replace(/_/g, '/')
    const binary = atob(base64)
    return Uint8Array.from(binary, (character) => character.charCodeAt(0))
  }

  async function toggleWicketPush() {
    if (!auth || !matchId || !isFan || !pushSupported) return
    setPushBusy(true)
    setPushError('')
    try {
      const registration = await navigator.serviceWorker.ready
      const existing = await registration.pushManager.getSubscription()
      if (existing) {
        const endpoint = existing.endpoint
        await apiRequest(
          `/api/push/subscriptions/${encodeURIComponent(matchId)}`,
          { method: 'DELETE', body: JSON.stringify({ endpoint }) },
          auth.token,
        )
        await existing.unsubscribe()
        setPushSubscribed(false)
        return
      }

      const permission = await Notification.requestPermission()
      if (permission !== 'granted') {
        setPushError('Notification permission was not granted.')
        return
      }
      const { publicKey } = await apiRequest<{ publicKey: string }>('/api/push/public-key')
      const subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: urlBase64ToUint8Array(publicKey),
      })
      const json = subscription.toJSON()
      await apiRequest(
        `/api/push/subscriptions/${encodeURIComponent(matchId)}`,
        {
          method: 'POST',
          body: JSON.stringify({
            endpoint: subscription.endpoint,
            p256dh: json.keys?.p256dh,
            auth: json.keys?.auth,
          }),
        },
        auth.token,
      )
      setPushSubscribed(true)
    } catch (error) {
      setPushError(getErrorMessage(error, 'Could not enable wicket notifications.'))
    } finally {
      setPushBusy(false)
    }
  }

  function notifyLiveBall(ball: Ball) {
    if (!matchAlertsEnabledRef.current) return
    const kind = ball.wicket ? 'wicket' : ball.batterRuns >= 4 ? 'boundary' : null
    if (!kind) return

    const title = kind === 'wicket'
      ? `Wicket! ${ball.bowlerName}`
      : ball.batterRuns === 6
        ? `Six by ${ball.batterName}!`
        : `Four by ${ball.batterName}!`
    const message = kind === 'wicket'
      ? `${ball.bowlerName} takes the wicket of ${ball.dismissedBatterName ?? ball.batterName}${ball.dismissalType ? ` (${formatDismissalType(ball.dismissalType)})` : ''}`
      : `${ball.batterRuns} runs for ${ball.batterName} · ${ball.over}.${ball.ball}`
    setLiveAlert({
      kind,
      headline: kind === 'wicket'
        ? 'WICKET!'
        : ball.batterRuns === 6
          ? 'SIX!'
          : 'FOUR!',
      message,
      over: `${ball.over}.${ball.ball}`,
    })
    if (alertTimerRef.current !== null) window.clearTimeout(alertTimerRef.current)
    alertTimerRef.current = window.setTimeout(() => setLiveAlert(null), 5400)
    playAlertSound(kind)
    announceLiveAlert(ball, kind)
    navigator.vibrate?.(kind === 'wicket' ? [120, 70, 180] : [90, 50, 90])
    if (
      'Notification' in window
      && Notification.permission === 'granted'
      && document.visibilityState === 'hidden'
    ) {
      new Notification(`${title} · Krikbuzz Live`, {
        body: message,
        tag: `krikbuzz-${ball.seq}`,
        silent: false,
        icon: '/favicon.svg',
        badge: '/favicon.svg',
        requireInteraction: kind === 'wicket',
      })
    }
  }

  function playAlertSound(kind: MatchAlert['kind']) {
    const context = audioContextRef.current
    if (!context || context.state !== 'running') return
    const master = context.createGain()
    const compressor = context.createDynamicsCompressor()
    master.gain.value = 0.68
    master.connect(compressor)
    compressor.connect(context.destination)

    const chord = kind === 'wicket'
      ? [146.83, 174.61, 220]
      : [261.63, 329.63, 392, 523.25]
    chord.forEach((frequency, index) => {
      playAlertTone(context, master, frequency, index * 0.075, 0.26, 'sawtooth', 0.18)
    })

    const fanfare = kind === 'wicket'
      ? [220, 164.81, 123.47, 164.81]
      : [523.25, 659.25, 783.99, 1046.5, 783.99, 1046.5]
    fanfare.forEach((frequency, index) => {
      playAlertTone(
        context,
        master,
        frequency,
        0.14 + index * (kind === 'wicket' ? 0.16 : 0.1),
        kind === 'wicket' ? 0.28 : 0.2,
        kind === 'wicket' ? 'square' : 'triangle',
        kind === 'wicket' ? 0.16 : 0.22,
      )
    })

    for (let index = 0; index < 3; index += 1) {
      playCrowdHit(context, master, index * 0.19)
    }
  }

  function playAlertTone(
    context: AudioContext,
    destination: AudioNode,
    frequency: number,
    delay: number,
    duration: number,
    type: OscillatorType,
    volume: number,
  ) {
    const start = context.currentTime + delay
    const oscillator = context.createOscillator()
    const gain = context.createGain()
    oscillator.type = type
    oscillator.frequency.setValueAtTime(frequency, start)
    gain.gain.setValueAtTime(0.0001, start)
    gain.gain.exponentialRampToValueAtTime(volume, start + 0.018)
    gain.gain.exponentialRampToValueAtTime(0.0001, start + duration)
    oscillator.connect(gain)
    gain.connect(destination)
    oscillator.start(start)
    oscillator.stop(start + duration + 0.03)
  }

  function playCrowdHit(context: AudioContext, destination: AudioNode, delay: number) {
    const sampleCount = Math.floor(context.sampleRate * 0.12)
    const buffer = context.createBuffer(1, sampleCount, context.sampleRate)
    const samples = buffer.getChannelData(0)
    for (let index = 0; index < sampleCount; index += 1) {
      samples[index] = (Math.random() * 2 - 1) * (1 - index / sampleCount)
    }
    const source = context.createBufferSource()
    const filter = context.createBiquadFilter()
    const gain = context.createGain()
    const start = context.currentTime + delay
    filter.type = 'bandpass'
    filter.frequency.value = 1150
    filter.Q.value = 0.7
    gain.gain.setValueAtTime(0.0001, start)
    gain.gain.exponentialRampToValueAtTime(0.16, start + 0.008)
    gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.12)
    source.buffer = buffer
    source.connect(filter)
    filter.connect(gain)
    gain.connect(destination)
    source.start(start)
  }

  function announceLiveAlert(ball: Ball, kind: MatchAlert['kind']) {
    if (!('speechSynthesis' in window) || !('SpeechSynthesisUtterance' in window)) return
    const text = kind === 'wicket'
      ? ball.dismissalType === 'runOut'
        ? `Wicket! ${ball.dismissedBatterName ?? ball.batterName} is run out!`
        : `Wicket! ${ball.bowlerName} ${formatDismissalType(ball.dismissalType ?? 'wicket').toLowerCase()} ${ball.dismissedBatterName ?? ball.batterName}!`
      : `${ball.batterRuns === 6 ? 'That is a massive six' : 'Four runs'} by ${ball.batterName}! What a shot!`
    if (announcementTimerRef.current !== null) window.clearTimeout(announcementTimerRef.current)
    announcementTimerRef.current = window.setTimeout(() => {
      if (!matchAlertsEnabledRef.current) return
      window.speechSynthesis.cancel()
      const utterance = new SpeechSynthesisUtterance(text)
      const voices = window.speechSynthesis.getVoices()
      utterance.voice = voices.find((voice) => voice.lang.toLowerCase() === 'en-in')
        ?? voices.find((voice) => voice.lang.toLowerCase().startsWith('en'))
        ?? null
      utterance.lang = utterance.voice?.lang ?? 'en-IN'
      utterance.rate = 0.88
      utterance.pitch = kind === 'wicket' ? 0.82 : 1.18
      utterance.volume = 1
      window.speechSynthesis.speak(utterance)
      announcementTimerRef.current = null
    }, 850)
  }

  async function confirmSignup(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!signupPending) return

    setAuthBusy(true)
    setAuthError('')
    try {
      const response = await apiRequest<AuthResponse>(
        '/api/auth/signup/confirm',
        {
          method: 'POST',
          body: JSON.stringify({
            email: signupPending.user.email,
            password: authPassword,
            code: signupCode,
          }),
        },
      )
      setAuth(response)
      sessionStorage.setItem(authStorageKey, JSON.stringify(response))
      setSignupPending(null)
      setSignupCode('')
      setAuthPassword('')
      setAuthOpen(false)
      setAuthMessage(`Email verified. Welcome, ${response.user.name}.`)
    } catch (error) {
      setAuthError(getErrorMessage(error, 'Could not verify your email.'))
    } finally {
      setAuthBusy(false)
    }
  }

  async function resendSignupCode() {
    if (!signupPending) return
    setAuthBusy(true)
    setAuthError('')
    try {
      await apiRequest(
        '/api/account/email/verification',
        { method: 'POST' },
        signupPending.token,
      )
      setAuthMessage('A fresh verification code was sent to your email.')
    } catch (error) {
      setAuthError(getErrorMessage(error, 'Could not resend the code.'))
    } finally {
      setAuthBusy(false)
    }
  }

  async function submitPrediction(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!match || !auth || !isFan || !activeMarket || activeMarketLocked) return
    const selection = activeMarket.id === 'next-over' ? bucket : marketSelection
    if (!selection) return

    setPredictionBusy(true)
    setPredictionMessage('')
    setPredictionError('')
    try {
      const submitForMarket = (market: PredictionMarket) => apiRequest<PredictionResponse>(
        `/api/matches/${encodeURIComponent(match.id)}/predictions`,
        {
          method: 'POST',
          body: JSON.stringify({
            innings: market.inns,
            over: market.lockAtOver,
            bucket: market.id === 'next-over' ? selection : '',
            market: market.id,
            selection,
          }),
        },
        auth.token,
      )
      let market = activeMarket
      let movedToNewTarget = false
      const freshMarkets = await apiRequest<PredictionMarket[]>(
        `/api/matches/${encodeURIComponent(match.id)}/predictions/markets`,
      )
      setPredictionMarkets(freshMarkets)
      const freshMarket = freshMarkets.find((candidate) => candidate.id === activeMarket.id)
      if (!freshMarket) {
        throw new Error('This prediction market is no longer available.')
      }
      if (
        freshMarket.inns !== market.inns
        || freshMarket.lockAtOver !== market.lockAtOver
      ) {
        movedToNewTarget = true
      }
      market = freshMarket
      if (market.locked || !market.options.some((option) => option.value === selection)) {
        throw new Error('This prediction market locked or changed. Choose a fresh option.')
      }

      let response: PredictionResponse
      try {
        response = await submitForMarket(market)
      } catch (error) {
        if (!(error instanceof ApiRequestError) || error.status !== 409) throw error
        const latestMarkets = await apiRequest<PredictionMarket[]>(
          `/api/matches/${encodeURIComponent(match.id)}/predictions/markets`,
        )
        setPredictionMarkets(latestMarkets)
        const latestMarket = latestMarkets.find((candidate) => candidate.id === activeMarket.id)
        if (
          !latestMarket
          || latestMarket.locked
          || !latestMarket.options.some((option) => option.value === selection)
          || (latestMarket.inns === market.inns && latestMarket.lockAtOver === market.lockAtOver)
        ) {
          throw error
        }
        market = latestMarket
        movedToNewTarget = true
        response = await submitForMarket(market)
      }
      setPrediction(response)
      setPredictionHistory((current) => [response, ...current])
      setPredictionMessage(
        movedToNewTarget
          ? `The over changed. Your ${selection} call is now locked for ${market.label}, over ${market.lockAtOver}.`
          : `Your ${selection} call is locked in for ${market.label}.`,
      )
    } catch (error) {
      setPredictionError(getErrorMessage(error, 'Could not submit your prediction.'))
    } finally {
      setPredictionBusy(false)
    }

  }

  async function voteFanPulse(option: string) {
    if (!matchId || !isFan || !auth || fanPulse?.currentUserOption) return
    setFanPulseBusy(true)
    setFanPulseError('')
    try {
      const response = await apiRequest<FanPulseResponse>(
        `/api/matches/${encodeURIComponent(matchId)}/pulse`,
        { method: 'POST', body: JSON.stringify({ option }) },
        auth.token,
      )
      setFanPulse(response)
    } catch (error) {
      setFanPulseError(getErrorMessage(error, 'Could not submit your fan pulse vote.'))
    } finally {
      setFanPulseBusy(false)
    }
  }

  async function loadFanHub() {
    if (!matchId) return
    setPredictionHistoryLoading(true)
    setPredictionHistoryError('')
    try {
      const publicRequests = Promise.all([
        apiRequest<FanPulseHistory[]>(`/api/matches/${encodeURIComponent(matchId)}/fan/pulse-history`),
        apiRequest<InningsSummary[]>(`/api/matches/${encodeURIComponent(matchId)}/fan/innings-summaries`),
      ])
      if (auth) {
        const [history, stats, publicData] = await Promise.all([
          apiRequest<PredictionResponse[]>(
            `/api/matches/${encodeURIComponent(matchId)}/predictions`,
            {},
            auth.token,
          ),
          apiRequest<FanStats>(
            `/api/matches/${encodeURIComponent(matchId)}/fan/stats`,
            {},
            auth.token,
          ),
          publicRequests,
        ])
        setPredictionHistory(history)
        setFanStats(stats)
        setPulseHistory(publicData[0])
        setInningsSummaries(publicData[1])
      } else {
        const publicData = await publicRequests
        setPulseHistory(publicData[0])
        setInningsSummaries(publicData[1])
      }
    } catch (error) {
      setPredictionHistoryError(getErrorMessage(error, 'Could not load fan activity.'))
    } finally {
      setPredictionHistoryLoading(false)
    }
  }

  function openPredictions() {
    setProfileOpen(false)
    setPredictionsOpen(true)
    setFanHubTab('overview')
    void loadFanHub()
  }

  async function shareText(title: string, text: string) {
    setFanHubMessage('')
    try {
      if (navigator.share) {
        await navigator.share({ title, text, url: window.location.href })
        setFanHubMessage('Shared successfully.')
      } else {
        await navigator.clipboard.writeText(`${text}\n${window.location.href}`)
        setFanHubMessage('Copied to clipboard.')
      }
    } catch (error) {
      if (error instanceof DOMException && error.name === 'AbortError') return
      setFanHubMessage('Sharing is unavailable. Copy the score text manually.')
    }
  }

  useEffect(() => {
    if (!predictionsOpen || !matchId || !auth?.token) return
    const interval = window.setInterval(() => {
      void apiRequest<PredictionResponse[]>(
        `/api/matches/${encodeURIComponent(matchId)}/predictions`,
        {},
        auth.token,
      ).then(setPredictionHistory).catch((error) => {
        setPredictionHistoryError(getErrorMessage(error, 'Could not refresh your predictions.'))
      })
    }, 15000)
    return () => window.clearInterval(interval)
  }, [auth?.token, matchId, predictionsOpen])

  async function submitQuestion(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await askQuestionText(question)
  }

  function speakAnswer(text: string) {
    if (!speechSupported || !text.trim()) return

    window.speechSynthesis.cancel()
    const utterance = new SpeechSynthesisUtterance(text)
    const voices = window.speechSynthesis.getVoices()
    utterance.voice = voices.find((voice) => voice.lang.toLowerCase() === 'en-in')
      ?? voices.find((voice) => voice.lang.toLowerCase().startsWith('en'))
      ?? null
    utterance.lang = utterance.voice?.lang ?? 'en-IN'
    utterance.rate = 1
    utterance.pitch = 1
    utterance.onstart = () => setAnswerSpeaking(true)
    utterance.onend = () => setAnswerSpeaking(false)
    utterance.onerror = () => setAnswerSpeaking(false)
    window.speechSynthesis.speak(utterance)
  }

  function toggleAnswerSpeech() {
    if (!answer || !speechSupported) return
    if (answerSpeaking) {
      window.speechSynthesis.cancel()
      setAnswerSpeaking(false)
      return
    }
    speakAnswer(answer)
  }

  function toggleReadAloud() {
    setReadAnswersAloud((enabled) => {
      localStorage.setItem('krikbuzz.readAnswersAloud', String(!enabled))
      if (enabled) {
        window.speechSynthesis?.cancel()
        setAnswerSpeaking(false)
      }
      return !enabled
    })
  }

  function closeAsk() {
    if (speechSupported) window.speechSynthesis.cancel()
    setAnswerSpeaking(false)
    setAskOpen(false)
  }

  async function askQuestionText(questionText: string, fromVoice = false) {
    if (!match || questionText.trim().length === 0) return

    setAskBusy(true)
    setAskError('')
    setAnswer('')
    try {
      const response = await apiRequest<AskResponse>(
        `/api/matches/${encodeURIComponent(match.id)}/ask`,
        { method: 'POST', body: JSON.stringify({ question: questionText.trim() }) },
      )
      setAnswer(response.answer)
      if (fromVoice && readAnswersAloud) speakAnswer(response.answer)
    } catch (error) {
      setAskError(getErrorMessage(error, 'Ask the match is unavailable.'))
    } finally {
      setAskBusy(false)
    }
  }

  const voiceRecorderRef = useRef<MediaRecorder | null>(null)
  const voiceStreamRef = useRef<MediaStream | null>(null)

  async function startVoiceQuestion() {
    if (!navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === 'undefined') {
      startBrowserVoiceQuestion()
      return
    }

    setAskError('')
    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true })
      const chunks: Blob[] = []
      const preferredTypes = ['audio/webm;codecs=opus', 'audio/webm', 'audio/mp4']
      const mimeType = preferredTypes.find((type) => MediaRecorder.isTypeSupported(type))
      const recorder = new MediaRecorder(stream, mimeType ? { mimeType } : undefined)
      voiceStreamRef.current = stream
      voiceRecorderRef.current = recorder

      recorder.ondataavailable = (event) => {
        if (event.data.size > 0) chunks.push(event.data)
      }
      recorder.onstop = async () => {
        stream.getTracks().forEach((track) => track.stop())
        voiceStreamRef.current = null
        voiceRecorderRef.current = null
        setVoiceListening(false)
        const blob = new Blob(chunks, { type: recorder.mimeType || 'audio/webm' })
        if (blob.size === 0) {
          setAskError('No audio was recorded. Try again.')
          return
        }
        await submitVoiceQuestion(blob)
      }
      recorder.onerror = () => {
        stream.getTracks().forEach((track) => track.stop())
        voiceStreamRef.current = null
        voiceRecorderRef.current = null
        setVoiceListening(false)
        setAskError('Voice recording failed. Try again or type your question.')
      }
      recorder.start()
      setVoiceListening(true)
      window.setTimeout(() => {
        if (recorder.state === 'recording') recorder.stop()
      }, 8000)
    } catch (error) {
      setVoiceListening(false)
      if (error instanceof DOMException && error.name === 'NotAllowedError') {
        setAskError('Microphone access was denied. Allow it in browser settings and try again.')
      } else {
        startBrowserVoiceQuestion()
      }
    }
  }

  function stopVoiceQuestion() {
    const recorder = voiceRecorderRef.current
    if (recorder?.state === 'recording') recorder.stop()
  }

  async function submitVoiceQuestion(blob: Blob) {
    if (!match) return
    setAskBusy(true)
    setAskError('')
    setAnswer('')
    try {
      const form = new FormData()
      form.append('audio', blob, 'question.webm')
      const response = await fetch(
        `${API_BASE}/api/matches/${encodeURIComponent(match.id)}/ask/voice`,
        { method: 'POST', body: form },
      )
      const body = await response.json().catch(() => null) as
        | AskVoiceResponse
        | { detail?: string; title?: string }
        | null
      if (!response.ok) {
        throw new Error(
          body && 'detail' in body && typeof body.detail === 'string'
            ? body.detail
            : body && 'title' in body && typeof body.title === 'string'
              ? body.title
              : `Voice Ask failed (${response.status}).`,
        )
      }
      const voiceResponse = body as AskVoiceResponse
      setQuestion(voiceResponse.question)
      setAnswer(voiceResponse.answer)
      if (readAnswersAloud) speakAnswer(voiceResponse.answer)
    } catch (error) {
      setAskError(getErrorMessage(error, 'Voice Ask is unavailable.'))
    } finally {
      setAskBusy(false)
    }
  }

  function startBrowserVoiceQuestion() {
    type VoiceRecognitionResult = {
      0: { transcript: string }
      isFinal: boolean
    }
    type VoiceRecognitionEvent = { results: ArrayLike<VoiceRecognitionResult> }
    type VoiceRecognitionErrorEvent = { error: string }
    type VoiceRecognition = {
      lang: string
      interimResults: boolean
      continuous: boolean
      onstart: () => void
      onend: () => void
      onerror: (event: VoiceRecognitionErrorEvent) => void
      onresult: (event: VoiceRecognitionEvent) => void
      start: () => void
      stop: () => void
    }
    const voiceWindow = window as typeof window & {
      SpeechRecognition?: new () => VoiceRecognition
      webkitSpeechRecognition?: new () => VoiceRecognition
    }
    const Recognition = voiceWindow.SpeechRecognition ?? voiceWindow.webkitSpeechRecognition
    if (!Recognition || !window.isSecureContext) {
      setAskError('Voice input is unavailable here. Use Chrome or Edge on HTTPS, or type your question.')
      return
    }

    const recognition = new Recognition()
    recognition.lang = 'en-IN'
    recognition.interimResults = false
    recognition.continuous = false
    recognition.onstart = () => {
      setVoiceListening(true)
      setAskError('')
    }
    recognition.onend = () => setVoiceListening(false)
    recognition.onerror = (event) => {
      setVoiceListening(false)
      const message = event.error === 'not-allowed'
        ? 'Microphone access was denied. Allow microphone access in browser settings.'
        : event.error === 'no-speech'
          ? 'No speech was detected. Try again in a quieter place.'
          : event.error === 'network'
            ? 'Speech recognition could not reach the browser voice service. Try again or type the question.'
            : 'Voice input is unavailable right now. Try again or type your question.'
      setAskError(message)
    }
    recognition.onresult = (event) => {
      const result = event.results[event.results.length - 1]
      const transcript = result?.[0]?.transcript?.trim()
      if (transcript) {
        setQuestion(transcript)
        void askQuestionText(transcript, true)
      }
    }
    recognition.start()
  }

  async function submitChat(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!match || !auth || !isFan || chatText.trim().length === 0) return

    setChatBusy(true)
    setChatError('')
    try {
      const response = await apiRequest<ChatMessage>(
        `/api/matches/${encodeURIComponent(match.id)}/chat`,
        { method: 'POST', body: JSON.stringify({ text: chatText.trim() }) },
        auth.token,
      )
      setChatMessages((current) => current.some((item) => item.id === response.id)
        ? current
        : [...current, response].slice(-40))
      setChatText('')
    } catch (error) {
      setChatError(getErrorMessage(error, 'Could not send your message.'))
    } finally {
      setChatBusy(false)
    }
  }

  async function deleteChatMessage(messageId: string) {
    if (!match || !auth || !isAdmin) return
    if (!window.confirm('Delete this chat message for everyone?')) return

    setChatBusy(true)
    setChatError('')
    try {
      await apiRequest(
        `/api/matches/${encodeURIComponent(match.id)}/chat/${encodeURIComponent(messageId)}`,
        { method: 'DELETE' },
        auth.token,
      )
      setChatMessages((current) => current.filter((item) => item.id !== messageId))
    } catch (error) {
      setChatError(getErrorMessage(error, 'Could not delete this message.'))
    } finally {
      setChatBusy(false)
    }
  }

  function handleAuthDialogKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === 'Escape') {
      setAuthOpen(false)
      return
    }
    if (event.key !== 'Tab') return

    const focusable = Array.from(
      authDialogRef.current?.querySelectorAll<HTMLElement>(
        'button:not(:disabled), input:not(:disabled), a[href]',
      ) ?? [],
    )
    const first = focusable[0]
    const last = focusable[focusable.length - 1]
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault()
      last?.focus()
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault()
      first?.focus()
    }
  }

  function signOut() {
    disableMatchAlerts()
    sessionStorage.removeItem(authStorageKey)
    setAuth(null)
    setAuthMessage('')
    setPrediction(null)
    setChatText('')
    setProfileOpen(false)
    setSettingsOpen(false)
  }

  async function saveProfile(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!auth) return
    setProfileBusy(true)
    setProfileError('')
    setProfileMessage('')
    try {
      const response = await apiRequest<AuthResponse>(
        '/api/account/profile',
        { method: 'PATCH', body: JSON.stringify({ name: profileName.trim() }) },
        auth.token,
      )
      setAuth(response)
      sessionStorage.setItem(authStorageKey, JSON.stringify(response))
      setProfileMessage('Display name updated.')
    } catch (error) {
      setProfileError(getErrorMessage(error, 'Could not update your profile.'))
    } finally {
      setProfileBusy(false)
    }
  }

  async function changePassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!auth) return
    setProfileBusy(true)
    setProfileError('')
    setProfileMessage('')
    try {
      const response = await apiRequest<AuthResponse>(
        '/api/account/password',
        {
          method: 'POST',
          body: JSON.stringify({ currentPassword, newPassword }),
        },
        auth.token,
      )
      setAuth(response)
      sessionStorage.setItem(authStorageKey, JSON.stringify(response))
      setCurrentPassword('')
      setNewPassword('')
      setProfileMessage('Password changed securely.')
    } catch (error) {
      setProfileError(getErrorMessage(error, 'Could not change your password.'))
    } finally {
      setProfileBusy(false)
    }
  }

  async function requestEmailVerification() {
    if (!auth) return
    setProfileBusy(true)
    setProfileError('')
    setProfileMessage('')
    try {
      await apiRequest(
        '/api/account/email/verification',
        { method: 'POST' },
        auth.token,
      )
      setVerificationPending(true)
      setProfileMessage('Check your email for a six-digit verification code.')
    } catch (error) {
      setProfileError(getErrorMessage(error, 'Could not send a verification code.'))
    } finally {
      setProfileBusy(false)
    }
  }

  async function confirmEmailVerification(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!auth) return
    setProfileBusy(true)
    setProfileError('')
    try {
      const response = await apiRequest<AuthResponse>(
        '/api/account/email/verification/confirm',
        { method: 'POST', body: JSON.stringify({ code: verificationCode }) },
        auth.token,
      )
      setAuth(response)
      sessionStorage.setItem(authStorageKey, JSON.stringify(response))
      setVerificationPending(false)
      setVerificationCode('')
      setProfileMessage('Email verified successfully.')
    } catch (error) {
      setProfileError(getErrorMessage(error, 'Could not verify your email.'))
    } finally {
      setProfileBusy(false)
    }
  }

  async function requestEmailChange(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!auth) return
    setProfileBusy(true)
    setProfileError('')
    setProfileMessage('')
    try {
      await apiRequest(
        '/api/account/email/change',
        { method: 'POST', body: JSON.stringify({ newEmail: newEmail.trim() }) },
        auth.token,
      )
      setEmailChangePending(true)
      setProfileMessage('Check the new address for a six-digit code.')
    } catch (error) {
      setProfileError(getErrorMessage(error, 'Could not start the email change.'))
    } finally {
      setProfileBusy(false)
    }
  }

  async function confirmEmailChange(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!auth) return
    setProfileBusy(true)
    setProfileError('')
    try {
      const response = await apiRequest<AuthResponse>(
        '/api/account/email/change/confirm',
        { method: 'POST', body: JSON.stringify({ code: emailChangeCode }) },
        auth.token,
      )
      setAuth(response)
      sessionStorage.setItem(authStorageKey, JSON.stringify(response))
      setEmailChangePending(false)
      setEmailChangeCode('')
      setNewEmail('')
      setProfileMessage('Email address changed and verified.')
    } catch (error) {
      setProfileError(getErrorMessage(error, 'Could not change your email.'))
    } finally {
      setProfileBusy(false)
    }
  }

  async function requestPasswordReset(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setResetBusy(true)
    setResetError('')
    setResetMessage('')
    try {
      await apiRequest('/api/auth/password/forgot', {
        method: 'POST',
        body: JSON.stringify({ email: resetEmail.trim() }),
      })
      setResetCodeSent(true)
      setResetMessage('If that account exists, a six-digit code has been sent.')
    } catch (error) {
      setResetError(getErrorMessage(error, 'Could not request a reset code.'))
    } finally {
      setResetBusy(false)
    }
  }

  async function completePasswordReset(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setResetBusy(true)
    setResetError('')
    try {
      await apiRequest('/api/auth/password/reset', {
        method: 'POST',
        body: JSON.stringify({
          email: resetEmail.trim(),
          code: resetCode,
          newPassword: resetPassword,
        }),
      })
      setResetMessage('Password changed. You can now sign in.')
      setResetCodeSent(false)
      setResetCode('')
      setResetPassword('')
      setAuthMode('login')
      window.setTimeout(() => {
        setResetOpen(false)
        setAuthOpen(true)
      }, 800)
    } catch (error) {
      setResetError(getErrorMessage(error, 'Could not reset your password.'))
    } finally {
      setResetBusy(false)
    }
  }

  const recentBalls = [...balls].reverse().slice(0, 10)

  return (
    <div className={`app-shell pace-${deliveryPace}`}>
      <header className="topbar">
        <a className="brand" href="#top" aria-label="Krikbuzz Live home">
          <span className="brand-mark" aria-hidden="true">K</span>
          <span className="brand-name">krikbuzz<span>live</span></span>
        </a>
        <nav className="main-nav" aria-label="Main navigation">
          <a href="#match">Match centre</a>
          <a href="#predictions">Predictions</a>
          <a href="#fan-zone">Fan zone</a>
        </nav>
        <div className="account-nav" ref={profileMenuRef}>
          <button
            ref={authLauncherRef}
            className="account-link"
            type="button"
            aria-haspopup={auth ? 'menu' : 'dialog'}
            aria-expanded={auth ? profileOpen : authOpen}
            onClick={() => {
              if (auth) {
                setProfileName(auth.user.name)
                setProfileOpen((open) => !open)
              } else {
                setAuthOpen(true)
              }
            }}
          >
            {auth ? <><span className="avatar">{auth.user.name.slice(0, 1).toUpperCase()}</span>{auth.user.name}<span className="account-chevron" aria-hidden="true">⌄</span></> : 'Sign in'}
          </button>
          {auth && profileOpen && (
            <div className="profile-menu" role="menu" aria-label="Account menu">
              <div className="profile-menu-header">
                <span className="avatar">{auth.user.name.slice(0, 1).toUpperCase()}</span>
                <div>
                  <strong>{auth.user.name}</strong>
                  <span>{auth.user.email}</span>
                </div>
              </div>
              <span className="profile-role">{auth.user.role === 'admin' ? 'Administrator' : 'Fan account'}</span>
              <button type="button" role="menuitem" onClick={() => {
                setProfileOpen(false)
                setSettingsOpen(true)
              }}>
                Account settings
              </button>
              <button type="button" role="menuitem" onClick={openPredictions}>
                My fan hub
              </button>
              <button type="button" role="menuitem" onClick={() => document.getElementById('fan-zone')?.scrollIntoView({ behavior: 'smooth' })}>
                Fan chat
              </button>
              <button
                className={`profile-alert-control ${matchAlertsEnabled ? 'profile-alerts-on' : ''}`}
                type="button"
                role="menuitemcheckbox"
                aria-checked={matchAlertsEnabled}
                onClick={() => void toggleMatchAlerts()}
              >
                <span className="profile-alert-copy">
                  <strong>Match alerts</strong>
                  <small>Sound, announcement and celebration effects</small>
                </span>
                <span className="profile-alert-switch" aria-hidden="true">
                  <span />
                </span>
              </button>
              {isFan && (
                <button
                  className={`profile-alert-control ${pushSubscribed ? 'profile-alerts-on' : ''}`}
                  type="button"
                  role="menuitemcheckbox"
                  aria-checked={pushSubscribed}
                  disabled={!pushSupported || pushBusy}
                  onClick={() => void toggleWicketPush()}
                >
                  <span className="profile-alert-copy">
                    <strong>Wicket push notifications</strong>
                    <small>{pushSupported ? 'Notify me when the app is closed' : 'Not supported by this browser'}</small>
                  </span>
                  <span className="profile-alert-switch" aria-hidden="true"><span /></span>
                </button>
              )}
              {pushError && <p className="profile-push-error" role="alert">{pushError}</p>}
              <button className="profile-signout" type="button" role="menuitem" onClick={signOut}>
                Sign out
              </button>
            </div>
          )}
        </div>
      </header>
      {liveAlert && (
        <div
          className={`live-match-alert alert-${liveAlert.kind} ${
            liveAlert.kind === 'boundary'
              ? liveAlert.headline.startsWith('SIX') ? 'alert-six' : 'alert-four'
              : ''
          }`}
          role="status"
          aria-live="assertive"
        >
          <div className="alert-backdrop" aria-hidden="true" />
          <div className="alert-card">
            <div className="alert-particles" aria-hidden="true">
              {Array.from({ length: 12 }, (_, index) => <i key={index} />)}
            </div>
            <span className="alert-over">{liveAlert.over}</span>
            <span className="alert-ball-icon" aria-hidden="true">
              {liveAlert.kind === 'wicket' ? 'W' : liveAlert.headline.startsWith('SIX') ? '6' : '4'}
            </span>
            <p className="alert-kicker">{liveAlert.kind === 'wicket' ? 'TIMBER. DRAMA. WICKET.' : 'BOUNDARY ALERT'}</p>
            <strong className="alert-headline">{liveAlert.headline}</strong>
            <p className="alert-message">{liveAlert.message}</p>
          </div>
        </div>
      )}

      <main id="top">
        {loadState === 'loading' && (
          <section className="state-card loading-card" aria-live="polite">
            <span className="loading-dot" aria-hidden="true" />
            <div>
              <h1>Finding the live match</h1>
              <p>Connecting to the Krikbuzz score centre…</p>
            </div>
          </section>
        )}

        {loadState === 'error' && (
          <section className="state-card error-card" role="alert">
            <span className="state-icon" aria-hidden="true">!</span>
            <div>
              <h1>Match centre unavailable</h1>
              <p>{loadError}</p>
              <p className="muted-copy">Check that the API is running, then refresh this page.</p>
              <button className="button button-primary" type="button" onClick={() => window.location.reload()}>
                Try again
              </button>
            </div>
          </section>
        )}

        {loadState === 'ready' && match && (
          <>
            <section className="match-hero" id="match" aria-labelledby="match-heading">
              <div className="hero-glow hero-glow-one" aria-hidden="true" />
              <div className="hero-glow hero-glow-two" aria-hidden="true" />
              <div className="hero-topline">
                <span className="live-tag"><span className="live-dot" /> LIVE</span>
                <span className="match-label">
                  KRIKBUZZ T20 DEMO · {deliveryPace === 'cinematic' ? 'CINEMATIC VIEW' : 'FAST VIEW'}
                </span>
                <span className={`connection-pill connection-${connection}`}>
                  <span className="connection-dot" />
                  {connection === 'connected' ? 'Live updates on' : connection === 'connecting' ? 'Connecting' : 'Reconnecting'}
                </span>
                <div className="pace-switcher" role="group" aria-label="Delivery pace">
                  <button
                    type="button"
                    className={deliveryPace === 'fast' ? 'pace-active' : ''}
                    aria-pressed={deliveryPace === 'fast'}
                    onClick={() => setDeliveryPace('fast')}
                  >
                    Fast
                  </button>
                  <button
                    type="button"
                    className={deliveryPace === 'cinematic' ? 'pace-active' : ''}
                    aria-pressed={deliveryPace === 'cinematic'}
                    onClick={() => setDeliveryPace('cinematic')}
                  >
                    Cinematic
                  </button>
                </div>
              </div>
              <div className="hero-content">
                <div className="match-title">
                  <p className="eyebrow">THE MATCH CENTRE</p>
                  <h1 id="match-heading">{match.homeTeam}<span> vs </span>{match.awayTeam}</h1>
                  <p className="hero-subtitle">
                    {deliveryPace === 'cinematic'
                      ? 'A richer ball-by-ball presentation of the same live match.'
                      : 'Compact live updates from the same match, ball by ball.'}
                  </p>
                </div>
                <div className="scoreboard" ref={scorecardRef}>
                  <div className="score-team">
                    <span className="team-badge">{battingTeam.slice(0, 2).toUpperCase()}</span>
                    <div className="team-details">
                      <span className="team-name">{battingTeam}</span>
                      <span className="batting-label">
                        Batting · {formatInningsLabel(match.scorecard.innings)}
                      </span>
                    </div>
                    <strong className="main-score" aria-live="polite" aria-atomic="true">
                      {match.scorecard.runs}<span>/{match.scorecard.wickets}</span>
                    </strong>
                  </div>
                  <div className="score-divider" />
                  <div className="score-meta">
                    <div><span>Overs</span><strong>{match.scorecard.overs}</strong></div>
                    <div><span>Run rate</span><strong>{match.scorecard.runRate.toFixed(2)}</strong></div>
                    <div>
                      <span>Last boundary</span>
                      <strong className="last-boundary-value">
                        {match.liveDetails.lastBoundary ? (
                          <>
                            <span className="last-boundary-runs">
                              {match.liveDetails.lastBoundary.runs}
                            </span>
                            <span>
                              {match.liveDetails.lastBoundary.ballsAgo === 0
                                ? 'this ball'
                                : `${match.liveDetails.lastBoundary.ballsAgo} ball${match.liveDetails.lastBoundary.ballsAgo === 1 ? '' : 's'} ago`}
                            </span>
                          </>
                        ) : (
                          <span>No boundary yet</span>
                        )}
                      </strong>
                    </div>
                  </div>
                  <div className="innings-situation" aria-live="polite">
                    <strong>{formatInningsLabel(match.scorecard.innings)}</strong>
                    {match.situation.firstInningsScore !== null && (
                      <span>1st innings: {match.situation.firstInningsScore}</span>
                    )}
                    {match.situation.target !== null && <span>Target: {match.situation.target}</span>}
                    {match.situation.runsToWin !== null && match.situation.result === null && (
                      <span>
                        Need {match.situation.runsToWin} from {match.situation.ballsRemaining} balls
                      </span>
                    )}
                    {match.situation.requiredRunRate !== null && (
                      <span>Required RR: {match.situation.requiredRunRate.toFixed(2)}</span>
                    )}
                    {match.situation.projectedScore !== null && (
                      <span>Projected: {match.situation.projectedScore}</span>
                    )}
                    {match.situation.result && <strong role="status">{match.situation.result}</strong>}
                  </div>
                  <div className="scorecard-live-details">
                    <section className="scorecard-batters" aria-labelledby="scorecard-batters-heading">
                      <h2 className="scorecard-section-label" id="scorecard-batters-heading">
                        AT THE CREASE
                      </h2>
                      {match.liveDetails.currentBatters.length > 0 ? (
                        <div className="batter-score-list">
                          {match.liveDetails.currentBatters.map((batter) => (
                            <article
                              className={`batter-score-card ${batter.onStrike ? 'batter-on-strike' : ''}`}
                              key={batter.name}
                              aria-label={`${batter.name}, ${batter.runs} runs, ${batter.ballsFaced} balls faced, strike rate ${batter.strikeRate.toFixed(2)}${batter.onStrike ? ', on strike' : ''}`}
                            >
                              <div className="batter-card-heading">
                                <span className="batter-avatar" aria-hidden="true">
                                  {getPlayerInitials(batter.name)}
                                </span>
                                <span className="batter-player-name">{batter.name}</span>
                                {batter.onStrike && <span className="striker-tag">STRIKING</span>}
                              </div>
                              <div className="batter-metric-row">
                                <div className="batter-run-metric">
                                  <strong>{batter.runs}</strong>
                                  <span>RUNS</span>
                                </div>
                                <div className="batter-ball-metric">
                                  <span className="batter-ball-icon" aria-hidden="true" />
                                  <strong>{batter.ballsFaced}</strong>
                                  <span>BALLS</span>
                                </div>
                                <div
                                  className="batter-boundary-metrics"
                                  aria-label={`${batter.fours} four${batter.fours === 1 ? '' : 's'} and ${batter.sixes} six${batter.sixes === 1 ? '' : 'es'}`}
                                >
                                  <span><b>4s</b>{batter.fours}</span>
                                  <span><b>6s</b>{batter.sixes}</span>
                                </div>
                                <div className="batter-strike-rate">
                                  <strong>{batter.strikeRate.toFixed(1)}</strong>
                                  <span>SR</span>
                                </div>
                              </div>
                            </article>
                          ))}
                        </div>
                      ) : (
                        <p className="scorecard-innings-ended">Innings complete</p>
                      )}
                    </section>

                    <div className="scorecard-bowling">
                      <section className="current-bowler-card" aria-label="Current bowler">
                        <div className="current-bowler-heading">
                          <span className="bowler-avatar" aria-hidden="true">
                            {match.currentBowler ? getPlayerInitials(match.currentBowler.name) : 'B'}
                          </span>
                          <div>
                            <span className="scorecard-section-label">CURRENT BOWLER</span>
                            <strong>{match.currentBowler?.name ?? bowlingTeam}</strong>
                          </div>
                        </div>
                        {match.currentBowler && (
                          <div
                            className="bowler-metric-row"
                            aria-label={`${match.currentBowler.name}: ${match.currentBowler.overs} overs, ${match.currentBowler.runsConceded} run${match.currentBowler.runsConceded === 1 ? '' : 's'} conceded, ${match.currentBowler.wickets} wicket${match.currentBowler.wickets === 1 ? '' : 's'}`}
                          >
                            <div><strong>{match.currentBowler.overs}</strong><span>OVERS</span></div>
                            <div><strong>{match.currentBowler.runsConceded}</strong><span>CONCEDED</span></div>
                            <div><strong>{match.currentBowler.wickets}</strong><span>WICKETS</span></div>
                          </div>
                        )}
                        {deliveryStage && (
                          <div
                            className={`delivery-rhythm rhythm-${deliveryStage.kind}`}
                            style={{ '--delivery-duration': `${deliveryStageDuration}ms` } as CSSProperties}
                            aria-live="polite"
                            aria-label={`${deliveryStage.label}. ${deliveryStage.detail}`}
                          >
                            <div className="delivery-rhythm-copy">
                              <span className="delivery-rhythm-dot" aria-hidden="true" />
                              <div>
                                <span>LIVE DELIVERY RHYTHM</span>
                                <strong>{deliveryStage.label}</strong>
                                <small>{deliveryStage.detail}</small>
                              </div>
                              <span className="delivery-rhythm-time">{latestBall?.over}.{latestBall?.ball}</span>
                            </div>
                            <div className="delivery-rhythm-pitch" aria-hidden="true">
                              {latestBall ? (
                                <DeliveryField ball={latestBall} stage={deliveryStage} />
                              ) : (
                                <>
                                  <span className="rhythm-bowler" />
                                  <span className="rhythm-ball" />
                                  <span className="rhythm-batter" />
                                </>
                              )}
                              <span
                                className="delivery-rhythm-progress"
                                style={{ width: `${deliveryStage.progress * 100}%` }}
                              />
                            </div>
                          </div>
                        )}
                        {currentOver && (
                          <div className="scorecard-over-block">
                            <div className="scorecard-over-heading">
                              <span>THIS OVER · {currentOver.over}</span>
                              <strong>
                                {currentOver.runs} runs
                                {currentOver.wickets > 0
                                  ? ` · ${currentOver.wickets} wicket${currentOver.wickets === 1 ? '' : 's'}`
                                  : ''}
                              </strong>
                            </div>
                            <ol
                              className="scorecard-ball-markers"
                              aria-label={`Current over ${currentOver.over} delivery results`}
                            >
                              {currentOver.deliveries.map((delivery, index) => (
                                <li
                                  className={getDeliveryMarkerClass(delivery)}
                                  key={`${delivery.ball}-${index}`}
                                  aria-label={getDeliveryMarkerDescription(
                                    delivery,
                                    currentOver.over,
                                  )}
                                  title={getDeliveryMarkerDescription(
                                    delivery,
                                    currentOver.over,
                                  )}
                                >
                                  {getDeliveryMarkerLabel(delivery)}
                                </li>
                              ))}
                            </ol>
                          </div>
                        )}
                      </section>

                      {lastCompletedOver && (
                        <section className="last-over-card" aria-label="Latest completed over">
                          <div className="scorecard-over-heading">
                            <span>LAST OVER · {lastCompletedOver.over}</span>
                            <strong>
                              {lastCompletedOver.runs} runs · {lastCompletedOver.wickets} wicket{lastCompletedOver.wickets === 1 ? '' : 's'}
                            </strong>
                          </div>
                          <ol
                            className="scorecard-ball-markers"
                            aria-label={`Last completed over ${lastCompletedOver.over} delivery results`}
                          >
                            {lastCompletedOver.deliveries.map((delivery, index) => (
                              <li
                                className={getDeliveryMarkerClass(delivery)}
                                key={`${delivery.ball}-${index}`}
                                aria-label={getDeliveryMarkerDescription(
                                  delivery,
                                  lastCompletedOver.over,
                                )}
                                title={getDeliveryMarkerDescription(
                                  delivery,
                                  lastCompletedOver.over,
                                )}
                              >
                                {getDeliveryMarkerLabel(delivery)}
                              </li>
                            ))}
                          </ol>
                        </section>
                      )}
                    </div>
                  </div>
                </div>
              </div>
            </section>

            {showStickyScorebar && (
              <nav className="sticky-scorebar" aria-label="Live score and match actions">
                <div className="sticky-score-summary">
                  <span className="sticky-live-dot" aria-hidden="true" />
                  <span className="sticky-batting-team">{battingTeam}</span>
                  <strong className="sticky-main-score">
                    {match.scorecard.runs}/{match.scorecard.wickets}
                  </strong>
                  <span className="sticky-overs">{match.scorecard.overs} ov</span>
                  {match.situation.target !== null && match.situation.result === null && (
                    <span className="sticky-chase">
                      Target {match.situation.target} · Need {match.situation.runsToWin} off {match.situation.ballsRemaining}
                    </span>
                  )}
                  {match.situation.projectedScore !== null && (
                    <span className="sticky-projection">Projected {match.situation.projectedScore}</span>
                  )}
                  {match.situation.result && (
                    <span className="sticky-result">{match.situation.result}</span>
                  )}
                  {match.liveDetails.currentBatters.map((batter) => (
                    <span
                      className={`sticky-player ${batter.onStrike ? 'sticky-player-striker' : 'sticky-player-partner'}`}
                      key={batter.name}
                      aria-label={`${batter.name}${batter.onStrike ? ', on strike' : ''}, ${batter.runs} runs from ${batter.ballsFaced} balls`}
                    >
                      {batter.onStrike && <span className="sticky-striker-mark" aria-hidden="true">◆</span>}
                      <strong>{batter.name}</strong>
                      <span>{batter.runs} ({batter.ballsFaced})</span>
                    </span>
                  ))}
                  {match.currentBowler && (
                    <span
                      className="sticky-player sticky-bowler"
                      aria-label={`${match.currentBowler.name}: ${match.currentBowler.wickets} wickets for ${match.currentBowler.runsConceded} runs in ${match.currentBowler.overs} overs`}
                    >
                      <span className="sticky-bowler-mark" aria-hidden="true">B</span>
                      <strong>{match.currentBowler.name}</strong>
                      <span>{match.currentBowler.wickets}/{match.currentBowler.runsConceded} · {match.currentBowler.overs}ov</span>
                    </span>
                  )}
                </div>
                <div className="sticky-score-actions">
                  <a href="#predictions">Predict</a>
                  <button
                    type="button"
                    aria-expanded={askOpen}
                    aria-controls="ask-widget"
                    onClick={() => setAskOpen(true)}
                  >
                    Ask
                  </button>
                </div>
              </nav>
            )}

            <div className="content-grid">
              <section className="panel prediction-panel" id="predictions" aria-labelledby="prediction-heading">
                <div className="section-heading compact-heading">
                  <div>
                    <p className="eyebrow">CHOOSE YOUR MARKET</p>
                    <h2 id="prediction-heading">Make a prediction</h2>
                  </div>
                  <span className="prediction-icon" aria-hidden="true">↗</span>
                </div>
                <div className="prediction-tabs" role="tablist" aria-label="Prediction markets">
                  {predictionMarkets.map((market) => (
                    <button
                      className={market.id === activeMarketId ? 'prediction-tab active-prediction-tab' : 'prediction-tab'}
                      type="button"
                      role="tab"
                      aria-selected={market.id === activeMarketId}
                      key={market.id}
                      onClick={() => {
                        setActiveMarketId(market.id)
                        setMarketSelection('')
                        setPredictionMessage('')
                        setPredictionError('')
                      }}
                    >
                      {market.label}
                      {market.locked && <span>Locked</span>}
                      {!market.locked && predictionHistory.some((item) =>
                        item.market === market.id
                        && item.innings === market.inns
                        && item.over === market.lockAtOver) && <span>Your call</span>}
                    </button>
                  ))}
                </div>
                <p className="panel-copy">{activeMarket?.prompt ?? 'Loading prediction markets…'}</p>
                {activeMarket?.teamName && (
                  <div className="prediction-team">
                    <span>Market for</span>
                    <strong>{activeMarket.teamName}</strong>
                    <span>{formatInningsLabel(activeMarket.inns)}</span>
                  </div>
                )}
                <form onSubmit={submitPrediction}>
                  <fieldset className="market-options" disabled={!isFan || predictionBusy || !activeMarket || activeMarketLocked}>
                    <legend className="sr-only">Choose your prediction</legend>
                    {(activeMarket?.options ?? []).map((option) => (
                      <button
                        className={`market-option-button ${
                          (activeMarket?.id === 'next-over' ? bucket : marketSelection) === option.value
                            ? 'bucket-selected'
                            : ''
                        }`}
                        type="button"
                        key={option.value}
                        aria-pressed={(activeMarket?.id === 'next-over' ? bucket : marketSelection) === option.value}
                        onClick={() => {
                          if (activeMarket?.id === 'next-over') {
                            setBucket(option.value as PredictionBucket)
                          } else {
                            setMarketSelection(option.value)
                          }
                          if (matchId) {
                            void apiRequest<PredictionMarket[]>(
                              `/api/matches/${encodeURIComponent(matchId)}/predictions/markets`,
                            ).then(setPredictionMarkets).catch(() => {
                              // Submission performs an immediate authoritative refresh.
                            })
                          }
                        }}
                      >
                        <strong>{option.label}</strong>
                        <span>{activeMarket?.id === 'next-over' ? 'runs' : 'pick'}</span>
                      </button>
                    ))}
                  </fieldset>
                  <button
                    className="button button-primary button-full"
                    type="submit"
                    disabled={!isFan || predictionBusy || !activeMarket || activeMarketLocked}
                  >
                    {predictionBusy
                      ? 'Submitting…'
                      : activeMarketPrediction
                        ? 'Your call is locked'
                        : activeMarket?.locked
                          ? 'Market locked'
                          : 'Lock in prediction'}
                  </button>
                </form>
                {!isFan && <p className="helper-copy">Sign in as a fan to make your call.</p>}
                {isFan && activeMarketPrediction && (
                  <p className="helper-copy">
                    Your {activeMarketPrediction.selection || activeMarketPrediction.bucket} call is already locked for this market.
                  </p>
                )}
                {predictionMessage && <p className="success-copy" role="status">{predictionMessage}</p>}
                {predictionError && <p className="inline-error" role="alert">{predictionError}</p>}
                {prediction && (
                  <div className="prediction-receipt">
                    <span>Your latest call</span>
                    <strong>{prediction.teamName || activeMarket?.teamName} · {prediction.selection || prediction.bucket} · {formatInningsLabel(prediction.innings)}</strong>
                    {prediction.pointsScored !== null && <span>{prediction.pointsScored} points earned</span>}
                  </div>
                )}
                <p className="points-note">
                  {activeMarket?.id === 'next-over'
                    ? '10 points for the right bucket · 3 for a neighbouring bucket'
                    : activeMarket?.id === 'winner'
                      ? '15 points for the correct winner · settled at match end'
                      : '10 points for the exact call · settled when this market completes'}
                </p>
              </section>

              <div className="primary-column">
                <section className="panel feed-panel" aria-labelledby="feed-heading">
                  <div className="section-heading">
                    <div>
                      <p className="eyebrow">STRAIGHT FROM THE MIDDLE</p>
                      <h2 id="feed-heading">Ball-by-ball</h2>
                    </div>
                    <span className="live-count"><span className="live-dot" /> LIVE FEED</span>
                  </div>
                  {latestBall && (
                    <div className="latest-delivery">
                      <div className={`latest-result ${latestBall.wicket ? 'result-wicket' : ''}`}>
                        <span className="delivery-over">{latestBall.over}.{latestBall.ball}</span>
                        <strong>{formatBallOutcome(latestBall)}</strong>
                        <span className="delivery-batter">{latestBall.batterName} · {latestBall.bowlerName}</span>
                      </div>
                      {latestBall.isFreeHit && <span className="free-hit-tag">FREE HIT</span>}
                      <p>{latestBall.commentary ?? 'The next delivery is on its way…'}</p>
                      {latestBall.commentarySource && (
                        <span className="commentary-source">
                          {latestBall.commentarySource === 'template'
                            ? 'BALL-DATA TEMPLATE'
                            : latestBall.commentarySource === 'ai-cache'
                              ? 'AI COMMENTARY CACHE'
                              : 'AI COMMENTARY'}
                        </span>
                      )}
                      <button
                        className="moment-share"
                        type="button"
                        onClick={() => void shareText(
                          `${formatBallOutcome(latestBall)} · Krikbuzz Live`,
                          `${battingTeam}: ${match.scorecard.runs}/${match.scorecard.wickets} after ${match.scorecard.overs}. ${latestBall.batterName} — ${formatBallOutcome(latestBall)} from ${latestBall.bowlerName}.`,
                        )}
                      >
                        Share moment
                      </button>
                    </div>
                  )}
                  <ol className="ball-list" aria-live="polite" aria-relevant="additions text">
                    {recentBalls.map((ball) => (
                      <li className="ball-row" key={ball.seq}>
                        <span className="ball-sequence">{ball.over}.{ball.ball}</span>
                        <span className={`ball-outcome ${ball.wicket ? 'outcome-wicket' : ''}`}>
                          {ball.wicket ? 'W' : ball.totalRuns}
                        </span>
                        <div className="ball-description">
                          <strong>{formatBallOutcome(ball)}</strong>
                          <span>
                            {ball.batterName}
                            {ball.bowlerName !== 'Unrecorded bowler' ? ` · ${ball.bowlerName}` : ''}
                            {ball.wicket && ball.dismissedBatterName ? ` · ${ball.dismissedBatterName} out` : ''}
                            {ball.isFreeHit ? ' · Free hit' : ''}
                            {ball.extraType ? ` · ${ball.extraType}` : ''}
                          </span>
                          {ball.commentary && (
                            <>
                              <p>{ball.commentary}</p>
                              {ball.commentarySource && (
                                <span className="commentary-source">
                                  {ball.commentarySource === 'template'
                                    ? 'BALL-DATA TEMPLATE'
                                    : ball.commentarySource === 'ai-cache'
                                      ? 'AI COMMENTARY CACHE'
                                      : 'AI COMMENTARY'}
                                </span>
                              )}
                            </>
                          )}
                        </div>
                        <time dateTime={ball.deliveredAtUtc}>{formatTime(ball.deliveredAtUtc)}</time>
                      </li>
                    ))}
                    {recentBalls.length === 0 && (
                      <li className="empty-row">The first delivery will appear here.</li>
                    )}
                  </ol>
                  <div className="feed-footer">
                    <span>Showing the latest {recentBalls.length} deliveries</span>
                    <span>Sequence #{match.lastSeq}</span>
                  </div>
                </section>

              </div>

              <aside className="side-column" id="fan-zone" aria-label="Match interaction panels">
                <section className="panel fan-pulse-panel" aria-labelledby="fan-pulse-heading">
                  <div className="section-heading compact-heading">
                    <div>
                      <p className="eyebrow">THE CROWD HAS A VOICE</p>
                      <h2 id="fan-pulse-heading">Fan pulse</h2>
                    </div>
                    <span className="pulse-live"><span /> LIVE</span>
                  </div>
                  {fanPulse ? (
                    <>
                      <p className="fan-pulse-question">{fanPulse.question}</p>
                      <div className="fan-pulse-options">
                        {fanPulse.options.map((option) => {
                          const selected = fanPulse.currentUserOption === option.id
                          return (
                            <button
                              className={selected ? 'pulse-option pulse-selected' : 'pulse-option'}
                              type="button"
                              key={option.id}
                              disabled={!isFan || fanPulseBusy || Boolean(fanPulse.currentUserOption)}
                              aria-pressed={selected}
                              onClick={() => void voteFanPulse(option.id)}
                            >
                              <span className="pulse-option-label">
                                <strong>{option.label}</strong>
                                <span>{option.percentage}%</span>
                              </span>
                              <span className="pulse-meter">
                                <span style={{ width: `${option.percentage}%` }} />
                              </span>
                              <small>{option.votes} fan{option.votes === 1 ? '' : 's'}</small>
                            </button>
                          )
                        })}
                      </div>
                      <div className="fan-pulse-footer">
                        <span>{fanPulse.totalVotes} vote{fanPulse.totalVotes === 1 ? '' : 's'} this over</span>
                        <span>{fanPulse.currentUserOption ? 'Your vote is locked' : isFan ? 'Choose one side' : 'Sign in to vote'}</span>
                      </div>
                    </>
                  ) : (
                    <div className="fan-pulse-loading">Connecting to the crowd…</div>
                  )}
                  {fanPulseError && <p className="inline-error" role="alert">{fanPulseError}</p>}
                </section>

                <section className="panel leaderboard-panel" aria-labelledby="leaderboard-heading">
                  <div className="section-heading compact-heading">
                    <div>
                      <p className="eyebrow">WHO KNOWS THEIR CRICKET?</p>
                      <h2 id="leaderboard-heading">Fan leaderboard</h2>
                    </div>
                    <span className="leaderboard-icon" aria-hidden="true">#</span>
                  </div>
                  {leaderboardError && <p className="inline-error" role="alert">{leaderboardError}</p>}
                  {leaderboard.length > 0 ? (
                    <ol className="leaderboard-list">
                      {leaderboard.slice(0, 5).map((entry) => (
                        <li className={entry.isCurrentUser ? 'leaderboard-self' : ''} key={`${entry.rank}-${entry.name}`}>
                          <span className="leader-rank">{String(entry.rank).padStart(2, '0')}</span>
                          <span className="leader-avatar">{entry.name.slice(0, 1).toUpperCase()}</span>
                          <span className="leader-name">{entry.name}{entry.isCurrentUser && <small>YOU</small>}</span>
                          <strong>{entry.points}<small> pts</small></strong>
                        </li>
                      ))}
                    </ol>
                  ) : (
                    <div className="empty-leaderboard">
                      <span aria-hidden="true">✦</span>
                      <p>No predictions yet. Make the first call.</p>
                    </div>
                  )}
                  <p className="leaderboard-footnote">Updates automatically · points are scored when the over ends</p>
                </section>

                <section className="panel chat-panel" aria-labelledby="chat-heading">
                  <div className="section-heading compact-heading">
                    <div>
                      <p className="eyebrow">THE STANDS ARE OPEN</p>
                      <h2 id="chat-heading">Fan chat</h2>
                    </div>
                    <span className="chat-live">{connection === 'connected' ? '● LIVE' : '○ OFFLINE'}</span>
                  </div>
                  <div className="chat-stream" aria-live="polite" aria-label="Live fan messages">
                    {chatMessages.length > 0 ? chatMessages.slice(-12).map((message) => (
                      <article className="chat-message" key={message.id}>
                        <span className="chat-avatar">{message.name.slice(0, 1).toUpperCase()}</span>
                        <div>
                          <div className="chat-meta"><strong>{message.name}</strong><time dateTime={message.createdAtUtc}>{formatTime(message.createdAtUtc)}</time></div>
                          <p>{message.text}</p>
                        </div>
                        {isAdmin && (
                          <button
                            className="chat-delete"
                            type="button"
                            aria-label={`Delete message from ${message.name}`}
                            disabled={chatBusy}
                            onClick={() => void deleteChatMessage(message.id)}
                          >
                            Delete
                          </button>
                        )}
                      </article>
                    )) : (
                      <div className="chat-empty">
                        <span aria-hidden="true">◌</span>
                        <p>Messages from fans will appear here live.</p>
                        <small>Keep it kind. Messages are moderated.</small>
                      </div>
                    )}
                  </div>
                  <div className="fan-prompt-row" role="group" aria-label="Quick fan reactions">
                    <span>Quick cheer</span>
                    <button type="button" disabled={!isFan} onClick={() => setChatText('What a shot! 👏')}>👏 Shot</button>
                    <button type="button" disabled={!isFan} onClick={() => setChatText('Big wicket! 🔥')}>🔥 Wicket</button>
                    <button type="button" disabled={!isFan} onClick={() => setChatText(`Come on ${battingTeam}! 💪`)}>💪 Team</button>
                    <button type="button" disabled={!isFan} onClick={() => setChatText((value) => `${value}${value ? ' ' : ''}🏏`)}>🏏</button>
                  </div>
                  <form className="chat-form" onSubmit={submitChat}>
                    <label className="sr-only" htmlFor="chat-message">Write a fan chat message</label>
                    <input
                      id="chat-message"
                      value={chatText}
                      onChange={(event) => setChatText(event.target.value)}
                      maxLength={1000}
                      placeholder={isFan ? 'Say something about the match…' : 'Sign in to join the chat'}
                      disabled={!isFan || chatBusy}
                    />
                    <button className="send-button" type="submit" aria-label="Send message" disabled={!isFan || chatBusy || chatText.trim().length === 0}>
                      ↑
                    </button>
                  </form>
                  {!isFan && (
                    <p className="helper-copy">
                      Public fan community · names and moderated messages are visible to everyone.
                      Sign in to participate.
                    </p>
                  )}
                  {chatError && <p className="inline-error" role="alert">{chatError}</p>}
                  <p className="chat-limit">5 messages per 10 seconds · AI moderated</p>
                </section>
              </aside>
            </div>
          </>
        )}
      </main>
      {predictionsOpen && auth && (
        <div className="modal-backdrop" role="presentation" onMouseDown={(event) => {
          if (event.target === event.currentTarget) setPredictionsOpen(false)
        }}>
          <section className="predictions-modal" role="dialog" aria-modal="true" aria-labelledby="prediction-history-heading">
            <div className="modal-header fan-hub-header">
              <button className="modal-close" type="button" aria-label="Close my predictions" onClick={() => setPredictionsOpen(false)}>×</button>
              <p className="eyebrow">YOUR MATCH, YOUR CROWD, YOUR CALLS</p>
              <h2 id="prediction-history-heading">My fan hub</h2>
              <p className="auth-modal-copy">Your form, match memories, crowd pulse, and settled prediction cards.</p>
              <div className="fan-hub-tabs" role="tablist" aria-label="Fan hub sections">
                {([
                  ['overview', 'Overview'],
                  ['calls', 'My calls'],
                  ['pulse', 'Crowd pulse'],
                  ['innings', 'Highlights'],
                ] as const).map(([id, label]) => (
                  <button
                    type="button"
                    role="tab"
                    aria-selected={fanHubTab === id}
                    className={fanHubTab === id ? 'fan-hub-tab active' : 'fan-hub-tab'}
                    onClick={() => setFanHubTab(id)}
                    key={id}
                  >
                    {label}
                  </button>
                ))}
              </div>
            </div>
            <div className="modal-scroll">
            {fanHubMessage && <p className="success-copy" role="status">{fanHubMessage}</p>}
            {fanHubTab === 'overview' && fanStats && (
              <div className="fan-overview">
                <div className="prediction-stats">
                  <div><strong>{fanStats.totalPoints}</strong><span>Total points</span></div>
                  <div><strong>{fanStats.accuracyPercent}%</strong><span>Accuracy</span></div>
                  <div><strong>{fanStats.currentStreak}</strong><span>Current streak</span></div>
                  <div><strong>{fanStats.bestStreak}</strong><span>Best streak</span></div>
                </div>
                <div className="fan-badges">
                  {fanStats.badges.length > 0 ? fanStats.badges.map((badge) => (
                    <article className="fan-badge" key={badge.id}>
                      <span aria-hidden="true">✦</span>
                      <div><strong>{badge.label}</strong><small>{badge.description}</small></div>
                    </article>
                  )) : (
                    <div className="fan-badge-empty">Make your first prediction to start earning badges.</div>
                  )}
                </div>
              </div>
            )}
            {fanHubTab === 'pulse' && (
              <div className="pulse-history">
                {pulseHistory.length > 0 ? pulseHistory.map((pulse) => (
                  <article key={pulse.pollId}>
                    <div><span>{formatInningsLabel(pulse.innings)} · Over {pulse.over}</span><strong>{pulse.actualRuns} runs</strong></div>
                    <p>Crowd picked <b>{pulse.crowdPick}</b> with {pulse.crowdPercentage}% of {pulse.totalVotes} votes.</p>
                  </article>
                )) : <div className="prediction-history-empty"><strong>No completed crowd polls yet</strong><p>Vote in the live Fan Pulse panel.</p></div>}
              </div>
            )}
            {fanHubTab === 'innings' && (
              <div className="innings-highlights">
                {inningsSummaries.length > 0 ? inningsSummaries.map((summary) => (
                  <article key={`${summary.innings}-${summary.runs}`}>
                    <div className="innings-highlight-score">
                      <div><span>{summary.team}</span><strong>{summary.runs}/{summary.wickets}</strong></div>
                      <span>{summary.overs} overs</span>
                    </div>
                    {summary.highlights.map((highlight, index) => (
                      <div className="innings-highlight" key={`${summary.innings}-${index}`}>
                        <span>{String(index + 1).padStart(2, '0')}</span>
                        <div><strong>{highlight.title}</strong><p>{highlight.text}</p></div>
                      </div>
                    ))}
                    <button
                      className="button button-quiet"
                      type="button"
                      onClick={() => void shareText(
                        `${summary.team} innings highlights`,
                        `${summary.team} ${summary.runs}/${summary.wickets} in ${summary.overs} overs. ${summary.highlights.map((highlight) => highlight.text).join(' ')}`,
                      )}
                    >
                      Share highlights
                    </button>
                  </article>
                )) : <div className="prediction-history-empty"><strong>No completed innings yet</strong><p>Three grounded highlights will appear here at innings end.</p></div>}
              </div>
            )}
            {fanHubTab === 'calls' && (
              <>
            <div className="prediction-stats">
              <div><strong>{predictionHistory.reduce((sum, item) => sum + (item.pointsScored ?? 0), 0)}</strong><span>Total points</span></div>
              <div><strong>{predictionHistory.length}</strong><span>Predictions</span></div>
              <div><strong>{predictionHistory.filter((item) => item.pointsScored === 10).length}</strong><span>Exact calls</span></div>
            </div>
            {predictionHistoryLoading ? (
              <div className="prediction-history-state">Loading your predictions…</div>
            ) : predictionHistoryError ? (
              <div className="prediction-history-state inline-error" role="alert">{predictionHistoryError}</div>
            ) : predictionHistory.length === 0 ? (
              <div className="prediction-history-empty">
                <span aria-hidden="true">↗</span>
                <strong>No predictions yet</strong>
                <p>Make your first call for the next over.</p>
                <button className="button button-primary" type="button" onClick={() => {
                  setPredictionsOpen(false)
                  document.getElementById('predictions')?.scrollIntoView({ behavior: 'smooth' })
                }}>Make a prediction</button>
              </div>
            ) : (
              <ol className="prediction-history-list">
                {predictionHistory.map((item) => {
                  const pending = item.pointsScored === null
                  const exact = item.pointsScored === 10
                  return (
                    <li key={item.id}>
                      <div className="prediction-history-over">
                        <strong>Over {item.over}</strong>
                        <span>{item.teamName || 'Match'} · {formatInningsLabel(item.innings)}</span>
                      </div>
                      <div className="prediction-history-call">
                        <span>Your call</span>
                        <strong>{item.selection || item.bucket}{item.market === 'next-over' ? ' runs' : ''}</strong>
                      </div>
                      <div className="prediction-history-result">
                        <span>Actual</span>
                        <strong>{item.result ?? (item.actualRuns === null ? 'In progress' : `${item.actualRuns} runs`)}</strong>
                      </div>
                      <span className={`prediction-outcome ${pending ? 'outcome-pending' : exact ? 'outcome-exact' : item.pointsScored === 3 ? 'outcome-near' : 'outcome-missed'}`}>
                        {pending ? 'Pending' : exact ? 'Exact +10' : item.pointsScored === 3 ? 'Near +3' : 'No points'}
                      </span>
                      {item.pointsScored !== null && (
                        <button
                          className="prediction-share"
                          type="button"
                          onClick={() => void shareText(
                            'I called it on Krikbuzz Live',
                            `${item.teamName || 'My team'} · ${formatInningsLabel(item.innings)}, over ${item.over}: I called ${item.selection || item.bucket}. ${(item.pointsScored ?? 0) > 0 ? `${item.pointsScored} points earned!` : 'The next call is coming.'}`,
                          )}
                        >
                          Share
                        </button>
                      )}
                    </li>
                  )
                })}
              </ol>
            )}
              </>
            )}
            </div>
          </section>
        </div>
      )}
      {settingsOpen && auth && (
        <div className="modal-backdrop" role="presentation" onMouseDown={(event) => {
          if (event.target === event.currentTarget) setSettingsOpen(false)
        }}>
          <section className="settings-modal" role="dialog" aria-modal="true" aria-labelledby="settings-heading">
            <div className="modal-header">
              <button className="modal-close" type="button" aria-label="Close account settings" onClick={() => setSettingsOpen(false)}>×</button>
              <p className="eyebrow">YOUR KRIKBUZZ ACCOUNT</p>
              <h2 id="settings-heading">Account settings</h2>
              <p className="auth-modal-copy">Manage how your profile appears to other cricket fans.</p>
            </div>
            <div className="modal-scroll">
            <form className="settings-form" onSubmit={saveProfile}>
              <div className="settings-section-heading">
                <strong>Profile</strong>
                <span>{auth.user.role === 'admin' ? 'Administrator' : 'Fan account'}</span>
              </div>
              <label>
                Display name
                <input value={profileName} onChange={(event) => setProfileName(event.target.value)} maxLength={100} required />
              </label>
              <label>
                Email
                <input value={auth.user.email} disabled />
                <small className={auth.user.emailVerified ? 'verified-status' : 'unverified-status'}>
                  {auth.user.emailVerified ? 'Verified email' : 'Not verified yet'}
                </small>
              </label>
              <button className="button button-primary" type="submit" disabled={profileBusy || profileName.trim().length === 0}>Save profile</button>
            </form>
            {!auth.user.emailVerified && (
              <div className="settings-form">
                <div className="settings-section-heading"><strong>Verify your email</strong></div>
                {!verificationPending ? (
                  <button className="button button-primary" type="button" disabled={profileBusy} onClick={() => void requestEmailVerification()}>
                    Send verification code
                  </button>
                ) : (
                  <form className="otp-inline-form" onSubmit={confirmEmailVerification}>
                    <label>
                      Six-digit code
                      <input value={verificationCode} onChange={(event) => setVerificationCode(event.target.value.replace(/\D/g, '').slice(0, 6))} inputMode="numeric" pattern="[0-9]{6}" autoComplete="one-time-code" required />
                    </label>
                    <button className="button button-primary" type="submit" disabled={profileBusy}>Verify email</button>
                  </form>
                )}
              </div>
            )}
            <div className="settings-form">
              <div className="settings-section-heading"><strong>Change email</strong></div>
              {!emailChangePending ? (
                <form className="settings-form-nested" onSubmit={requestEmailChange}>
                  <label>
                    New email
                    <input type="email" value={newEmail} onChange={(event) => setNewEmail(event.target.value)} autoComplete="email" required />
                  </label>
                  <button className="button button-quiet" type="submit" disabled={profileBusy}>Send code</button>
                </form>
              ) : (
                <form className="otp-inline-form" onSubmit={confirmEmailChange}>
                  <label>
                    Code sent to {newEmail}
                    <input value={emailChangeCode} onChange={(event) => setEmailChangeCode(event.target.value.replace(/\D/g, '').slice(0, 6))} inputMode="numeric" pattern="[0-9]{6}" autoComplete="one-time-code" required />
                  </label>
                  <button className="button button-primary" type="submit" disabled={profileBusy}>Confirm new email</button>
                </form>
              )}
            </div>
            <form className="settings-form settings-password" onSubmit={changePassword}>
              <div className="settings-section-heading"><strong>Change password</strong></div>
              <label>
                Current password
                <input type="password" value={currentPassword} onChange={(event) => setCurrentPassword(event.target.value)} autoComplete="current-password" required />
              </label>
              <label>
                New password
                <input type="password" value={newPassword} onChange={(event) => setNewPassword(event.target.value)} autoComplete="new-password" minLength={8} maxLength={128} required />
              </label>
              <button className="button button-dark" type="submit" disabled={profileBusy}>Update password</button>
            </form>
            {profileError && <p className="inline-error" role="alert">{profileError}</p>}
            {profileMessage && <p className="success-copy" role="status">{profileMessage}</p>}
            </div>
          </section>
        </div>
      )}
      {authOpen && (
        <div
          className="modal-backdrop"
          role="presentation"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) setAuthOpen(false)
          }}
        >
          <div
            ref={authDialogRef}
            className="auth-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="auth-modal-heading"
            onKeyDown={handleAuthDialogKeyDown}
          >
            <div className="modal-header auth-modal-header">
              <button
                className="modal-close"
                type="button"
                aria-label="Close sign in"
                onClick={() => setAuthOpen(false)}
              >
                ×
              </button>
              <span className="auth-modal-mark" aria-hidden="true">K</span>
              <p className="eyebrow">JOIN KRIKBUZZ LIVE</p>
              <h2 id="auth-modal-heading">{signupPending ? 'Verify your email' : authMode === 'signup' ? 'Create your fan account' : 'Welcome back, cricket fan'}</h2>
              <p className="auth-modal-copy">
                {signupPending
                  ? `We sent a six-digit code to ${signupPending.user.email}. Verify it to activate your fan account.`
                  : authMode === 'signup'
                  ? 'Predict the next over, join chat and follow the live match.'
                  : 'Sign in to make predictions and join the conversation.'}
              </p>
            </div>
            <div className="modal-scroll">
            {!signupPending && <div className="auth-tabs" role="group" aria-label="Account action">
              <button
                className={authMode === 'login' ? 'auth-tab active-tab' : 'auth-tab'}
                type="button"
                aria-pressed={authMode === 'login'}
                onClick={() => {
                  setAuthMode('login')
                  setEmailTouched(false)
                  setAuthError('')
                  setAuthMessage('')
                }}
              >
                Sign in
              </button>
              <button
                className={authMode === 'signup' ? 'auth-tab active-tab' : 'auth-tab'}
                type="button"
                aria-pressed={authMode === 'signup'}
                onClick={() => {
                  setAuthMode('signup')
                  setEmailTouched(false)
                  setAuthError('')
                  setAuthMessage('')
                }}
              >
                Create account
              </button>
            </div>}
            {signupPending ? (
              <form className="auth-form auth-modal-form" onSubmit={confirmSignup}>
                <label>
                  Six-digit verification code
                  <input
                    value={signupCode}
                    onChange={(event) => setSignupCode(event.target.value.replace(/\D/g, '').slice(0, 6))}
                    inputMode="numeric"
                    pattern="[0-9]{6}"
                    autoComplete="one-time-code"
                    autoFocus
                    required
                  />
                </label>
                {authError && <p className="inline-error" role="alert">{authError}</p>}
                <button className="button button-dark button-full" type="submit" disabled={authBusy || signupCode.length !== 6}>
                  {authBusy ? 'Verifying…' : 'Verify and activate account'}
                </button>
                <button className="forgot-password-link" type="button" disabled={authBusy} onClick={() => void resendSignupCode()}>
                  Send a new code
                </button>
                {authMessage && <p className="success-copy" role="status">{authMessage}</p>}
                <button className="auth-back-link" type="button" onClick={() => {
                  setSignupPending(null)
                  setSignupCode('')
                  setAuthError('')
                }}>
                  Use a different email
                </button>
              </form>
            ) : <form className="auth-form auth-modal-form" onSubmit={submitAuth}>
              {authMode === 'signup' && (
                <label>
                  Display name
                  <input
                    ref={authNameRef}
                    value={authName}
                    onChange={(event) => {
                      setAuthName(event.target.value)
                      setDisplayNameAvailable(null)
                      setDisplayNameChecking(false)
                    }}
                    autoComplete="name"
                    maxLength={100}
                    required
                  />
                  {displayNameChecking && <small className="display-name-status">Checking availability…</small>}
                  {!displayNameChecking && displayNameAvailable === true && (
                    <small className="display-name-status display-name-available">Display name is available.</small>
                  )}
                  {!displayNameChecking && displayNameAvailable === false && (
                    <small className="display-name-status display-name-unavailable" role="alert">
                      That display name is already taken. Please choose another.
                    </small>
                  )}
                </label>
              )}
              <label>
                {authMode === 'signup' ? 'Email' : 'Email or display name'}
                <input
                  ref={authEmailRef}
                  type={authMode === 'signup' ? 'email' : 'text'}
                  value={authEmail}
                  onChange={(event) => {
                    setAuthEmail(event.target.value)
                    setEmailTouched(false)
                  }}
                  onBlur={() => authMode === 'signup' && setEmailTouched(true)}
                  pattern={authMode === 'signup' ? '[^\\s@]+@[^\\s@]+\\.[^\\s@]{2,}' : undefined}
                  autoComplete={authMode === 'signup' ? 'email' : 'username'}
                  maxLength={320}
                  required
                />
                {authMode === 'signup' && emailTouched && !/^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(authEmail) && (
                  <small className="email-validation-error" role="alert">Enter a valid email such as name@example.com.</small>
                )}
              </label>
              <label>
                Password
                <input
                  type="password"
                  value={authPassword}
                  onChange={(event) => setAuthPassword(event.target.value)}
                  autoComplete={authMode === 'signup' ? 'new-password' : 'current-password'}
                  minLength={authMode === 'signup' ? 8 : 1}
                  maxLength={128}
                  required
                />
              </label>
              {authError && <p className="inline-error" role="alert">{authError}</p>}
              <button className="button button-dark button-full" type="submit" disabled={authBusy || (authMode === 'signup' && displayNameAvailable === false)}>
                {authBusy ? 'Please wait…' : authMode === 'signup' ? 'Create fan account' : 'Sign in'}
              </button>
            </form>}
            {authMode === 'login' && (
              <button className="forgot-password-link" type="button" onClick={() => {
                setResetEmail(authEmail)
                setAuthOpen(false)
                setResetOpen(true)
              }}>
                Forgot password?
              </button>
            )}
            <p className="auth-trust-copy">Secure password storage · Fan role by default</p>
            </div>
          </div>
        </div>
      )}
      {resetOpen && (
        <div className="modal-backdrop" role="presentation" onMouseDown={(event) => {
          if (event.target === event.currentTarget) setResetOpen(false)
        }}>
          <section className="auth-modal" role="dialog" aria-modal="true" aria-labelledby="reset-heading">
            <div className="modal-header">
              <button className="modal-close" type="button" aria-label="Close password reset" onClick={() => setResetOpen(false)}>×</button>
              <p className="eyebrow">SECURE ACCOUNT RECOVERY</p>
              <h2 id="reset-heading">{resetCodeSent ? 'Enter your reset code' : 'Reset your password'}</h2>
              <p className="auth-modal-copy">{resetCodeSent ? 'Enter the six-digit code from your email and choose a new password.' : 'We will email a short-lived six-digit code to your account address.'}</p>
            </div>
            <div className="modal-scroll">
            {!resetCodeSent ? (
              <form className="auth-form" onSubmit={requestPasswordReset}>
                <label>Email<input type="email" value={resetEmail} onChange={(event) => setResetEmail(event.target.value)} autoComplete="email" required /></label>
                <button className="button button-dark button-full" type="submit" disabled={resetBusy}>{resetBusy ? 'Sending…' : 'Send reset code'}</button>
              </form>
            ) : (
              <form className="auth-form" onSubmit={completePasswordReset}>
                <label>Six-digit code<input value={resetCode} onChange={(event) => setResetCode(event.target.value.replace(/\D/g, '').slice(0, 6))} inputMode="numeric" pattern="[0-9]{6}" autoComplete="one-time-code" required /></label>
                <label>New password<input type="password" value={resetPassword} onChange={(event) => setResetPassword(event.target.value)} minLength={8} autoComplete="new-password" required /></label>
                <button className="button button-dark button-full" type="submit" disabled={resetBusy}>{resetBusy ? 'Updating…' : 'Set new password'}</button>
              </form>
            )}
            {resetError && <p className="inline-error" role="alert">{resetError}</p>}
            {resetMessage && <p className="success-copy" role="status">{resetMessage}</p>}
            </div>
          </section>
        </div>
      )}
      {loadState === 'ready' && match && (
        <div className={`ask-widget ${askOpen ? 'ask-widget-open' : ''}`} id="ask-widget">
          {askOpen ? (
            <section
              className="panel ask-panel ask-popup"
              role="dialog"
              aria-modal="false"
              aria-labelledby="ask-heading"
              onKeyDown={(event) => {
                if (event.key === 'Escape') closeAsk()
              }}
            >
              <div className="ask-heading">
                <span className="ask-spark" aria-hidden="true">✦</span>
                <div>
                  <p className="eyebrow">GROUNDED IN THIS MATCH</p>
                  <h2 id="ask-heading">Ask the match</h2>
                </div>
                <span className="ai-tag">AI ASSISTANT</span>
                <button
                  className="ask-close"
                  type="button"
                  aria-label="Close Ask the match"
                  onClick={closeAsk}
                >
                  ×
                </button>
              </div>
              <p className="panel-copy">Get an answer from the stored scorecard. If the match data can’t answer, we’ll say so.</p>
              <div className="ask-suggestions" role="group" aria-label="Suggested questions">
                <button type="button" onClick={() => setQuestion('Who is the top scorer?')}>Top scorer</button>
                <button type="button" onClick={() => setQuestion('What is the current score?')}>Current score</button>
                <button type="button" onClick={() => setQuestion('What happened on the last ball?')}>Last ball</button>
                <button type="button" onClick={() => setQuestion('What is the required run rate?')}>Chase equation</button>
                <button type="button" onClick={() => setQuestion('Who is the top bowler?')}>Top bowler</button>
                <button type="button" onClick={() => setQuestion('How many boundaries have they hit?')}>Boundaries</button>
                <button type="button" onClick={() => setQuestion('What is the projected score?')}>Projection</button>
                <button type="button" onClick={() => setQuestion('How many runs were scored this over?')}>This over</button>
                <button type="button" onClick={() => setQuestion('How do predictions work?')}>Prediction rules</button>
                <button type="button" onClick={() => setQuestion('How do leaderboard points work?')}>Leaderboard</button>
                <button type="button" onClick={() => setQuestion('What is the fan chat limit?')}>Fan chat rules</button>
                <button type="button" onClick={() => setQuestion('What can I ask you?')}>What can I ask?</button>
              </div>
              <form className="ask-form" onSubmit={submitQuestion}>
                <label className="sr-only" htmlFor="match-question">Ask a question about this match</label>
                <input
                  ref={askQuestionRef}
                  id="match-question"
                  value={question}
                  onChange={(event) => setQuestion(event.target.value)}
                  maxLength={500}
                  placeholder="Try “Who is the top scorer?”"
                  required
                />
                <button
                  className={`voice-button ${voiceListening ? 'voice-listening' : ''}`}
                  type="button"
                  aria-label={voiceListening ? 'Listening for your question' : 'Ask using your voice'}
                  onClick={() => voiceListening ? stopVoiceQuestion() : void startVoiceQuestion()}
                  disabled={!voiceSupported || askBusy}
                  title={voiceSupported ? 'Ask using your voice' : 'Voice input is not supported by this browser'}
                >
                  {voiceListening ? 'Stop & ask' : 'Voice'}
                </button>
                <button className="button button-primary" type="submit" disabled={askBusy || question.trim().length === 0}>
                  {askBusy ? 'Thinking…' : 'Ask'}
                </button>
              </form>
              {speechSupported && (
                <label className="read-aloud-option">
                  <input
                    type="checkbox"
                    checked={readAnswersAloud}
                    onChange={toggleReadAloud}
                  />
                  Read voice answers aloud
                </label>
              )}
              {answer && (
                <div className="answer-card answer-card-with-action" role="status">
                  <p>{answer}</p>
                  {speechSupported && (
                    <button
                      className="answer-speak-button"
                      type="button"
                      onClick={toggleAnswerSpeech}
                      aria-label={answerSpeaking ? 'Stop reading answer' : 'Read answer aloud'}
                    >
                      {answerSpeaking ? 'Stop reading' : 'Read aloud'}
                    </button>
                  )}
                </div>
              )}
              {askError && <p className="inline-error" role="alert">{askError}</p>}
            </section>
          ) : (
            <button
              ref={askLauncherRef}
              className="ask-launcher"
              type="button"
              aria-haspopup="dialog"
              aria-expanded={false}
              onClick={() => setAskOpen(true)}
            >
              <span aria-hidden="true">✦</span>
              Ask the match
            </button>
          )}
        </div>
      )}
      <footer className="site-footer">
        <a className="brand footer-brand" href="#top">
          <span className="brand-mark" aria-hidden="true">K</span>
          <span className="brand-name">krikbuzz<span>live</span></span>
        </a>
        <span>
          Made for every ball. {deliveryPace === 'cinematic'
            ? 'Cinematic view: richer delivery presentation.'
            : 'Fast view: compact 2.8-second live updates.'}
        </span>
        <a href={`${API_BASE}/api/health`} target="_blank" rel="noreferrer">API status</a>
      </footer>
    </div>
  )
}

export default App

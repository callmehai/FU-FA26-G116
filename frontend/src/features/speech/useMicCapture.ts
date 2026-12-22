import { useEffect, useRef, useState } from 'react'
import { sendSpeechClip } from '../../api/speech'
import { ApiError } from '../../api/client'
import { isApiError } from '../../lib/errors'
import { ClipCutter, SAMPLE_RATE } from './clipCutter'
import { clipStore, type StoredClip } from './clipStore'
import { MIC_PROCESSING } from '../../lib/micProcessing'
import { readMicInWorker, type MicTap } from '../recordings/micWorkerReader'
import { encodeWav, Resampler } from './wav'
// Always a file of our own origin: Vite would inline a file this small as a data: URL, which the test server's CSP
// (script-src 'self') refuses to run as a worklet.
import speechTapUrl from './speechTap.worklet.js?url&no-inline'

/**
 * SCRUM-109 — captures the signed-in person's own mic and sends what they say a sentence at a time. Nothing here can
 * capture anyone else: the server takes sentences only from their speaker's session. A guest's mic is captured the
 * same way, on the guest's session (SCRUM-129).
 *
 * Two things come from AI-eCabinet. A sentence waits on the device (clipStore) until the server has it, so a closed
 * tab or a dropped network loses nothing. And one tab at a time records a person's mic in a meeting (a Web Lock): two
 * tabs of the same person would write every sentence twice.
 */

/** `elsewhere`: another tab of this browser records this meeting; this one can take over. */
export type CaptureState = 'off' | 'starting' | 'listening' | 'speaking' | 'error' | 'elsewhere'

export interface MicCapture {
  state: CaptureState
  /** Why the mic could not be opened, in words for the person. */
  error: string | null
  /** 0–1, for a meter; updated a few times a second. */
  level: number
  /** Sentences waiting to be sent or being sent. */
  waiting: number
  /** Of those, the ones that already failed once and are being retried: something is wrong, not just slow. */
  retrying: number
  /** The server has no transcriber running (MSG312): nothing becomes words until it is back. */
  engineDown: boolean
  /** Sentences the server turned down for good (not an outage, which is retried). */
  refused: number
  /** This meeting's sentences still on the device, oldest first, for the person's "my clips" list. */
  pending: PendingClip[]
  /** Record in this tab, stopping the one that does now. */
  takeOver: () => void
}

export interface PendingClip {
  id: string
  startedAt: Date
  durationMs: number
  sending: boolean
  /** How many times sending it failed and it was put back to wait. */
  attempts: number
}

interface Pending {
  id: string
  meetingId: string
  startedAt: Date
  durationMs: number
  audio: Blob
  attempt: number
  sending: boolean
  dueAt: number
}

const PARALLEL = 2
const MAX_WAIT_MS = 30_000
/** A short meeting holds a few dozen sentences; past this the oldest waiting ones go, not the tab's memory. */
const MAX_QUEUE = 200

/** What the browser said, turned into what to do about it. */
function micError(error: unknown) {
  const name = error instanceof DOMException ? error.name : ''
  if (name === 'NotAllowedError') return 'Trình duyệt chưa cho dùng micro.'
  if (name === 'NotFoundError' || name === 'OverconstrainedError') return 'Không tìm thấy micro.'
  if (name === 'NotReadableError') return 'Micro đang bị ứng dụng khác dùng.'
  return 'Không mở được micro.'
}

/**
 * The call's mic, opened again for the sentence tap. LiveKit names the browser's choice `default`, a device id only
 * Chromium on a desktop has: Safari on an iPhone answers `{ exact: 'default' }` with OverconstrainedError, so nothing a
 * phone said was ever cut into sentences while the call itself carried it fine (team test 02/12/2026). The browser's
 * choice is asked for without an id; a named device that has gone (unplugged, renamed after a permission prompt)
 * falls back to it rather than to no capture.
 */
async function openMic(deviceId: string | undefined) {
  const named = deviceId && deviceId !== 'default' ? deviceId : undefined
  const ask = (id?: string) =>
    navigator.mediaDevices.getUserMedia({ audio: { ...(id ? { deviceId: { exact: id } } : {}), ...MIC_PROCESSING } })
  if (!named) return ask()
  try {
    return await ask(named)
  } catch (failure) {
    const name = failure instanceof DOMException ? failure.name : ''
    if (name !== 'OverconstrainedError' && name !== 'NotFoundError') throw failure
    return ask()
  }
}

/** A server error worth retrying: it may pass. Anything else is the sentence's own fault and never will. */
const retryable = (error: unknown) =>
  !(error instanceof ApiError) || error.status >= 500 || error.status === 408 || error.status === 429

const lockName = (meetingId: string, owner: string) => `trustcabinet-mic:${meetingId}:${owner}`
/** How long, and how often, to wait for a mic lock a page that just went away may still hold. */
const LOCK_RETRY_MS = 400
const LOCK_RETRIES = 3

/** A sentence kept before owners were stored is a member's: until SCRUM-129 only members recorded. */
const ownedBy = (clip: StoredClip, owner: string) =>
  clip.owner === owner || (clip.owner === undefined && !owner.startsWith('guest:'))

/**
 * `owner` is whose mic this is (`user:{id}` or `guest:{invitationId}`): only their own sentences left on this device
 * are sent again. `onSaved` runs when the server has stored one, for a page no hub event tells (a guest's).
 */
export function useMicCapture(
  meetingId: string,
  active: boolean,
  deviceId: string | undefined,
  owner: string,
  onSaved?: () => void,
): MicCapture {
  const [state, setState] = useState<CaptureState>('off')
  const [error, setError] = useState<string | null>(null)
  const [level, setLevel] = useState(0)
  const [waiting, setWaiting] = useState(0)
  const [retrying, setRetrying] = useState(0)
  const [engineDown, setEngineDown] = useState(false)
  const [refused, setRefused] = useState(0)
  const [claim, setClaim] = useState(0)
  const [pending, setPending] = useState<PendingClip[]>([])
  // The queue outlives a capture session: switching the mic off must not drop what was already said.
  const queue = useRef<Pending[]>([])
  const timer = useRef<number | undefined>(undefined)
  const pumpRef = useRef<() => void>(() => undefined)
  const countRef = useRef<() => void>(() => undefined)
  const savedRef = useRef(onSaved)
  /** The mic lock this tab last held, so a run of the capture effect takes its own lock back rather than yield. */
  const heldHere = useRef<string | null>(null)
  useEffect(() => {
    savedRef.current = onSaved
  }, [onSaved])

  useEffect(() => {
    const pump = () => {
      window.clearTimeout(timer.current)
      const now = Date.now()
      for (const item of queue.current) {
        if (queue.current.filter((q) => q.sending).length >= PARALLEL) break
        if (item.sending || item.dueAt > now) continue
        item.sending = true
        count()
        sendSpeechClip(item.meetingId, item.id, item.audio, item.startedAt, item.durationMs).then(
          () => {
            setEngineDown(false)
            settle(item)
            savedRef.current?.()
          },
          (failure: unknown) => {
            if (retryable(failure)) {
              item.sending = false
              item.attempt++
              item.dueAt = Date.now() + Math.min(MAX_WAIT_MS, 1000 * 2 ** (item.attempt - 1))
              setEngineDown(isApiError(failure, 503, 'MSG312'))
              count()
              schedule()
            } else {
              setRefused((n) => n + 1)
              settle(item)
            }
          },
        )
      }
      schedule()
    }
    const settle = (item: Pending) => {
      queue.current = queue.current.filter((q) => q !== item)
      void clipStore.remove(item.id)
      count()
      pump()
    }
    const count = () => {
      setWaiting(queue.current.length)
      setRetrying(queue.current.filter((q) => q.attempt > 0).length)
      setPending(
        queue.current
          .filter((q) => q.meetingId === meetingId)
          .map((q) => ({ id: q.id, startedAt: q.startedAt, durationMs: q.durationMs, sending: q.sending, attempts: q.attempt })),
      )
    }
    countRef.current = count
    const schedule = () => {
      const next = queue.current.filter((q) => !q.sending).reduce((at, q) => Math.min(at, q.dueAt), Infinity)
      if (next !== Infinity) timer.current = window.setTimeout(pump, Math.max(0, next - Date.now()))
    }
    pumpRef.current = pump
    let gone = false
    // What an earlier visit could not send, on this meeting or another: the server tells which it still takes.
    void clipStore.all().then((stored) => {
      if (gone) return
      const known = new Set(queue.current.map((q) => q.id))
      for (const clip of stored)
        if (!known.has(clip.id) && ownedBy(clip, owner))
          queue.current.push({
            id: clip.id,
            meetingId: clip.meetingId,
            startedAt: new Date(clip.startedAt),
            durationMs: clip.durationMs,
            audio: clip.audio,
            attempt: 0,
            sending: false,
            dueAt: 0,
          })
      count()
      pump()
    })
    pump()
    return () => {
      gone = true
      window.clearTimeout(timer.current)
    }
  }, [meetingId, owner])

  useEffect(() => {
    if (!active) return
    let stopped = false
    let stream: MediaStream | undefined
    let context: AudioContext | undefined
    let reader: MicTap | null = null
    const cutter = new ClipCutter()
    // Samples fed to the cutter so far. A sentence is dated back from the newest sample, which is "now", not forward
    // from when capture began: a machine that drops audio frames (busy CPU, a tab in the background) would otherwise
    // count fewer samples than seconds passed and file every later sentence minutes early (team test 02/12/2026).
    let fed = 0
    let lastLevelAt = 0

    const enqueue = (clips: ReturnType<ClipCutter['push']>) => {
      for (const clip of clips) {
        const item: Pending = {
          id: crypto.randomUUID(),
          meetingId,
          startedAt: new Date(Date.now() - ((fed - clip.startSample) / SAMPLE_RATE) * 1000),
          durationMs: (clip.samples.length / SAMPLE_RATE) * 1000,
          audio: encodeWav(clip.samples, SAMPLE_RATE),
          attempt: 0,
          sending: false,
          dueAt: 0,
        }
        queue.current.push(item)
        void clipStore.put({
          id: item.id,
          meetingId,
          owner,
          startedAt: item.startedAt.toISOString(),
          durationMs: item.durationMs,
          audio: item.audio,
        })
        if (queue.current.length > MAX_QUEUE) {
          for (const dropped of queue.current.slice(0, -MAX_QUEUE)) void clipStore.remove(dropped.id)
          queue.current = queue.current.slice(-MAX_QUEUE)
        }
      }
      if (clips.length > 0) {
        countRef.current()
        pumpRef.current()
      }
    }

    let closed = false
    // iOS starts an AudioContext made outside a tap "suspended" (and "interrupted" by a call or the lock screen): no
    // audio reaches the tap, so no sentence is ever cut (Hải 20/11, phone in the room). Resume it, and again on the
    // next touch if the system refuses.
    const wake = () => {
      if (context && context.state !== 'running' && context.state !== 'closed') void context.resume().catch(() => undefined)
    }
    const close = () => {
      if (closed) return
      closed = true
      window.removeEventListener('pointerdown', wake, true)
      window.removeEventListener('touchend', wake, true)
      // Whatever was being said when the mic went off is still a sentence.
      enqueue(cutter.flush())
      reader?.release()
      stream?.getTracks().forEach((track) => track.stop())
      void context?.close()
    }

    /** 16 kHz samples from the mic, from the worker or the AudioContext alike. */
    const feed = (chunk: Float32Array) => {
      fed += chunk.length
      enqueue(cutter.push(chunk))
      const now = performance.now()
      if (now - lastLevelAt > 120) {
        lastLevelAt = now
        setLevel(Math.max(0, Math.min(1, (cutter.lastDb + 60) / 50)))
        setState(cutter.speaking ? 'speaking' : 'listening')
      }
    }
    /** The worker lost the mic after it had started (unplugged, or the browser took it): say so, as a failed open does. */
    const micLost = () => {
      if (closed) return
      close()
      setError('Micro đã bị ngắt.')
      setState('error')
    }

    async function start() {
      if (closed) return
      setState('starting')
      setError(null)
      try {
        const opened = await openMic(deviceId)
        // Switched off, left or taken over while the browser asked: close() ran before there was a mic to stop.
        if (closed) {
          opened.getTracks().forEach((track) => track.stop())
          return
        }
        stream = opened
        // ADR-0116 — read in a worker where the browser can: on the call room's AudioContext a busy laptop dropped
        // whole 10 ms frames, and every sentence crackled (team meeting 22/12/2026). Elsewhere, the AudioContext below.
        const track = opened.getAudioTracks()[0]
        const inWorker = track ? await readMicInWorker(track, feed, micLost, 'mic cá nhân') : null
        if (closed) {
          inWorker?.release()
          return
        }
        if (inWorker) {
          reader = inWorker
          setState('listening')
          return
        }
        context = new AudioContext()
        await context.audioWorklet.addModule(speechTapUrl)
        if (closed) return
        const source = context.createMediaStreamSource(stream)
        const tap = new AudioWorkletNode(context, 'speech-tap')
        const resampler = new Resampler(context.sampleRate, SAMPLE_RATE)
        tap.port.onmessage = (event: MessageEvent<Float32Array>) => feed(resampler.push(event.data))
        source.connect(tap)
        // WebKit only runs the nodes that lead to the speakers: the tap goes on to them through a silent gain.
        const silent = context.createGain()
        silent.gain.value = 0
        tap.connect(silent).connect(context.destination)
        context.onstatechange = wake
        window.addEventListener('pointerdown', wake, true)
        window.addEventListener('touchend', wake, true)
        if (context.state !== 'running') await context.resume().catch(() => undefined)
        setState('listening')
      } catch (failure) {
        if (closed) return
        // A mic that opened but cannot be listened to is let go, not left on behind the error.
        close()
        setError(micError(failure))
        setState('error')
      }
    }

    let release: (() => void) | undefined
    let retry: number | undefined
    const locks = typeof navigator !== 'undefined' ? navigator.locks : undefined
    const name = lockName(meetingId, owner)
    // The lock this tab held a moment ago is still ours: right after a reload the call's mic id arrives a beat after
    // the mic switches on, this effect runs again, and the lock the first run let go is not free yet. Asking politely
    // then found it "taken" and the tab said "Đang ghi ở tab khác" — nothing was written until the mic was switched
    // off and on (team test 02/12/2026). Our own lock is taken back; another tab's is waited for a little first, since
    // the page this reload replaced may not have let go yet either.
    const ours = heldHere.current === name
    const ask = (tries: number) => {
      if (!locks) return
      locks
        .request(name, claim > 0 || ours ? { steal: true } : { ifAvailable: true }, (lock) => {
          if (stopped) return
          if (!lock) {
            if (tries > 0) retry = window.setTimeout(() => ask(tries - 1), LOCK_RETRY_MS)
            else setState('elsewhere')
            return
          }
          heldHere.current = name
          void start()
          // Held for as long as this tab records.
          return new Promise<void>((resolve) => (release = resolve))
        })
        .catch(() => {
          // Another tab of this person took the mic over: this one stops and says so.
          if (stopped) return
          heldHere.current = null
          close()
          setState('elsewhere')
        })
    }
    if (!locks) void Promise.resolve().then(start)
    else ask(LOCK_RETRIES)

    return () => {
      stopped = true
      window.clearTimeout(retry)
      close()
      release?.()
    }
  }, [active, deviceId, meetingId, owner, claim])

  return {
    state: active ? state : 'off',
    error,
    level: active && state !== 'elsewhere' ? level : 0,
    waiting,
    retrying,
    engineDown,
    refused,
    pending,
    takeOver: () => setClaim((n) => n + 1),
  }
}

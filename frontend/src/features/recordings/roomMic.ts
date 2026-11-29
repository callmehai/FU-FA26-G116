import { completeRoomTake, beginRoomTake, sendRoomPart } from '../../api/recordings'
import { ApiError } from '../../api/client'
import { errorMessage, isApiError } from '../../lib/errors'
import { ROOM_MIC_PROCESSING } from '../../lib/micProcessing'
import type { RoomTakeSaved } from '../../types/recording'
import { levelDb, SAMPLE_RATE } from '../speech/clipCutter'
import { Resampler } from '../speech/wav'
// Always a file of our own origin: Vite would inline a file this small as a data: URL, which the test server's CSP
// (script-src 'self') refuses to run as a worklet.
import speechTapUrl from '../speech/speechTap.worklet.js?url&no-inline'
import type { ReaderMessage } from './roomMicReader.worker'
import { TakeRoller } from './takeRoller'
import { openChosenMic } from './micChoice'
import {
  BYTES_PER_SECOND,
  RoomTape,
  TapeClosed,
  TapeRefused,
  type SavedTape,
  type SendPart,
  type TapeStore,
} from './roomTape'

/**
 * ADR-0041 — one laptop as the room's microphone. Everything it hears goes into the meeting's open take; switching it
 * off saves the take, which the server appends to the room recording and transcribes again.
 */

/** What the browser said, turned into what to do about it. */
export function micError(error: unknown) {
  if (error instanceof DOMException) {
    if (error.name === 'NotAllowedError')
      return 'Trình duyệt chưa cho phép dùng micro. Hãy cho phép ở biểu tượng ổ khoá trên thanh địa chỉ.'
    if (error.name === 'NotFoundError' || error.name === 'OverconstrainedError')
      return 'Không tìm thấy micro trên máy này.'
    if (error.name === 'NotReadableError') return 'Micro đang bị ứng dụng khác dùng.'
  }
  return 'Không mở được micro.'
}

interface MicSource {
  /** 0–1, on the same scale as the per-mic meter. */
  level: () => number
  /** The mic itself: in a hybrid meeting the call room sends a copy of it to the people online (ADR-0072). */
  track: MediaStreamTrack | null
  release: () => void
}

/** How the mic's samples reach the take: its loudness for the meter, and how to stop it. */
interface Tap {
  level: () => number
  release: () => void
}

/** The meter's scale: -60 dBFS reads empty, -10 full. */
const meterLevel = (samples: Float32Array) => Math.max(0, Math.min(1, (levelDb(samples) + 60) / 50))

/** Chromium's reader of a track's raw frames. Not in the DOM library: the standard puts it in workers only. */
type TrackProcessorConstructor = new (init: { track: MediaStreamTrack }) => { readonly readable: ReadableStream<AudioData> }

/** A reader that has not delivered its first frame by then is given up for the AudioContext. */
const READER_START_MS = 3000
/** Skipped capture is reported in the console at most this often. */
const GAP_REPORT_MS = 5000

/**
 * ADR-0091 — the mic read frame by frame in a worker (Chrome, Edge, Opera). The samples stay on the mic's own clock and
 * off the page's thread. On an AudioContext, in the call room of a hybrid meeting, Chrome dropped whole 10 ms frames
 * after a few minutes, heard as crackling ("nổ"). Null where the browser has no such reader, or when it does not start:
 * the caller falls back to the AudioContext.
 */
async function readWithWorker(
  track: MediaStreamTrack,
  onBlock: (samples: Float32Array) => void,
  onFailed: () => void,
): Promise<Tap | null> {
  const Processor = (globalThis as { MediaStreamTrackProcessor?: TrackProcessorConstructor }).MediaStreamTrackProcessor
  if (!Processor || typeof Worker === 'undefined') return null
  // A copy of its own, so stopping the reader never touches the track the call room sends.
  const copy = track.clone()
  let worker: Worker
  try {
    const { readable } = new Processor({ track: copy })
    worker = new Worker(new URL('./roomMicReader.worker.ts', import.meta.url), { type: 'module' })
    worker.postMessage({ readable }, [readable])
  } catch {
    copy.stop()
    return null
  }
  let level = 0
  let resampler: Resampler | null = null
  let reportedAt = 0
  const started = await new Promise<boolean>((resolve) => {
    const timer = setTimeout(() => resolve(false), READER_START_MS)
    worker.onerror = () => {
      clearTimeout(timer)
      resolve(false)
    }
    worker.onmessage = (event: MessageEvent<ReaderMessage>) => {
      const message = event.data
      if (message.kind === 'started') {
        resampler = new Resampler(message.sampleRate, SAMPLE_RATE)
        clearTimeout(timer)
        resolve(true)
      } else if (message.kind === 'block' && resampler) {
        level = meterLevel(message.samples)
        onBlock(resampler.push(message.samples))
      } else if (message.kind === 'gap' && Date.now() - reportedAt >= GAP_REPORT_MS) {
        // The browser dropped audio before it reached the app: kept in the console to read when a take crackles.
        reportedAt = Date.now()
        console.warn(
          `[mic phòng] trình duyệt bỏ mất âm thanh: ${message.count} lần, tổng ${Math.round(message.missingMs)} ms`,
        )
      } else if (message.kind === 'failed') {
        // Before the first frame it is the AudioContext's turn; after it, the take has lost its mic.
        if (resampler) onFailed()
        else {
          clearTimeout(timer)
          resolve(false)
        }
      }
    }
  })
  if (!started) {
    worker.onmessage = null
    worker.terminate()
    copy.stop()
    return null
  }
  return {
    level: () => level,
    release: () => {
      worker.onmessage = null
      worker.terminate()
      copy.stop()
    },
  }
}

/** The mic through an AudioContext and the speech-tap worklet: Safari, Firefox, and wherever the worker cannot start. */
async function readWithContext(stream: MediaStream, onBlock: (samples: Float32Array) => void): Promise<Tap> {
  const context = new AudioContext()
  try {
    await context.audioWorklet.addModule(speechTapUrl)
  } catch (error) {
    void context.close()
    throw error
  }
  const tap = new AudioWorkletNode(context, 'speech-tap')
  const resampler = new Resampler(context.sampleRate, SAMPLE_RATE)
  let level = 0
  tap.port.onmessage = (event: MessageEvent<Float32Array>) => {
    level = meterLevel(event.data)
    onBlock(resampler.push(event.data))
  }
  context.createMediaStreamSource(stream).connect(tap)
  // WebKit only runs the nodes that lead to the speakers: the tap goes on to them through a silent gain.
  const silent = context.createGain()
  silent.gain.value = 0
  tap.connect(silent).connect(context.destination)
  void context.resume()
  return {
    level: () => level,
    release: () => {
      tap.port.onmessage = null
      void context.close()
    },
  }
}

/**
 * The laptop's mic as 16 kHz blocks, with automatic gain on (ROOM_MIC_PROCESSING, ADR-0092). Read in a worker
 * where the browser can (ADR-0091), through an AudioContext otherwise.
 */
async function openMic(
  onBlock: (samples: Float32Array) => void,
  onEnded: () => void,
  deviceId?: string,
): Promise<MicSource> {
  // The mic picked in the call room or on the mic card; a choice that is gone falls back to the default.
  const stream = await openChosenMic(ROOM_MIC_PROCESSING, deviceId)
  const track = stream.getAudioTracks()[0] ?? null
  let tap: Tap
  try {
    tap = (track && (await readWithWorker(track, onBlock, onEnded))) || (await readWithContext(stream, onBlock))
  } catch (error) {
    stream.getTracks().forEach((track) => track.stop())
    throw error
  }
  track?.addEventListener('ended', onEnded)
  return {
    level: tap.level,
    track,
    release: () => {
      track?.removeEventListener('ended', onEnded)
      tap.release()
      stream.getTracks().forEach((track) => track.stop())
    },
  }
}

/** The take was saved already (by another Secretary, or by the server after hours of silence): it takes nothing more. */
const closedTake = (error: unknown) => isApiError(error, 409, 'MSG362')

/** A failure worth trying again: the network, or a server error that may pass. Any other 4xx never will. */
const retryable = (error: unknown) =>
  !(error instanceof ApiError) || error.status >= 500 || error.status === 408 || error.status === 429

/** What the Secretary reads when the server turned a part down: why, and that the mic is off. */
export const refusedMessage = (reason: TapeRefused) => `${errorMessage(reason.cause)} Mic phòng đã dừng.`

/**
 * Sends one part; the server refusing the take for good reads as {@link TapeClosed}, and refusing the part itself (a
 * 400, a 413…) as {@link TapeRefused}, so it is not sent again and again.
 */
export function sendPart(recordingId: string): SendPart {
  return async (part, bytes, final) => {
    try {
      await sendRoomPart(recordingId, part, bytes, final)
    } catch (error) {
      if (closedTake(error) || isApiError(error, 404)) throw new TapeClosed()
      throw retryable(error) ? error : new TapeRefused(error)
    }
  }
}

const COMPLETE_RETRY_MS = [1000, 2000, 5000, 10000, 15000]

/** Saves the take, trying again through a network hiccup; one already saved, or gone, counts as saved. */
export async function saveTake(recordingId: string): Promise<RoomTakeSaved | null> {
  for (let attempt = 0; ; attempt++) {
    try {
      return await completeRoomTake(recordingId)
    } catch (error) {
      if (isApiError(error, 404) || closedTake(error)) return null
      if (!retryable(error) || attempt >= COMPLETE_RETRY_MS.length) throw error
      await new Promise<void>((resolve) => window.setTimeout(resolve, COMPLETE_RETRY_MS[attempt]))
    }
  }
}

export interface RoomMicEvents {
  /**
   * The mic stopped on its own: the device went away, or the take was saved elsewhere — or, `failed`, the server
   * turned a part down and the rest of the take could not be kept.
   */
  onLost: (message: string, failed?: boolean) => void
  /** `rolled`: saved on its own while the mic stays on (every few minutes, or full), not by switching it off. */
  onSaved: (saved: RoomTakeSaved | null, rolled: boolean) => void
}

/** Five seconds of headroom: a take rolls over before it reaches the server's limit, never at it. */
const ROLL_HEADROOM = 5 * BYTES_PER_SECOND

/**
 * Development only, to watch takes roll in seconds rather than minutes: `localStorage['tc:roomMicSplit'] = '10,5'`
 * splits at 10 s and cuts anyway 5 s later. Production builds drop this (`import.meta.env.DEV` is false there).
 */
function devSplit(): { splitSeconds?: number; maxExtraSeconds?: number } {
  if (!import.meta.env.DEV) return {}
  try {
    const [split, extra] = (localStorage.getItem('tc:roomMicSplit') ?? '').split(',').map(Number)
    return split > 0 ? { splitSeconds: split, maxExtraSeconds: extra >= 0 ? extra : undefined } : {}
  } catch {
    return {}
  }
}

export class RoomMic {
  private source: MicSource | null = null
  // The take recorded into, saved and opened anew about every five minutes, at a pause, while the mic stays on
  // (ADR-0072, ADR-0078). It hears the same samples as the take, so it needs no analyser or second mic of its own.
  private readonly roller = new TakeRoller<RoomTape>({
    bytesPerSecond: BYTES_PER_SECOND,
    bytesPerSample: 2,
    headroomBytes: ROLL_HEADROOM,
    ...devSplit(),
    close: (tape) => this.close(tape, true),
    open: () => this.fresh(false),
    onFailed: () => this.lost('Không mở được lượt ghi tiếp theo. Phần đã ghi vẫn được lưu.'),
  })
  // Stopped before the mic opened (the page was left while the browser asked): it is let go as soon as it opens.
  private stopped = false

  private readonly meetingId: string
  private readonly purpose: () => string
  private readonly store: TapeStore
  private readonly events: RoomMicEvents

  /** `purpose` is read when a take opens, so the one the Secretary confirmed last is stored with it. */
  constructor(meetingId: string, purpose: () => string, store: TapeStore, events: RoomMicEvents) {
    this.meetingId = meetingId
    this.purpose = purpose
    this.store = store
    this.events = events
  }

  level() {
    return this.source?.level() ?? 0
  }

  /** The open mic, or null while it opens or after it stopped. */
  track() {
    return this.source?.track ?? null
  }

  /** Seconds of audio waiting behind a part the server has not taken: the network is slow, nothing is lost. */
  behindSeconds() {
    return (this.roller.current?.behind() ?? 0) / BYTES_PER_SECOND
  }

  /**
   * Opens the mic and a take — a new one, or the one this device kept from a session cut off. `consent`: the
   * participants were told just now, which the server asks for before the meeting's first take. `deviceId`: the mic
   * picked in the call room; the default one otherwise.
   */
  async start(consent: boolean, saved?: SavedTape, deviceId?: string) {
    const taping = saved ? Promise.resolve(this.resume(saved)) : this.fresh(consent)
    taping.catch(() => undefined)
    let source: MicSource
    try {
      source = await openMic((samples) => this.roller.push(samples), this.unplugged, deviceId)
    } catch (error) {
      // No mic, no take: one already opened is saved empty at once, so the meeting holds no take nobody feeds.
      if (!saved) void taping.then((tape) => saveTake(tape.recordingId)).catch(() => undefined)
      throw new Error(micError(error))
    }
    if (this.stopped) {
      // Nobody is left to switch it off: the mic goes at once, as if it had never opened.
      source.release()
      if (!saved) void taping.then((tape) => saveTake(tape.recordingId)).catch(() => undefined)
      return
    }
    this.source = source
    try {
      await this.roller.into(taping)
    } catch (error) {
      this.source?.release()
      this.source = null
      throw error
    }
  }

  /**
   * Another mic picked in the call room while this one records: the take goes on from the new one, with no new take
   * and no gap worth hearing. If the new one cannot open, the old one keeps recording and the error is thrown.
   */
  async switchDevice(deviceId: string) {
    if (!this.source || this.stopped) return
    let next: MicSource
    try {
      next = await openMic((samples) => this.roller.push(samples), this.unplugged, deviceId)
    } catch (error) {
      throw new Error(micError(error))
    }
    if (!this.source || this.stopped) {
      next.release()
      return
    }
    const old = this.source
    this.source = next
    old.release()
  }

  private readonly unplugged = () => this.lost('Micro đã bị ngắt khỏi máy. Lượt ghi đến lúc đó vẫn được lưu.')

  /** Releases the mic, sends the rest and saves the take. Called while the mic is still opening, it never opens. */
  async stop() {
    this.stopped = true
    this.source?.release()
    this.source = null
    const tape = await this.roller.detach()
    if (tape) await this.close(tape, false)
  }

  private lost(message: string, failed = false) {
    void this.stop().catch(() => undefined)
    this.events.onLost(message, failed)
  }

  private async fresh(consent: boolean) {
    const opened = await beginRoomTake(this.meetingId, consent, this.purpose())
    return new RoomTape({
      meetingId: this.meetingId,
      recordingId: opened.recordingId,
      partSize: opened.partSize,
      maxBytes: opened.maxBytes,
      startedAt: Date.now(),
      send: sendPart(opened.recordingId),
      store: this.store,
      onClosed: () => this.lost('Lượt ghi đã được lưu ở nơi khác. Bật mic để ghi tiếp.'),
      onRefused: (reason) => this.lost(refusedMessage(reason), true),
    })
  }

  private resume(saved: SavedTape) {
    return RoomTape.resume(saved, {
      send: sendPart(saved.recordingId),
      store: this.store,
      onClosed: () => this.lost('Lượt ghi dở đã được lưu ở nơi khác. Bật mic để ghi tiếp.'),
      onRefused: (reason) => this.lost(refusedMessage(reason), true),
    })
  }

  private async close(tape: RoomTape, rolled: boolean) {
    try {
      await tape.finish()
    } catch (error) {
      // Saved elsewhere meanwhile: nothing left to save here.
      if (error instanceof TapeClosed) return
      // A part turned down: what the server took before it is still saved.
      if (!(error instanceof TapeRefused)) throw error
    }
    this.events.onSaved(await saveTake(tape.recordingId), rolled)
  }
}

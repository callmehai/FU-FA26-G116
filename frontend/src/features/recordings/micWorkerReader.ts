import { levelDb, SAMPLE_RATE } from '../speech/clipCutter'
import { Resampler } from '../speech/wav'
import type { ReaderMessage } from './roomMicReader.worker'

/** How a mic's samples reach the app: its loudness for a meter, and how to stop reading it. */
export interface MicTap {
  level: () => number
  release: () => void
}

/** A meter's scale: -60 dBFS reads empty, -10 full. */
export const meterLevel = (samples: Float32Array) => Math.max(0, Math.min(1, (levelDb(samples) + 60) / 50))

/** Chromium's reader of a track's raw frames. Not in the DOM library: the standard puts it in workers only. */
type TrackProcessorConstructor = new (init: { track: MediaStreamTrack }) => { readonly readable: ReadableStream<AudioData> }

/** A reader that has not delivered its first frame by then is given up for the AudioContext. */
const READER_START_MS = 3000
/** Skipped capture is reported in the console at most this often. */
const GAP_REPORT_MS = 5000

/**
 * ADR-0091, ADR-0116 — a mic read frame by frame in a worker (Chrome, Edge, Opera), as 16 kHz blocks. The samples stay
 * on the mic's own clock and off the page's thread. On an AudioContext in the call room, Chrome dropped whole 10 ms
 * frames, heard as crackling ("nổ"): first on the room mic (29/11/2026), then on a person's own laptop mic (22/12/2026).
 *
 * Null where the browser has no such reader, or when it does not start: the caller falls back to its AudioContext.
 * `onFailed` runs when the reader stops after it had started: the capture has lost its mic. `label` names the mic in
 * the console line that reports audio the browser dropped before the app saw it.
 */
export async function readMicInWorker(
  track: MediaStreamTrack,
  onBlock: (samples: Float32Array) => void,
  onFailed: () => void,
  label: string,
): Promise<MicTap | null> {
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
        // The browser dropped audio before it reached the app: kept in the console to read when a recording crackles.
        reportedAt = Date.now()
        console.warn(
          `[${label}] trình duyệt bỏ mất âm thanh: ${message.count} lần, tổng ${Math.round(message.missingMs)} ms`,
        )
      } else if (message.kind === 'failed') {
        // Before the first frame it is the AudioContext's turn; after it, the capture has lost its mic.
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

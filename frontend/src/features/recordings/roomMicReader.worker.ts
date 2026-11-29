/**
 * ADR-0091 — reads the room mic off the page's thread, frame by frame, as the capture delivers it.
 *
 * The page hands over the readable side of a MediaStreamTrackProcessor. Each AudioData frame (10 ms in Chrome) is
 * copied as mono float samples at the mic's own rate and gathered into blocks for the page, which resamples them and
 * records them as before. Nothing here runs on an AudioContext, so the samples never cross from the mic's clock to the
 * speakers', and a busy call room cannot starve it.
 */
import { BlockGatherer, CaptureGaps } from './captureGaps'

/** Samples per block sent to the page: about 43 ms at 48 kHz, as the worklet's blocks were. */
const BLOCK = 2048

export type ReaderMessage =
  | { kind: 'started'; sampleRate: number }
  | { kind: 'block'; samples: Float32Array }
  | { kind: 'gap'; ms: number; count: number; missingMs: number }
  | { kind: 'ended' }
  | { kind: 'failed'; message: string }

// The app compiles against the DOM library, where `self` is a Window; inside this worker it is the worker's scope.
const scope = self as unknown as {
  onmessage: ((event: MessageEvent<{ readable: ReadableStream<AudioData> }>) => void) | null
  postMessage: (message: ReaderMessage, transfer?: Transferable[]) => void
}

const post = (message: ReaderMessage, transfer?: Transferable[]) => scope.postMessage(message, transfer)

/** Channel 0 of a frame as float samples, whatever layout the browser chose. */
function monoSamples(frame: AudioData): Float32Array {
  const out = new Float32Array(frame.numberOfFrames)
  try {
    frame.copyTo(out, { planeIndex: 0, format: 'f32-planar' })
    return out
  } catch {
    // A browser that cannot convert while copying: read the frame as it is and take the first channel.
  }
  const channels = frame.numberOfChannels
  const planar = frame.format?.endsWith('-planar') ?? false
  const size = frame.allocationSize({ planeIndex: 0 })
  const raw = new ArrayBuffer(size)
  frame.copyTo(raw, { planeIndex: 0 })
  const step = planar ? 1 : channels
  if (frame.format?.startsWith('f32')) {
    const all = new Float32Array(raw)
    for (let i = 0; i < out.length; i++) out[i] = all[i * step]
  } else if (frame.format?.startsWith('s16')) {
    const all = new Int16Array(raw)
    for (let i = 0; i < out.length; i++) out[i] = all[i * step] / 0x8000
  } else if (frame.format?.startsWith('s32')) {
    const all = new Int32Array(raw)
    for (let i = 0; i < out.length; i++) out[i] = all[i * step] / 0x80000000
  } else if (frame.format?.startsWith('u8')) {
    const all = new Uint8Array(raw)
    for (let i = 0; i < out.length; i++) out[i] = (all[i * step] - 128) / 128
  }
  return out
}

async function read(readable: ReadableStream<AudioData>) {
  const reader = readable.getReader()
  const gaps = new CaptureGaps()
  const gatherer = new BlockGatherer(BLOCK, (block) => post({ kind: 'block', samples: block }, [block.buffer]))
  let started = false
  try {
    for (;;) {
      const { value: frame, done } = await reader.read()
      if (done) break
      try {
        if (!started) {
          started = true
          post({ kind: 'started', sampleRate: frame.sampleRate })
        }
        const missing = gaps.push(frame.timestamp, frame.duration)
        if (missing > 0) post({ kind: 'gap', ms: missing, count: gaps.count, missingMs: gaps.missingMs })
        gatherer.push(monoSamples(frame))
      } finally {
        frame.close()
      }
    }
    post({ kind: 'ended' })
  } catch (error) {
    post({ kind: 'failed', message: error instanceof Error ? error.message : String(error) })
  }
}

scope.onmessage = (event) => {
  void read(event.data.readable)
}

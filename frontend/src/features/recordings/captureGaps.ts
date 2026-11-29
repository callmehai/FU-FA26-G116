/**
 * ADR-0091 — the room mic is read frame by frame from the capture itself, and every frame carries the capture's own
 * timestamp. A frame that starts later than the last one ended means audio the browser dropped before the app saw
 * it: the cracks heard in hybrid meetings came in whole 10 ms frames (29/11/2026). This counts them, so a crackling
 * take can be told apart from a loud one.
 *
 * Imports nothing, so `npm test` (node --test) runs it as it is.
 */

export class CaptureGaps {
  private nextUs: number | null = null
  /** How many times the capture skipped. */
  count = 0
  /** How much audio it skipped in all, in milliseconds. */
  missingMs = 0

  /**
   * Hears one frame: when it starts and how long it lasts, in microseconds. Returns the audio missing just before it,
   * in milliseconds, or 0. Less than a whole frame late is the clock wobbling, not audio lost.
   */
  push(timestampUs: number, durationUs: number): number {
    let missingMs = 0
    if (this.nextUs !== null && durationUs > 0) {
      const lateUs = timestampUs - this.nextUs
      if (lateUs >= durationUs) {
        missingMs = lateUs / 1000
        this.count += 1
        this.missingMs += missingMs
      }
    }
    this.nextUs = timestampUs + durationUs
    return missingMs
  }
}

/**
 * Gathers samples into blocks of `size`, so the page gets a few messages a second rather than one per 10 ms frame.
 * Hands each full block to `emit` and starts a fresh one; a block is never reused after it was handed over, as it is
 * transferred to the page.
 */
export class BlockGatherer {
  private block: Float32Array
  private filled = 0
  private readonly size: number
  private readonly emit: (block: Float32Array) => void

  constructor(size: number, emit: (block: Float32Array) => void) {
    this.size = size
    this.emit = emit
    this.block = new Float32Array(size)
  }

  push(samples: Float32Array) {
    let read = 0
    while (read < samples.length) {
      const take = Math.min(samples.length - read, this.size - this.filled)
      this.block.set(samples.subarray(read, read + take), this.filled)
      this.filled += take
      read += take
      if (this.filled === this.size) {
        this.emit(this.block)
        this.block = new Float32Array(this.size)
        this.filled = 0
      }
    }
  }
}

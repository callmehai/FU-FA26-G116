// ADR-0091: the room mic is read frame by frame; a frame that starts after the last one ended is audio the browser
// dropped (the crackling of hybrid meetings came in whole 10 ms frames). Run with `npm test`.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { BlockGatherer, CaptureGaps } from '../../src/features/recordings/captureGaps.ts'

const FRAME_US = 10_000

test('back-to-back frames have no gap', () => {
  const gaps = new CaptureGaps()
  for (let i = 0; i < 100; i++) assert.equal(gaps.push(i * FRAME_US, FRAME_US), 0)
  assert.equal(gaps.count, 0)
  assert.equal(gaps.missingMs, 0)
})

test('a clock wobbling by less than a frame is not a gap', () => {
  const gaps = new CaptureGaps()
  gaps.push(0, FRAME_US)
  assert.equal(gaps.push(FRAME_US + 3_000, FRAME_US), 0)
  assert.equal(gaps.push(2 * FRAME_US + 1_000, FRAME_US), 0)
  assert.equal(gaps.count, 0)
})

test('a dropped frame is counted with the audio it lost', () => {
  const gaps = new CaptureGaps()
  gaps.push(0, FRAME_US)
  gaps.push(FRAME_US, FRAME_US)
  // Frame 2 never came: frame 3 starts 10 ms after frame 1 ended.
  assert.equal(gaps.push(3 * FRAME_US, FRAME_US), 10)
  // Frames 5 and 6 never came.
  assert.equal(gaps.push(4 * FRAME_US, FRAME_US), 0)
  assert.equal(gaps.push(7 * FRAME_US, FRAME_US), 20)
  assert.equal(gaps.count, 2)
  assert.equal(gaps.missingMs, 30)
})

test('the first frame is never a gap, whatever its timestamp', () => {
  const gaps = new CaptureGaps()
  assert.equal(gaps.push(123_456_789, FRAME_US), 0)
  assert.equal(gaps.count, 0)
})

test('blocks are gathered whole, in order, across frames', () => {
  const blocks: Float32Array[] = []
  const gatherer = new BlockGatherer(4, (block) => blocks.push(block))
  gatherer.push(Float32Array.from([1, 2, 3]))
  assert.equal(blocks.length, 0)
  gatherer.push(Float32Array.from([4, 5, 6, 7, 8, 9]))
  assert.deepEqual(
    blocks.map((block) => Array.from(block)),
    [
      [1, 2, 3, 4],
      [5, 6, 7, 8],
    ],
  )
  gatherer.push(Float32Array.from([10, 11, 12]))
  assert.deepEqual(Array.from(blocks[2]), [9, 10, 11, 12])
})

test('a block handed over is never written again', () => {
  const blocks: Float32Array[] = []
  const gatherer = new BlockGatherer(2, (block) => blocks.push(block))
  gatherer.push(Float32Array.from([1, 2, 3, 4]))
  assert.notEqual(blocks[0], blocks[1])
  assert.deepEqual(Array.from(blocks[0]), [1, 2])
})

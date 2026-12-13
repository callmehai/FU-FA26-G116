// ADR-0107: the chip on "Giọng nói của tôi" counts whole days until the retention job deletes a sample.
// Run with `npm test` (node --test, which strips the types itself); expiry.ts imports nothing for that reason.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { daysLeft } from '../../src/features/voice/expiry.ts'

const now = Date.parse('2026-12-12T08:00:00Z')

test('a part of a day still counts as a day left', () => {
  assert.equal(daysLeft('2026-12-12T09:00:00Z', now), 1)
  assert.equal(daysLeft('2026-12-26T08:00:00Z', now), 14)
  assert.equal(daysLeft('2026-12-26T08:00:01Z', now), 15)
})

test('a date already passed reads zero, never negative', () => {
  assert.equal(daysLeft('2026-12-12T08:00:00Z', now), 0)
  assert.equal(daysLeft('2026-11-01T00:00:00Z', now), 0)
})

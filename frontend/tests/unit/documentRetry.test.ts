// ADR-0111: a busy server (503) is tried again after about 2, 4 and 8 seconds; anything else fails at once.
// Run with `npm test`.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { documentRetryDelay } from '../../src/features/documents/documentRetry.ts'

const middle = () => 0.5

test('a 503 is retried three times, about 2, 4 and 8 seconds apart', () => {
  assert.equal(documentRetryDelay(1, 503, middle), 2000)
  assert.equal(documentRetryDelay(2, 503, middle), 4000)
  assert.equal(documentRetryDelay(3, 503, middle), 8000)
  assert.equal(documentRetryDelay(4, 503, middle), null)
})

test('the wait is spread by a quarter either way', () => {
  assert.equal(documentRetryDelay(1, 503, () => 0), 1500)
  assert.equal(documentRetryDelay(1, 503, () => 0.999999), 2500)
})

test('other answers and network failures are not retried', () => {
  for (const status of [400, 403, 404, 410, 422, 500, null]) {
    assert.equal(documentRetryDelay(1, status, middle), null)
  }
})

// Calendar sharing reads `?week=` and day strings typed or cleared by hand: an impossible date must fall back, never
// crash the page or turn into 1899. Run with `npm test`.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { isCalendarDay } from '../../src/lib/calendarDay.ts'
import {
  WEEK_MAX,
  WEEK_MIN,
  addDaysTo,
  clampWeekDay,
  presetRange,
  readWeekDay,
} from '../../src/features/calendarSharing/shareFormat.ts'

const TODAY = '2026-12-22'

test('only real YYYY-MM-DD days are calendar days', () => {
  for (const day of ['2026-02-28', '2024-02-29', '2000-01-01', '2100-12-31', '9999-12-31'])
    assert.equal(isCalendarDay(day), true, day)
  for (const day of ['', null, undefined, '2026-02-31', '2026-13-99', '2025-02-29', '2026-00-10', '0026-01-01', '2026-1-5', 'abc'])
    assert.equal(isCalendarDay(day), false, String(day))
})

test('?week= that is not a real day opens this week', () => {
  assert.equal(readWeekDay(null, TODAY), TODAY)
  assert.equal(readWeekDay('2026-02-31', TODAY), TODAY)
  assert.equal(readWeekDay('2026-13-99', TODAY), TODAY)
  assert.equal(readWeekDay('not-a-date', TODAY), TODAY)
  // Years below 100 are refused like an impossible day: Date would read them as 19xx.
  assert.equal(readWeekDay('0001-01-01', TODAY), TODAY)
  assert.equal(readWeekDay('2026-11-09', TODAY), '2026-11-09')
})

test('?week= outside the range the server accepts is pulled to its nearest end', () => {
  assert.equal(readWeekDay('0100-01-01', TODAY), WEEK_MIN)
  assert.equal(readWeekDay('1999-12-31', TODAY), WEEK_MIN)
  assert.equal(readWeekDay('9999-12-31', TODAY), WEEK_MAX)
  assert.equal(readWeekDay(WEEK_MIN, TODAY), '2000-01-01')
  assert.equal(readWeekDay(WEEK_MAX, TODAY), '2100-12-31')
  // The week arrows past either end stay on the first or last week.
  assert.equal(clampWeekDay(addDaysTo('1999-12-27', -7)), WEEK_MIN)
  assert.equal(clampWeekDay(addDaysTo('2100-12-27', 7)), WEEK_MAX)
})

test('addDaysTo moves a real day and gives nothing for an empty or impossible one', () => {
  assert.equal(addDaysTo('2026-12-22', 6), '2026-12-28')
  assert.equal(addDaysTo('2026-12-28', 7), '2027-01-04')
  assert.equal(addDaysTo('2024-03-01', -1), '2024-02-29')
  assert.equal(addDaysTo('', 6), '')
  assert.equal(addDaysTo('2026-02-31', 1), '')
})

test('a quick range counts from the start, or from today when the start is empty', () => {
  assert.deepEqual(presetRange('2026-12-24', 7, TODAY), { from: '2026-12-24', to: '2026-12-30' })
  assert.deepEqual(presetRange('', 7, TODAY), { from: TODAY, to: '2026-12-28' })
  assert.deepEqual(presetRange('', 30, TODAY), { from: TODAY, to: '2027-01-20' })
  assert.deepEqual(presetRange('', 90, TODAY), { from: TODAY, to: '2027-03-21' })
})

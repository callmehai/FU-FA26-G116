const DAY = /^\d{4}-\d{2}-\d{2}$/

/**
 * Whether `value` is a `YYYY-MM-DD` that names a real day. The format alone lets through 2026-02-31 and 2026-13-99,
 * which `Date` would roll over (or turn into NaN and throw on `toISOString`), and years below 100, which it maps to 19xx.
 */
export function isCalendarDay(value: string | null | undefined): value is string {
  if (!value || !DAY.test(value)) return false
  const [y, m, d] = value.split('-').map(Number)
  const date = new Date(Date.UTC(y, m - 1, d))
  return date.getUTCFullYear() === y && date.getUTCMonth() === m - 1 && date.getUTCDate() === d
}

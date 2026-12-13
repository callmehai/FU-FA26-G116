// ADR-0111: a document read or download answered 503 (the store or the watermark slots are busy, MSG158/MSG160) is
// tried again by itself a few times before the reader sees an error. Imports nothing, so `npm test` runs it in node.

/** The waits before the 1st, 2nd and 3rd retry; after the third failure the error is shown. */
export const DOCUMENT_RETRY_DELAYS_MS = [2000, 4000, 8000] as const

/**
 * How long to wait before trying again after `failures` failed attempts in a row (1 after the first), or null to stop.
 * Only a 503 is worth repeating. The wait is spread ±25% so a roomful of readers turned away together does not come
 * back together.
 */
export function documentRetryDelay(failures: number, status: number | null, random: () => number = Math.random): number | null {
  if (status !== 503) return null
  const base = DOCUMENT_RETRY_DELAYS_MS[failures - 1]
  if (base === undefined) return null
  return Math.round(base * (0.75 + random() * 0.5))
}

/** Resolves after `ms`; used between attempts. */
export function wait(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms))
}

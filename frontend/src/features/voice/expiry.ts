const DAY_MS = 24 * 60 * 60 * 1000

/** Whole days until `expiresAt`, rounded up so the last day still reads "Còn 1 ngày"; never below 0. */
export function daysLeft(expiresAt: string, now: number): number {
  return Math.max(0, Math.ceil((Date.parse(expiresAt) - now) / DAY_MS))
}

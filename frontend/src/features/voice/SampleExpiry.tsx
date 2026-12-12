import { useState } from 'react'
import { formatDate } from '../../lib/format'
import { daysLeft } from './expiry'

/** ADR-0107: the person is warned this many days before a sample is deleted; the chip turns amber from then on. */
const WARNING_DAYS = 14

/**
 * ADR-0107 — how long a sample has left before the retention job deletes it, as a chip; the exact date is in the
 * tooltip. Nothing when the server did not say.
 */
export function SampleExpiry({ expiresAt, months }: { expiresAt?: string | null; months: number }) {
  // Read once on mount: a page left open a day still counts from when it was loaded, which is close enough here.
  const [now] = useState(Date.now)
  if (!expiresAt) return null
  const days = daysLeft(expiresAt, now)
  return (
    <span
      className={`badge badge-${days <= WARNING_DAYS ? 'amber' : 'slate'} voice-expiry`}
      data-tooltip={`Tự xoá ngày ${formatDate(expiresAt)}: giọng mẫu lưu tối đa ${months} tháng`}
      tabIndex={0}
    >
      Còn {days} ngày
    </span>
  )
}

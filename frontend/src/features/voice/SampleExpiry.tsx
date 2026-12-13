import { useState } from 'react'
import { SHOW_TOOLTIP } from '../../components/TooltipLayer'
import { formatDate } from '../../lib/format'
import { daysLeft } from './expiry'

/** ADR-0107: the person is warned this many days before a sample is deleted; the chip turns amber from then on. */
const WARNING_DAYS = 14

/**
 * ADR-0107 — how long a sample has left before the retention job deletes it, as a chip; the exact date is in the
 * tooltip, shown on hover, keyboard focus and a tap (a touch screen has no hover). Nothing when the server did not say.
 */
export function SampleExpiry({ expiresAt, months }: { expiresAt?: string | null; months: number }) {
  // Read once on mount: a page left open a day still counts from when it was loaded, which is close enough here.
  const [now] = useState(Date.now)
  if (!expiresAt) return null
  const days = daysLeft(expiresAt, now)
  const detail = `Tự xoá ngày ${formatDate(expiresAt)}: giọng mẫu lưu tối đa ${months} tháng`
  return (
    <span
      className={`badge badge-${days <= WARNING_DAYS ? 'amber' : 'slate'} voice-expiry`}
      data-tooltip={detail}
      tabIndex={0}
      onClick={(event) => event.currentTarget.dispatchEvent(new Event(SHOW_TOOLTIP, { bubbles: true }))}
    >
      Còn {days} ngày
      {/* The tooltip is drawn for the eye only; a screen reader hears the date here. */}
      <span className="visually-hidden">. {detail}</span>
    </span>
  )
}

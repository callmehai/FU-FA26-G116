import { useState } from 'react'
import { InfoTip } from '../../components/InfoTip'
import { useAuth } from '../auth/useAuth'
import { useGuest } from '../guest/guestContext'

/** Vietnam time whatever the reader's zone, as the server stamps a downloaded copy (ADR-0103). */
const vietnamTime = new Intl.DateTimeFormat('vi-VN', {
  hour: '2-digit',
  minute: '2-digit',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  timeZone: 'Asia/Ho_Chi_Minh',
})

/**
 * ADR-0103 (SCRUM-286): who is reading a meeting document and since when — the signed-in user, or the guest as invited,
 * the same name and email the server stamps a downloaded copy with. Read once, when the document opens.
 */
function useWatermarkText() {
  const { user } = useAuth()
  const guest = useGuest()
  const [openedAt] = useState(() => vietnamTime.format(new Date()).replace(', ', ' '))
  const who = guest
    ? { name: guest.session.invitedName, email: guest.session.email }
    : user && { name: user.fullName, email: user.email }
  return who ? `${who.name} · ${who.email} · ${openedAt}` : null
}

/**
 * Diagonal lines of the reader's name over the document, so a screenshot or a photo of the screen names its source.
 * Above the pages and below nothing the reader clicks: it takes no pointer events and is hidden from screen readers.
 */
export function ViewerWatermark() {
  const text = useWatermarkText()
  if (!text) return null
  return (
    <div className="viewer-watermark" aria-hidden="true">
      <div className="viewer-watermark-lines">
        {Array.from({ length: 60 }, (_, i) => (
          <span key={i}>{text}</span>
        ))}
      </div>
    </div>
  )
}

/** The (i) beside the viewer's actions: why the name is there, and that the downloaded copy carries it too. */
export function WatermarkTip({ canDownload }: { canDownload: boolean }) {
  return (
    <InfoTip
      text={
        canDownload
          ? 'Tên, email của bạn và giờ mở hiện trên tài liệu để truy được nguồn nếu tài liệu bị lộ. Bản tải về cũng có watermark này.'
          : 'Tên, email của bạn và giờ mở hiện trên tài liệu để truy được nguồn nếu tài liệu bị lộ.'
      }
    />
  )
}

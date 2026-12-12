import { useEffect, useState } from 'react'
import { confirmVoiceConsent, getVoiceConfirmation, refuseVoiceConsent } from '../../api/voice'
import { Dialog } from '../../components/Dialog'
import { useToast } from '../../components/toastContext'
import { errorMessage } from '../../lib/errors'
import { formatDate } from '../../lib/format'
import type { VoiceConfirmation } from '../../types/voice'
import { useAuth } from '../auth/useAuth'
import { isVoiceConfirmationPostponed, postponeVoiceConfirmation } from './confirmationLater'
import { VoiceNotice } from './VoiceEnrol'

/** Fired after the person confirms or refuses, so an open "Giọng nói của tôi" page reads itself again. */
export const VOICE_CONSENT_CHANGED = 'voice-consent-changed'

/**
 * ADR-0107 — a collector agreed to the Voice ID notice for this person. Their own consent is what Law 91/2025/QH15 asks
 * for sensitive data, so they read the notice here and confirm or refuse; until then their samples are not used, and
 * after `confirmBy` they are deleted. Refusing erases every sample, like a withdrawal.
 */
export function VoiceConfirmationDialog({
  confirmation,
  onClose,
}: {
  confirmation: VoiceConfirmation
  onClose: () => void
}) {
  const toast = useToast()
  const [pending, setPending] = useState<'confirm' | 'refuse' | null>(null)
  const [error, setError] = useState<string | null>(null)

  const answer = async (kind: 'confirm' | 'refuse') => {
    setPending(kind)
    setError(null)
    try {
      const result =
        kind === 'confirm' ? await confirmVoiceConsent(confirmation.noticeVersion) : await refuseVoiceConsent()
      toast.show(result.message, 'success')
      window.dispatchEvent(new Event(VOICE_CONSENT_CHANGED))
      onClose()
    } catch (err) {
      setError(errorMessage(err))
      setPending(null)
    }
  }

  const close = () => {
    if (!pending) onClose()
  }
  const who = confirmation.collectedBy.length > 0 ? confirmation.collectedBy.join(', ') : 'Người thu hộ'

  return (
    <Dialog
      title="Xác nhận Voice ID"
      onClose={close}
      footer={
        <>
          <button type="button" className="btn btn-outline" onClick={close} disabled={pending !== null}>
            Để sau
          </button>
          <button
            type="button"
            className="btn btn-danger"
            onClick={() => void answer('refuse')}
            disabled={pending !== null}
          >
            {pending === 'refuse' ? 'Đang xoá…' : 'Từ chối và xoá'}
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => void answer('confirm')}
            disabled={pending !== null}
          >
            {pending === 'confirm' ? 'Đang lưu…' : 'Xác nhận đồng ý'}
          </button>
        </>
      }
    >
      <p className="dialog-text">
        {who} đã thu {confirmation.sampleCount} giọng mẫu của bạn và đồng ý điều khoản thay bạn.
        {confirmation.confirmBy &&
          ` Giọng mẫu đã được dùng để nhận giọng; quá ngày ${formatDate(confirmation.confirmBy)} chưa xác nhận thì tự xoá.`}
      </p>
      <VoiceNotice
        purpose={confirmation.purpose}
        controller={confirmation.controller}
        retentionMonths={confirmation.retentionMonths}
        confirmationDays={confirmation.confirmationDays}
      />
      {error && (
        <p className="alert alert-error dialog-error" role="alert">
          {error}
        </p>
      )}
    </Dialog>
  )
}

/**
 * Asks once per sign-in, on whichever page the person lands: mounted in `RequireAuth`, keyed by account. "Để sau"
 * leaves the question on "Giọng nói của tôi" until the deadline.
 */
export function VoiceConfirmationPrompt() {
  const { user } = useAuth()
  const userId = user?.id
  const [confirmation, setConfirmation] = useState<VoiceConfirmation | null>(null)

  useEffect(() => {
    if (!userId || isVoiceConfirmationPostponed(userId)) return
    let live = true
    getVoiceConfirmation()
      .then((result) => {
        if (live && result.pending) setConfirmation(result)
      })
      // Not being asked is harmless: the page "Giọng nói của tôi" asks again.
      .catch(() => undefined)
    return () => {
      live = false
    }
  }, [userId])

  if (!confirmation || !userId) return null
  return (
    <VoiceConfirmationDialog
      confirmation={confirmation}
      onClose={() => {
        // "Để sau" (or an answer, after which nothing is pending): not again in this sign-in, a reload included.
        postponeVoiceConfirmation(userId)
        setConfirmation(null)
      }}
    />
  )
}

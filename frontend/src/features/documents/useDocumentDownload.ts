import { useCallback, useState } from 'react'
import { ApiError } from '../../api/client'
import { getMeetingDocumentContent } from '../../api/documents'
import { useToast } from '../../components/toastContext'
import { errorMessage, isApiError } from '../../lib/errors'
import { useAccessLost } from '../auth/useAccessLost'
import { useGuest } from '../guest/guestContext'
import { saveBlob } from './documentFile'
import { documentRetryDelay, wait } from './documentRetry'

/**
 * UC-35b AF-1: download the original file through the API (the token is in JS, so never by URL).
 * `onStale` re-reads what the screen shows when the answer says it is out of date: MSG159 means the
 * meeting has just become Secret, MSG156 that the document is gone or no longer readable. MSG485 tells a guest the
 * meeting has just become Internal (ADR-0089): their session is re-read too, since it says whether to offer the button.
 * A busy server (503: the store, or both watermark slots taken) is tried again after about 2, 4 and 8 seconds while the
 * button keeps spinning (ADR-0111).
 */
export function useDocumentDownload(meetingId: string, onStale: () => void) {
  const toast = useToast()
  const handleAccessLost = useAccessLost()
  const recheckGuest = useGuest()?.recheck
  const [busyId, setBusyId] = useState<string | null>(null)

  const download = useCallback(
    async (doc: { id: string; fileName: string }) => {
      setBusyId(doc.id)
      try {
        for (let failures = 1; ; failures++) {
          try {
            saveBlob(await getMeetingDocumentContent(meetingId, doc.id, true), doc.fileName)
            return
          } catch (err) {
            const delay = documentRetryDelay(failures, err instanceof ApiError ? err.status : null)
            if (delay === null) throw err
            await wait(delay)
          }
        }
      } catch (err) {
        // MSG159 and MSG485 are 403s about this file, not about the account: handle them before useAccessLost.
        if (isApiError(err, 403, 'MSG159') || isApiError(err, 403, 'MSG485') || isApiError(err, 404, 'MSG156')) {
          toast.show(errorMessage(err), 'error')
          if (isApiError(err, 403, 'MSG485')) recheckGuest?.()
          onStale()
        } else if (!handleAccessLost(err)) {
          toast.show(errorMessage(err), 'error')
        }
      } finally {
        setBusyId(null)
      }
    },
    [meetingId, onStale, toast, handleAccessLost, recheckGuest],
  )

  return { download, busyId }
}

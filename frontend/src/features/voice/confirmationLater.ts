/**
 * ADR-0107 — "Để sau" on the sign-in prompt holds until the next sign-in, not until the next reload: the account it was
 * answered for is kept in this tab's `sessionStorage` and dropped when the session ends (`clearVoiceConfirmationLater`,
 * called from `session.ts`). A new tab or a restarted browser asks again, which is what a new sign-in looks like to the
 * person. Storage can be unavailable (private mode): the prompt then asks on every load, as before.
 */

const KEY = 'trustcabinet.voiceConfirmationLater'

export function postponeVoiceConfirmation(userId: string) {
  try {
    sessionStorage.setItem(KEY, userId)
  } catch {
    // No storage: asked again on the next load.
  }
}

export function isVoiceConfirmationPostponed(userId: string): boolean {
  try {
    return sessionStorage.getItem(KEY) === userId
  } catch {
    return false
  }
}

export function clearVoiceConfirmationLater() {
  try {
    sessionStorage.removeItem(KEY)
  } catch {
    // Nothing was kept.
  }
}

/**
 * A meeting's online link is shown as a clickable link, so it must be an absolute http or https
 * address: a `javascript:` or `data:` link would run in the reader's page when clicked. The backend
 * applies the same rule (MeetingRules.IsWebLink); a link saved before it is shown as plain text.
 */
export function isWebLink(value: string | null | undefined): value is string {
  const text = value?.trim()
  if (!text) return false
  try {
    const url = new URL(text)
    return url.protocol === 'http:' || url.protocol === 'https:'
  } catch {
    return false
  }
}

export const ONLINE_LINK_MAX = 1000

export const ONLINE_LINK_SCHEME_ERROR = 'Link họp trực tuyến phải là địa chỉ http hoặc https.'

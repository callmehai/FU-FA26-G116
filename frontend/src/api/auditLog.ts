import type { AuditEventType, AuditLogPage, AuditLogQuery } from '../types/auditLog'
import type { SummaryInputState } from '../types/summary'
import { api } from './client'

/**
 * System audit log (SCRUM-16, UC-12). Both endpoints need `AdminUsers`: 401 signed out, 403 without it.
 * A bad filter answers 400 MSG469 with `errors` per parameter; an unreadable log 500 MSG470.
 */
export function listAuditLog(query: AuditLogQuery) {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== '') params.set(key, String(value))
  }
  return api.get<AuditLogPage>(`/api/audit-log?${params}`)
}

/** The event filter's choices, grouped, with the backend's Vietnamese names. */
export const listAuditEventTypes = () => api.get<AuditEventType[]>('/api/audit-log/event-types')

/**
 * What the AI was given for the draft one "Tạo dự thảo AI" entry (`summary.requested`) asked for: prompts and answers word
 * for word (ADR-0109, Lộc 12/12/2026). 404 for any other entry; a Mật meeting answers `state: 'secret'` with nothing in it.
 */
export const getAuditAiInput = (entryId: string) => api.get<SummaryInputState>(`/api/audit-log/${entryId}/ai-input`)

import type { MinutesState, SummaryEdit, SummaryInputState, SummaryState } from '../types/summary'
import { api } from './client'

/**
 * The AI draft (SCRUM-36) and the draft minutes (SCRUM-32). Contract in docs/03-api/17-du-thao-bien-ban.md.
 * Asking for a draft only queues it (202, MSG384): poll `getSummary` until its status is Ready or Failed.
 */

const summary = (meetingId: string) => `/api/meetings/${meetingId}/summary`

export const getSummary = (meetingId: string) => api.get<SummaryState>(summary(meetingId))

/** What the AI was given to write the draft that stands: prompts and answers word for word (ADR-0109). 403 MSG492 for a reader. */
export const getSummaryInput = (meetingId: string) => api.get<SummaryInputState>(`${summary(meetingId)}/input`)

export const requestSummary = (meetingId: string) => api.post<SummaryState & { code: string; message: string }>(summary(meetingId))

export const editSummary = (meetingId: string, edit: SummaryEdit) =>
  api.put<SummaryState & { code: string; message: string }>(summary(meetingId), edit)

/** `confirmed` is the reviewer's ticked "I have read the draft"; the server refuses a review without it (MSG486). */
export const reviewSummary = (meetingId: string) =>
  api.post<SummaryState & { code: string; message: string }>(`${summary(meetingId)}/review`, { confirmed: true })

export const getMinutes = (meetingId: string) => api.get<MinutesState>(`/api/meetings/${meetingId}/minutes`)

/** `rebuild` replaces an existing draft, edits and all; the page asks first. */
export const createMinutes = (meetingId: string, rebuild: boolean) =>
  api.post<MinutesState & { code: string; message: string }>(`/api/meetings/${meetingId}/minutes`, { rebuild })

export const saveMinutes = (minutesId: string, content: string, updatedAt: string) =>
  api.put<MinutesState & { code: string; message: string }>(`/api/minutes/${minutesId}`, { content, updatedAt })

/** One revision with the same state around it, to open a superseded one from the history (UC-69). */
export const getMinutesRevision = (minutesId: string) => api.get<MinutesState>(`/api/minutes/${minutesId}`)

type MinutesResult = MinutesState & { code: string; message: string }

/** SCRUM-33 — UC-72: the Secretary sends a draft or a returned revision to the Chair. */
export const submitMinutes = (minutesId: string, updatedAt: string) =>
  api.post<MinutesResult>(`/api/minutes/${minutesId}/submit`, { updatedAt })

/** UC-73: the Chair approves, which issues the minutes at once; only after ticking "I have read and agree" (MSG486). */
export const approveMinutes = (minutesId: string, updatedAt: string) =>
  api.post<MinutesResult>(`/api/minutes/${minutesId}/approve`, { updatedAt, confirmed: true })

/** UC-74: the Chair sends them back to the Secretary with a reason (at most 2,000 characters). */
export const returnMinutes = (minutesId: string, reason: string, updatedAt: string) =>
  api.post<MinutesResult>(`/api/minutes/${minutesId}/reject`, { reason, updatedAt })

/** UC-75: a new draft revision that starts from the issued text. */
export const correctMinutes = (minutesId: string) => api.post<MinutesResult>(`/api/minutes/${minutesId}/corrections`)

/** The minutes as a Word or a PDF file, made on the server from the same text. */
export const exportMinutes = (minutesId: string, format: 'docx' | 'pdf') =>
  api.blob(`/api/minutes/${minutesId}/export?format=${format}`)

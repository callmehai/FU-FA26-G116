import type { AgendaItemStatus } from './agenda'
import type { VoteStatus } from './vote'

/**
 * Meeting documents (SCRUM-107 upload, SCRUM-21 view). Contract in docs/03-api/11-tai-lieu-cuoc-hop.md.
 * Every `id` here is a **MeetingDocument ID** — the same one Agenda's `documentIds` carries.
 */

export const PDF_TYPE = 'application/pdf'
export const DOCX_TYPE = 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'
/** Excel workbook, accepted since SCRUM-285. */
export const XLSX_TYPE = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'

/** One row of GET /api/meetings/{id}/documents. */
export interface MeetingDocument {
  id: string
  fileName: string
  /** Detected from the content at upload: `PDF_TYPE`, `DOCX_TYPE` or `XLSX_TYPE`. */
  contentType: string
  byteSize: number
  /** PDF only, counted by the server from the file (ADR-0044); always null for DOCX and XLSX. */
  pageCount: number | null
  /** Every comment and reply. */
  commentCount: number
  addedBy: { userId: string; fullName: string }
  addedAt: string
}

export interface DocumentsAgendaItem {
  id: string
  position: number
  title: string
  status: AgendaItemStatus
  /** A document linked to several items appears under each (UC-36b). */
  documents: MeetingDocument[]
}

/** GET /api/meetings/{id}/documents (UC-35a). Removed documents are never listed (BR-074–BR-076). */
export interface MeetingDocumentList {
  meetingId: string
  /** The item in progress, or null; the call room puts it first (UC-35a). */
  currentAgendaItemId: string | null
  /** Every agenda item by position, those without documents included. */
  agendaItems: DocumentsAgendaItem[]
  /** Documents linked to no item and no vote (UC-36b, UC-36d): a vote's own document is listed only under `votes`. */
  general: MeetingDocument[]
  /** UC-35a AF-1: each vote the caller may see (drafts for the Chair and Secretary only) with its documents. */
  votes: DocumentsVote[]
}

export interface VoteMeetingDocument extends MeetingDocument {
  /** When the caller confirmed reading it to the last page (UC-42), or null. */
  readConfirmedAt: string | null
}

export interface DocumentsVote {
  id: string
  title: string
  status: VoteStatus
  /** On the vote's voter list while it is Open in an InProgress meeting: "Chưa đọc" means something only then. */
  canConfirmRead: boolean
  documents: VoteMeetingDocument[]
}

/** 201 of POST /api/meetings/{id}/documents/upload: MSG161. */
export interface DocumentUploadResponse {
  code: string
  message: string
  meetingId: string
  addedCount: number
  documents: Pick<MeetingDocument, 'id' | 'fileName' | 'contentType' | 'byteSize' | 'pageCount'>[]
}

/** Hub `documentsChanged`: only says "re-read the list". */
export interface DocumentsChangedEvent {
  eventId: string
  meetingId: string
  occurredAt: string
}

/**
 * The personal library (SCRUM-110, SCRUM-111). Contract in docs/03-api/14-kho-tai-lieu-ca-nhan.md.
 * Library IDs are **Document IDs** — not the MeetingDocument IDs above.
 */

export interface LibraryFolder {
  id: string
  name: string
  /** null at the library root. */
  parentId: string | null
  /** Set on the folder an upload into a meeting created (UC-36a). */
  meetingId: string | null
  createdAt: string
}

export interface LibraryDocument {
  id: string
  fileName: string
  contentType: string
  byteSize: number
  pageCount: number | null
  folderId: string | null
  createdAt: string
  /** Meetings the reader can see that still use this file (UC-37). */
  meetingCount: number
  /** The file is already in the meeting passed as `meetingId` (SCRUM-124); false without one. */
  inMeeting: boolean
}

/** GET /api/documents: every folder (for the trail and the move dialog), the documents at one place. */
export interface LibraryView {
  folderId: string | null
  folders: LibraryFolder[]
  documents: LibraryDocument[]
  /** The whole system's document storage, not this person's (ADR-0034): every upload must fit it (MSG346). */
  storageUsedBytes: number
  storageLimitBytes: number
}

export interface LibraryUploadResponse {
  code: string
  message: string
  addedCount: number
  documents: LibraryDocument[]
}

/** 201 of POST …/documents (from the library) and 200 of the agenda attach endpoints. */
export interface MeetingDocumentsAdded {
  code: string
  message: string
  meetingId: string
  agendaItemId?: string
  addedCount?: number
  documents: Pick<MeetingDocument, 'id' | 'fileName' | 'contentType' | 'byteSize' | 'pageCount'>[]
}

/** SCRUM-23: comments on one document of one meeting. */
export interface DocumentCommentAuthor {
  userId: string | null
  guestInvitationId: string | null
  name: string
  isGuest: boolean
}

export interface DocumentComment {
  id: string
  body: string
  /** PDF top-level comments only (UC-38). */
  pageNumber: number | null
  author: DocumentCommentAuthor
  createdAt: string
  /** One level (UC-38); always empty on a reply. */
  replies: DocumentComment[]
}

/** GET …/documents/{id}/comments. `canComment` is false once the meeting has ended or was cancelled. */
export interface DocumentCommentList {
  meetingDocumentId: string
  canComment: boolean
  comments: DocumentComment[]
}

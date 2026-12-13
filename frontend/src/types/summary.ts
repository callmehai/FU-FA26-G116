/** SCRUM-36 / SCRUM-32 — mirrors SummaryContracts.cs and MinutesContracts.cs. Contract: docs/03-api/17-du-thao-bien-ban.md. */

export type SummaryStatus = 'Queued' | 'Running' | 'Ready' | 'Failed'

export interface SummarySource {
  agendaItemId: string | null
  title: string
  from: string | null
  to: string | null
  lines: number
}

/** AI-eCabinet's Dự thảo: the three sections of the minutes, as plain text. */
export interface SummaryDraft {
  objectives: string
  discussion: string
  conclusions: string
  sources: SummarySource[]
}

export interface SummaryPerson {
  id: string
  fullName: string
}

export interface MeetingSummary {
  status: SummaryStatus
  /** The last finished draft; kept while a new one is being written. */
  draft: SummaryDraft | null
  model: string
  generatedAt: string | null
  requestedAt: string
  requestedBy: SummaryPerson | null
  errorMessage: string
  reviewedBy: SummaryPerson | null
  reviewedAt: string | null
  editedBy: SummaryPerson | null
  editedAt: string | null
}

/** What the draft would miss if asked for now (AI-eCabinet's minutes readiness). Chair and Secretary only. */
export interface SummaryReadiness {
  sentences: number
  unnamedVoices: number
  transcribing: number
  failedTranscripts: number
  agendaItems: number
  agendaItemsTimed: number
  closedVotes: number
  /** The latest change to the transcript the draft draws on (a line landing, corrected or left out, a voice named). */
  transcriptChangedAt: string | null
}

export interface SummaryState {
  /** Null when there is none, and for anyone but the Chair and the Secretary until it is reviewed. */
  summary: MeetingSummary | null
  canManage: boolean
  aiReady: boolean
  readiness: SummaryReadiness | null
  /** The records the draft was written from (ADR-0111). Chair and Secretary only; null for a draft that kept none. */
  inputFacts: SummaryInputFacts | null
}

/** The records a draft drew on, counted. `votes` never reach the AI. */
export interface SummaryInputFacts {
  title: string
  agendaItems: number
  agendaConclusions: number
  lines: number
  speakers: string[]
  from: string | null
  to: string | null
  votes: string[]
  handOutLines: number
}

/** One call to the model: the step of the draft it wrote, the prompt and the answer word for word. */
export interface SummaryCall {
  step: string
  prompt: string
  answer: string
  milliseconds: number
}

/** What the AI was given to write the draft (ADR-0109); Chair and Secretary only. */
export interface SummaryInput {
  /** The system prompt every call carried. */
  rules: string
  facts: SummaryInputFacts
  calls: SummaryCall[]
}

/**
 * Why an audit entry's AI input is or is not shown: `ready` has it; `pending` (still writing), `failed` (no draft),
 * `replaced` (a later request rewrote the one draft a meeting has), `secret` (a Mật meeting) and `not-kept` do not.
 */
export type SummaryInputStatus = 'ready' | 'pending' | 'failed' | 'replaced' | 'secret' | 'not-kept'

/** GET /api/audit-log/{id}/ai-input — what the AI was given for the draft one "Tạo dự thảo AI" entry asked for. */
export interface SummaryInputState {
  state: SummaryInputStatus
  meetingId: string
  /** Set only when `state` is `ready`. */
  input: SummaryInput | null
  model: string
  generatedAt: string | null
}

export interface SummaryEdit {
  objectives: string
  discussion: string
  conclusions: string
}

export type MinutesStatus = 'Draft' | 'WaitingApproval' | 'Rejected' | 'Issued' | 'Superseded'

export interface MeetingMinutes {
  id: string
  revisionNumber: number
  status: MinutesStatus
  /** Plain text with the line marks documented in MinutesContracts.cs. */
  content: string
  createdAt: string
  /** Sent back on save: the server refuses a save made over someone else's newer one (MSG401). */
  updatedAt: string
  createdBy: SummaryPerson | null
  /** The `draftChangedAt` of the draft the content was built from; null when built without one. */
  builtFromDraftAt: string | null
  /** SCRUM-33: the issued revision a correction replaces; null on the first minutes. */
  supersedesId: string | null
  /** Who sent it for approval and when — Chair and Secretary only. */
  submittedBy: SummaryPerson | null
  submittedAt: string | null
  approvedBy: SummaryPerson | null
  approvedAt: string | null
  issuedAt: string | null
  /** Who returned it, when and why — Chair and Secretary only. */
  returnedBy: SummaryPerson | null
  returnedAt: string | null
  rejectionReason: string | null
}

/** One line of the minutes' history, newest first; readers get only Issued and Superseded lines. */
export interface MinutesRevision {
  id: string
  revisionNumber: number
  status: MinutesStatus
  issuedAt: string | null
}

export interface MinutesState {
  minutes: MeetingMinutes | null
  canManage: boolean
  /** When the AI draft that fills sections I–III last changed; null without one, and for anyone but Chair and Secretary. */
  draftChangedAt: string | null
  history: MinutesRevision[]
  /** The caller is the current Secretary, who sends the minutes for approval (BR-135, BR-136). */
  canSubmit: boolean
  /** The caller is the current Chair, who approves or returns them (BR-135, BR-136). */
  canApprove: boolean
  /**
   * The caller is the Chair, the meeting has ended and this latest revision is a draft or was returned: they issue it
   * without the Secretary sending it first, whoever wrote it last (PO 12/12/2026, ADR-0106).
   */
  canIssue: boolean
}

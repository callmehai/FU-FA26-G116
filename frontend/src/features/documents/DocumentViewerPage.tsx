import { useCallback, useEffect, useRef, useState, type RefObject } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { ApiError } from '../../api/client'
import { getMeetingDocumentContent } from '../../api/documents'
import { Icon } from '../../components/Icon'
import { NotFound } from '../../components/NotFound'
import { errorMessage, isApiError } from '../../lib/errors'
import type { MeetingDocument } from '../../types/document'
import type { GuestMeeting } from '../../types/guest'
import type { Meeting } from '../../types/meeting'
import { useAccessLost } from '../auth/useAccessLost'
import { useGuest, useMeetingPagePath } from '../guest/guestContext'
import { CommentsPanel } from './CommentsPanel'
import { SensitivityBadge } from '../meetings/StatusBadge'
import { useMeeting } from '../meetings/useMeeting'
import { ReadConfirmButton, type ReadProgress } from '../votes/ReadConfirmButton'
import { fileKind } from './documentFile'
import { documentRetryDelay, wait } from './documentRetry'
import { FileTypeTag, OnlineOnly } from './DocumentTags'
import { DocxView, PdfView, XlsxView } from './renderers'
import { ViewerZoom } from './ViewerZoom'
import { ZOOMS } from './zoom'
import { useDocumentDownload } from './useDocumentDownload'
import { ViewerWatermark, WatermarkTip } from './ViewerWatermark'
import { everyDocument, useMeetingDocuments } from './useMeetingDocuments'

type Content =
  | { kind: 'loading' }
  | { kind: 'loaded'; blob: Blob }
  /** `final`: MSG382, the stored file is gone for good, so "Thử lại" would not help. */
  | { kind: 'error'; message: string; final?: boolean }
  /** MSG156: removed from the meeting, or no longer readable. */
  | { kind: 'gone' }

/**
 * UC-35b Preview Meeting Document (SCRUM-21, wireframe 7.5 / 7.5b), full screen. The server sends
 * the original bytes (BR-068), or for a Secret meeting a copy stamped with the reader's name (ADR-0103), and the browser
 * draws them: a PDF page by page with pdf.js, a
 * DOCX as one flowing text with docx-preview, an XLSX as a grid (SCRUM-285). Every open of a Secret meeting's
 * document is audited by the server (BR-011). The reader's name, email and the time lie across it (ADR-0103).
 *
 * A click in the app opens it over the page instead (`MeetingDocumentViewer` in DocumentOverlay, Hải 19/11/2026), so
 * the call room keeps its call; this route is what a link opened in a new tab lands on, and "‹ Tài liệu" closes a tab
 * the call room opened. Comments (UC-38, SCRUM-23) sit beside the document; "Góp ý" shows or hides them — for a verified guest too
 * (BR-055), whose session ends with the meeting, so a guest never sees the read-only list.
 */
export function DocumentViewerPage() {
  const { meetingId = '', documentId = '' } = useParams()
  const [params] = useSearchParams()
  return (
    <DocumentViewer
      meetingId={meetingId}
      documentId={documentId}
      meeting={useMeeting(meetingId)}
      reading={params.get('read') === '1'}
    />
  )
}

/**
 * The viewer over the page it was opened from (DocumentOverlay): the guest's meeting from their session on a guest
 * page, the internal one read here otherwise. `onClose` takes the place of "‹ Tài liệu".
 */
export function MeetingDocumentViewer({
  meetingId,
  documentId,
  reading,
  onClose,
}: {
  meetingId: string
  documentId: string
  reading: boolean
  onClose: () => void
}) {
  const guest = useGuest()
  if (guest) {
    return (
      <DocumentViewer
        meetingId={meetingId}
        documentId={documentId}
        meeting={{
          state: { kind: 'loaded', meeting: guest.session.meeting },
          retry: guest.recheck,
          reload: guest.recheck,
        }}
        reading={reading}
        onClose={onClose}
      />
    )
  }
  return <InternalViewer meetingId={meetingId} documentId={documentId} reading={reading} onClose={onClose} />
}

function InternalViewer(props: { meetingId: string; documentId: string; reading: boolean; onClose: () => void }) {
  return <DocumentViewer {...props} meeting={useMeeting(props.meetingId)} />
}

/** The meeting the viewer shows: the internal page reads it; a guest's comes from their session (UC-04). */
export interface ViewerMeetingSource {
  state: ReturnType<typeof useMeeting>['state'] | { kind: 'loaded'; meeting: GuestMeeting }
  retry: () => void
  reload: () => unknown
}

export function DocumentViewer({
  meetingId,
  documentId,
  meeting,
  reading = false,
  onClose,
}: {
  meetingId: string
  documentId: string
  meeting: ViewerMeetingSource
  /** Opened from a vote still waiting on this reader (UC-42): confirm once the last page is reached. */
  reading?: boolean
  /** Shown over a page: a close button instead of the way back to the meeting's tab. */
  onClose?: () => void
}) {
  const documents = useMeetingDocuments(meetingId)
  const content = useContent(meetingId, documentId)

  const gone = <ViewerGone onClose={onClose} />
  if (meeting.state.kind === 'notFound' || documents.state.kind === 'gone' || content.state.kind === 'gone') {
    return gone
  }
  const list = documents.state.kind === 'loaded' || documents.state.kind === 'error' ? documents.state.data : null
  const doc = list && everyDocument(list).find((d) => d.id === documentId)
  // Listed without it: removed from the meeting while open, or never part of it.
  if (list && !doc) return gone

  const failure =
    meeting.state.kind === 'error' ? meeting.state : documents.state.kind === 'error' && !list ? documents.state : null

  const ready = !failure && meeting.state.kind === 'loaded' && doc
  return (
    <div className="viewer">
      {/* Over a page, the way out is there before the document is. */}
      {onClose && !ready && (
        <header className="viewer-head">
          <span className="viewer-spacer" />
          <ViewerClose onClose={onClose} />
        </header>
      )}
      {failure ? (
        <div className="viewer-message">
          <div className="alert alert-error" role="alert">
            <p>{failure.message}</p>
            <button
              type="button"
              className="btn btn-outline btn-sm"
              onClick={() => (meeting.state.kind === 'error' ? meeting.retry() : void documents.reload())}
            >
              <Icon name="refresh" size={16} />
              Thử lại
            </button>
          </div>
        </div>
      ) : meeting.state.kind === 'loaded' && doc ? (
        <Viewer
          meeting={meeting.state.meeting}
          doc={doc}
          content={content}
          reading={reading}
          onClose={onClose}
          // MSG159: the meeting became Secret. MSG156: the document is gone, and the re-read list says so.
          onStale={() => {
            void meeting.reload()
            void documents.reload()
          }}
        />
      ) : (
        <div className="viewer-message" aria-busy="true">
          Đang tải tài liệu…
        </div>
      )}
    </div>
  )
}

function Viewer({
  meeting,
  doc,
  content,
  reading,
  onClose,
  onStale,
}: {
  meeting: Meeting | GuestMeeting
  doc: MeetingDocument
  content: ReturnType<typeof useContent>
  reading: boolean
  onClose?: () => void
  onStale: () => void
}) {
  const [zoom, setZoom] = useState(2)
  const [page, setPage] = useState<{ current: number; total: number } | null>(null)
  // Open beside a wide document; on a narrow screen the panel would cover it, so it waits to be asked for.
  const [commentsOpen, setCommentsOpen] = useState(() => window.innerWidth >= 1100)
  const [commentCount, setCommentCount] = useState(doc.commentCount)
  // With the panel closed, the count follows the document list, which re-reads when someone comments.
  const [listedCount, setListedCount] = useState(doc.commentCount)
  if (listedCount !== doc.commentCount) {
    setListedCount(doc.commentCount)
    setCommentCount(doc.commentCount)
  }
  const { download, busyId } = useDocumentDownload(meeting.id, onStale)
  const kind = fileKind(doc)
  const pdf = kind === 'pdf'
  // A guest is not told the sensitivity (UC-04); their session says whether downloading is allowed (MSG159, MSG485).
  const sensitivity = 'sensitivity' in meeting ? meeting.sensitivity : null
  const guestScope = useGuest()
  const canDownload = guestScope ? guestScope.session.canDownload : sensitivity !== 'Secret'
  const stage = useRef<HTMLElement>(null)
  const progress = useReachedEnd(stage, reading && content.state.kind === 'loaded')

  return (
    <>
      <header className="viewer-head">
        {!onClose && <BackToDocuments meetingId={meeting.id} reading={reading} />}
        <FileTypeTag kind={kind} />
        <h1 className="viewer-title" data-tooltip={doc.fileName}>
          {doc.fileName}
        </h1>
        {onClose && <ViewerClose onClose={onClose} />}
        {/* On a phone the name gets the first line to itself, the controls go under it. */}
        <span className="viewer-break" aria-hidden="true" />
        {sensitivity && sensitivity !== 'Normal' && <SensitivityBadge sensitivity={sensitivity} />}
        <span className="viewer-meeting">{meeting.title}</span>
        <span className="viewer-spacer" />
        {pdf && page && (
          <span className="viewer-page" aria-live="polite">
            Trang {page.current} / {page.total}
          </span>
        )}
        <ViewerZoom zoom={zoom} onZoom={setZoom} />
        {reading && <ReadConfirmButton meetingId={meeting.id} meetingDocumentId={doc.id} progress={progress} />}
        <button
          type="button"
          className={commentsOpen ? 'btn btn-outline is-active' : 'btn btn-outline'}
          aria-pressed={commentsOpen}
          onClick={() => setCommentsOpen(!commentsOpen)}
        >
          <Icon name="messageSquare" size={16} />
          <span className="viewer-download-label">Góp ý</span>
          {commentCount > 0 && <span className="viewer-count">{commentCount}</span>}
        </button>
        <WatermarkTip canDownload={canDownload} />
        {canDownload ? (
          <button
            type="button"
            className="btn btn-outline"
            disabled={busyId === doc.id}
            onClick={() => void download(doc)}
          >
            <Icon name="download" size={16} />
            <span className="viewer-download-label">Tải về</span>
          </button>
        ) : (
          <OnlineOnly guest={!!guestScope} />
        )}
      </header>

      <div className="viewer-body">
        <main className="viewer-stage" ref={stage}>
          {/* ADR-0103, ADR-0111: every meeting document, a Secret meeting's included, is shown as stored and carries
              the reader's name as an overlay; only a downloaded copy is stamped by the server. */}
          {content.state.kind === 'loaded' && <ViewerWatermark />}
          {content.state.kind === 'error' ? (
            <div className="viewer-message">
              <div className="alert alert-error" role="alert">
                <p>{content.state.message}</p>
                {!content.state.final && (
                  <button type="button" className="btn btn-outline btn-sm" onClick={content.retry}>
                    <Icon name="refresh" size={16} />
                    Thử lại
                  </button>
                )}
              </div>
            </div>
          ) : content.state.kind === 'loaded' ? (
            pdf ? (
              <PdfView blob={content.state.blob} zoom={ZOOMS[zoom]} onPage={setPage} />
            ) : kind === 'xlsx' ? (
              <XlsxView blob={content.state.blob} zoom={ZOOMS[zoom]} />
            ) : (
              <DocxView blob={content.state.blob} zoom={ZOOMS[zoom]} />
            )
          ) : (
            <div className="viewer-message" aria-busy="true">
              Đang tải tài liệu…
            </div>
          )}
        </main>
        {commentsOpen && (
          <CommentsPanel
            meetingId={meeting.id}
            meetingDocumentId={doc.id}
            pdf={pdf}
            currentPage={page?.current ?? null}
            closedNote={
              meeting.status === 'Cancelled'
                ? 'Cuộc họp đã huỷ nên không góp ý thêm được.'
                : 'Cuộc họp đã kết thúc nên không góp ý thêm được.'
            }
            onCount={setCommentCount}
            onGone={onStale}
            onClose={() => setCommentsOpen(false)}
          />
        )}
      </div>
    </>
  )
}

/**
 * The viewer's close, over a page: the header's last control on a wide screen, beside the name on a phone (CSS), so
 * it is always the top-right corner.
 */
export function ViewerClose({ onClose }: { onClose: () => void }) {
  return (
    <button type="button" className="icon-button icon-button-sm viewer-close" onClick={onClose} aria-label="Đóng" data-tooltip="Đóng">
      <Icon name="x" size={18} />
    </button>
  )
}

/**
 * Removed, unreadable or unknown: the page's NotFound, or over a page the server's own words for it (MSG156 for a
 * meeting's document, MSG175 for a library's) with the way out.
 */
export function ViewerGone({
  onClose,
  message = 'Không truy cập được tài liệu của cuộc họp.',
}: {
  onClose?: () => void
  message?: string
}) {
  if (!onClose) return <NotFound />
  return (
    <div className="viewer">
      <header className="viewer-head">
        <span className="viewer-spacer" />
        <ViewerClose onClose={onClose} />
      </header>
      <div className="viewer-message">
        <p>{message}</p>
      </div>
    </div>
  )
}

/**
 * `reached` once the reader has scrolled to the end of what is drawn (UC-42) — the last PDF page or the
 * end of a DOCX, the bottom of an XLSX sheet — or the whole document fits on screen. Nothing drawn yet is never the end. `unreadable`
 * when the renderer could not draw the file, so the reader is told instead of waiting on a locked button.
 * Either one stays. Checked on scroll and every second, since pages keep drawing after the file loads.
 */
function useReachedEnd(stage: RefObject<HTMLElement | null>, active: boolean) {
  const [progress, setProgress] = useState<ReadProgress>('reading')
  useEffect(() => {
    const el = stage.current
    if (!active || progress !== 'reading' || !el) return
    const check = () => {
      const scroller = el.querySelector<HTMLElement>('.viewer-scroll')
      if (scroller?.querySelector('.viewer-message .alert-error')) return setProgress('unreadable')
      if (!scroller?.querySelector('.pdf-page, .docx-sheet [data-drawn], .xlsx-sheet')) return
      if (scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 8) setProgress('reached')
    }
    // Scroll does not bubble: listen in the capture phase for the renderer's own scroll box.
    el.addEventListener('scroll', check, { capture: true, passive: true })
    const timer = window.setInterval(check, 1000)
    return () => {
      el.removeEventListener('scroll', check, { capture: true })
      window.clearInterval(timer)
    }
  }, [stage, active, progress])
  return progress
}

/**
 * "‹ Tài liệu": the tab the call room opened (`?from=room`, nothing before it) closes, so the room's
 * tab comes back; otherwise back to the meeting tab it was opened from (`?back=agenda|votes`, Tài liệu without
 * one) — or its Biểu quyết tab when the document was opened to be read for a vote. A browser that refuses to
 * close the tab navigates instead.
 */
function BackToDocuments({ meetingId, reading }: { meetingId: string; reading: boolean }) {
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const back = BACK_TABS.find((t) => t.id === params.get('back')) ?? (reading ? BACK_TABS[1] : DOCUMENTS_TAB)
  const to = useMeetingPagePath()(meetingId, back.id)
  return (
    <Link
      className="back-link viewer-back"
      to={to}
      onClick={(event) => {
        if (params.get('from') !== 'room' || window.history.length > 1) return
        event.preventDefault()
        window.close()
        setTimeout(() => navigate(to))
      }}
    >
      <Icon name="chevronLeft" size={16} />
      {back.label}
    </Link>
  )
}

const DOCUMENTS_TAB = { id: 'documents', label: 'Tài liệu' }
/** The other tabs that list documents and link to the viewer. */
const BACK_TABS = [
  { id: 'agenda', label: 'Nội dung' },
  { id: 'votes', label: 'Biểu quyết' },
]

/**
 * The file's bytes, read once per open. A busy server (503, MSG158) is tried again by itself after about 2, 4 and 8
 * seconds while "Đang tải" stays up (ADR-0111); after that "Thử lại" reads again. MSG382 is final.
 */
function useContent(meetingId: string, documentId: string) {
  const handleAccessLost = useAccessLost()
  const [state, setState] = useState<Content>({ kind: 'loading' })
  const generation = useRef(0)

  const load = useCallback(async () => {
    const current = ++generation.current
    for (let failures = 1; ; failures++) {
      try {
        const blob = await getMeetingDocumentContent(meetingId, documentId)
        if (current === generation.current) setState({ kind: 'loaded', blob })
        return
      } catch (err) {
        if (current !== generation.current) return
        const delay = documentRetryDelay(failures, err instanceof ApiError ? err.status : null)
        if (delay !== null) {
          await wait(delay)
          // Left the page, or opened another document, while waiting.
          if (current !== generation.current) return
          continue
        }
        if (handleAccessLost(err)) return
        setState(
          isApiError(err, 404)
            ? { kind: 'gone' }
            : {
                kind: 'error',
                message: errorMessage(err),
                // A file gone from the store: trying again gives the same answer.
                final: isApiError(err, 410, 'MSG382'),
              },
        )
        return
      }
    }
  }, [meetingId, documentId, handleAccessLost])

  useEffect(() => {
    void Promise.resolve().then(load)
    const loads = generation
    return () => {
      loads.current++
    }
  }, [load])

  const retry = useCallback(() => {
    setState({ kind: 'loading' })
    void load()
  }, [load])

  return { state, retry }
}

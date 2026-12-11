import { useRef, useState, type DragEvent } from 'react'
import { useUploads } from '../uploads/uploadsContext'
import type { UploadRequest } from '../uploads/uploadStore'
import { fileKindOfName, type FileKind } from './documentFile'
import { findHiddenContent, type HiddenContent } from './xlsx'

// UC-36a, UC-39, NFR, UC-36b — the server's DocumentFileRules (meeting decision 19/11/2026: 10 MB a file, 10 files and
// 100 MB an upload). Checked here first: a body past the limit is cut off while the browser is still sending,
// and the browser then sees a network error, not a code.
const MB = 1024 * 1024
const MAX_FILE_BYTES = 10 * MB
const MAX_FILES = 10
const MAX_TOTAL_BYTES = 100 * MB

/** MSG164 and MSG288's wording: the same situations, caught before sending. */
export const INVALID_FILES = 'Hãy chọn tệp PDF, DOCX hoặc XLSX hợp lệ, mỗi tệp không quá 10 MB.'
export const OVER_LIMIT = 'Mỗi lần tải tối đa 10 tệp, tổng dung lượng không quá 100 MB.'
/** The dropzone's line: the limits, before anything is picked. */
export const LIMITS_HINT = 'PDF, DOCX, XLSX, mỗi tệp tối đa 10 MB, mỗi lần tối đa 10 tệp, 100 MB'

/** A file left out of the pick, and why: the too-big ones are named apart from the wrong kind. */
export interface RejectedFile {
  name: string
  tooBig: boolean
}

/** One picked file, for the request that sends it. */
export interface PickedFile {
  file: File
  kind: FileKind
}

interface Picked extends PickedFile {
  key: number
  /** An XLSX's hidden sheets, rows and columns, once read: the viewer hides them, a download does not. */
  hidden?: HiddenContent | null
}

/**
 * Picking files for the upload queue: the meeting upload (UC-36a AF-1), the upload into an agenda item
 * (UC-36b AF-1) and the library upload (UC-39) share it. Each file goes as its own request, so one bad
 * file does not hold back the others, and a failed one is tried again on its own (PO 27/10/2026). The
 * dialog closes as soon as the files are queued; the tray follows them.
 * `roomLeft` is what the system's document storage still holds (ADR-0034), so a pick that does not fit is refused
 * before it is sent.
 */
export function useFileUpload({
  toRequest,
  roomLeft,
  onQueued,
}: {
  toRequest: (picked: PickedFile) => UploadRequest
  roomLeft?: number
  onQueued: (count: number) => void
}) {
  const uploads = useUploads()
  const [picked, setPicked] = useState<Picked[]>([])
  const [rejected, setRejected] = useState<RejectedFile[]>([])
  const [dragging, setDragging] = useState(false)
  const nextKey = useRef(0)

  const total = picked.reduce((n, p) => n + p.file.size, 0)
  const overLimit = picked.length > MAX_FILES || total > MAX_TOTAL_BYTES
  const overQuota = roomLeft !== undefined && total > roomLeft
  const canSubmit = picked.length > 0 && !overLimit && !overQuota

  function add(files: FileList | null) {
    if (!files) return
    const ok: Picked[] = []
    const bad: RejectedFile[] = []
    for (const file of Array.from(files)) {
      const kind = fileKindOfName(file.name)
      if (!kind || file.size === 0) bad.push({ name: file.name, tooBig: false })
      else if (file.size > MAX_FILE_BYTES) bad.push({ name: file.name, tooBig: true })
      else ok.push({ key: nextKey.current++, file, kind })
    }
    setRejected(bad)
    setPicked((p) => [...p, ...ok])
    for (const p of ok) {
      if (p.kind !== 'xlsx') continue
      void findHiddenContent(p.file).then((hidden) =>
        setPicked((all) => all.map((x) => (x.key === p.key ? { ...x, hidden } : x))),
      )
    }
  }

  function submit() {
    if (!canSubmit) return
    uploads.enqueue(picked.map(toRequest))
    onQueued(picked.length)
  }

  function onDrop(event: DragEvent) {
    event.preventDefault()
    setDragging(false)
    add(event.dataTransfer.files)
  }

  return {
    picked,
    setPicked,
    rejected,
    dragging,
    setDragging,
    total,
    overLimit,
    overQuota,
    add,
    submit,
    onDrop,
    canSubmit,
  }
}

export type FileUpload = ReturnType<typeof useFileUpload>

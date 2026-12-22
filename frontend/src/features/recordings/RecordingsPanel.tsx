import { useCallback, useEffect, useRef, useState } from 'react'
import { eraseRecording, getRecordingDownload, getRecordingPlayback, listRecordings } from '../../api/recordings'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Badge, type BadgeTone } from '../../components/Badge'
import { Icon } from '../../components/Icon'
import { InfoTip } from '../../components/InfoTip'
import { useToast } from '../../components/toastContext'
import { errorMessage, isApiError } from '../../lib/errors'
import { formatDateTime } from '../../lib/format'
import type { Recording, RecordingList, RecordingSource } from '../../types/recording'
import type { TranscriptStatus } from '../../types/transcript'
import { useAccessLost } from '../auth/useAccessLost'
import { useMeetingEvents } from '../meetings/useMeetingEvents'
import { LINK_RETRY_MS } from '../speech/useClipPlayer'
import { useUploadsSettled } from '../uploads/uploadsContext'
import { ConsentDialog } from './ConsentDialog'
import { formatSize, probeDuration } from './format'
import { PlayerBar } from './PlayerBar'
import { rememberSpeed, storedSpeed } from './playerSpeed'
import { formatSpan, processingTime } from './transcribeTime'
import { TranscriptView } from './TranscriptView'
import { AUDIO_ACCEPT, fileProblem, isTooLarge, limitHint, tooLargeMessage } from './uploadLimit'
import { DEFAULT_PURPOSE, recordingsTarget, useRecordingSave } from './useRecordingSave'
import { RECORDINGS_EVENTS } from './useRoomRecordings'

/**
 * SCRUM-29 — the meeting's room recordings, in the Bản ghi tab. The Secretary records the room with the mic card in
 * the corner of every tab (RecorderCard), and uploads a file recorded elsewhere from here. ADR-0041: each take of the
 * room mic is appended to one recording, transcribed again as a whole, so the tab reads as one meeting; the take being
 * recorded shows as such to everyone, and nobody hears it before the mic goes off.
 *
 * Nothing is kept before the Secretary confirms the participants were told and nobody objected; the purpose they
 * confirm is stored with the file, and every row says when it will be erased.
 */

/** Same pace as an open transcript (TranscriptView). */
const TRANSCRIPT_POLL_MS = 4000
/** How often an open recording asks whether its light copy (ADR-0094) is ready; an hour of WAV takes the server seconds. */
const COPY_CHECK_MS = 5000

type LoadState = { kind: 'loading' } | { kind: 'error'; message: string } | { kind: 'loaded'; data: RecordingList }

/**
 * `existingOnly`: an online meeting has no room to record (ADR-0040) — show what it has, its combined recording built
 * after it ends from every mic (ADR-0069) or recordings made before, and nothing at all otherwise.
 * `micInCall`: the room mic is switched on in the call room, not from the corner card — a hybrid meeting whose call room
 * can be used (ADR-0072) — so the empty state points there.
 */
export function RecordingsPanel({
  meetingId,
  existingOnly = false,
  micInCall = false,
}: {
  meetingId: string
  existingOnly?: boolean
  micInCall?: boolean
}) {
  const toast = useToast()
  const handleAccessLost = useAccessLost()
  const [state, setState] = useState<LoadState>({ kind: 'loading' })
  const maxUploadBytes = state.kind === 'loaded' ? state.data.maxUploadBytes : undefined
  const save = useRecordingSave(meetingId, maxUploadBytes)
  const [upload, setUpload] = useState<File | null>(null)
  const [purpose, setPurpose] = useState(DEFAULT_PURPOSE)
  const [erasing, setErasing] = useState<Recording | null>(null)
  const fileInput = useRef<HTMLInputElement>(null)

  // A response that arrives after the panel moved on (another meeting, unmounted) is dropped.
  const generation = useRef(0)
  const load = useCallback(
    async (quiet = false) => {
      const mine = generation.current
      try {
        const data = await listRecordings(meetingId)
        if (mine === generation.current) setState({ kind: 'loaded', data })
      } catch (error) {
        // A background refresh that fails keeps the list on screen; the next one tries again.
        if (mine !== generation.current || handleAccessLost(error) || quiet) return
        setState({ kind: 'error', message: errorMessage(error) })
      }
    },
    [meetingId, handleAccessLost],
  )

  useEffect(() => {
    void Promise.resolve().then(() => load())
    const loads = generation
    return () => {
      loads.current++
    }
  }, [load])

  // Transcripts are made in the background after a save (SCRUM-31). Follow the list until none is
  // left waiting, so a row's badge changes without opening it or reloading the page.
  const transcribing =
    state.kind === 'loaded' &&
    state.data.items.some(
      (r) => r.status !== 'Deleted' && (r.transcriptStatus === 'Pending' || r.transcriptStatus === 'Processing'),
    )
  useEffect(() => {
    if (!transcribing) return
    const timer = window.setInterval(() => void load(true), TRANSCRIPT_POLL_MS)
    return () => window.clearInterval(timer)
  }, [transcribing, load])

  useUploadsSettled(recordingsTarget(meetingId), () => void load())
  // A take opened or saved, a file kept or erased, a transcript done: on any screen of the meeting.
  useMeetingEvents(meetingId, () => void load(true), RECORDINGS_EVENTS)

  const data = state.kind === 'loaded' ? state.data : null
  const canUpload = !existingOnly && (data?.canUpload ?? false)
  // Nothing to show is the likely answer there: no placeholder that would vanish once the list comes back empty.
  if (existingOnly && (state.kind === 'loading' || (data?.items.every((r) => r.status === 'Deleted') ?? false))) return null

  // An erased recording leaves the tab (PO 29/10/2026); its audit trail stays on the server.
  // A take still being recorded has no row (Hải 25/11/2026): the mic card, the chip by the title and the call room
  // already say the room is being recorded.
  const kept = data?.items.filter((r) => r.status !== 'Deleted' && r.status !== 'Pending') ?? []
  const live = data?.items.some((r) => r.status === 'Pending') ?? false
  return (
    <section className="list-panel recordings-panel recordings-page" aria-label="Bản ghi">
      <div className="toolbar">
        <h2 className="recordings-title">Bản ghi</h2>
        {canUpload && (
          <div className="toolbar-end row-actions">
            <button
              type="button"
              className="btn btn-outline"
              onClick={() => fileInput.current?.click()}
              data-tooltip={['mp3, m4a, wav, webm, ogg', limitHint(maxUploadBytes)].filter(Boolean).join(' · ')}
            >
              <Icon name="upload" size={18} />
              Tải tệp lên
            </button>
            <input
              ref={fileInput}
              type="file"
              accept={AUDIO_ACCEPT}
              hidden
              onChange={(event) => {
                const file = event.target.files?.[0]
                event.target.value = ''
                if (!file) return
                // MSG293 before a byte is sent: past the limit the server drops the connection mid-way, which the
                // browser would only report as a network error.
                const problem = fileProblem(file.name, file.size)
                if (problem) toast.show(problem, 'error')
                else if (isTooLarge(file.size, maxUploadBytes)) toast.show(tooLargeMessage(maxUploadBytes!), 'error')
                else setUpload(file)
              }}
            />
          </div>
        )}
      </div>

      {state.kind === 'error' && (
        <div className="alert alert-error recordings-alert" role="alert">
          <p>{state.message}</p>
          <button type="button" className="btn btn-outline btn-sm" onClick={() => void load()}>
            <Icon name="refresh" size={16} />
            Thử lại
          </button>
        </div>
      )}

      {state.kind === 'loading' && (
        <ul className="recording-list" aria-busy="true">
          {[0, 1].map((i) => (
            <li key={i} className="recording-row recording-skeleton">
              <span className="recording-icon" />
              <span className="skeleton" />
            </li>
          ))}
        </ul>
      )}

      {data && kept.length === 0 && (
        <div className="cell-empty">
          <p className="empty-title">Chưa có bản ghi.</p>
          {/* The mic card is in the corner only while the meeting runs (canRecord); before or after it, a file is the
              only way in. ADR-0061: a hybrid meeting's room is recorded live only, so its words keep their time, and
              ADR-0072 moved its switch into the call room: the card shows there only when the call cannot be used. */}
          {live ? (
            <p className="field-hint">Có bản ghi khi tắt mic phòng.</p>
          ) : data.canRecord && micInCall ? (
            <p className="field-hint">Bật mic phòng trong phòng họp trực tuyến.</p>
          ) : data.canRecord && canUpload ? (
            <p className="field-hint">Bật mic phòng ở ô góc màn hình, hoặc tải tệp ghi sẵn lên.</p>
          ) : data.canRecord ? (
            <p className="field-hint">Bật mic phòng ở ô góc màn hình.</p>
          ) : (
            canUpload && <p className="field-hint">Tải tệp ghi sẵn lên.</p>
          )}
        </div>
      )}

      {data && kept.length > 0 && (
        <ul className="recording-list">
          {/* Oldest first, each with its transcript under it: the tab reads in the order the meeting went. */}
          {[...kept]
            .reverse()
            .map((recording) => (
              <RecordingRow
                key={recording.id}
                meetingId={meetingId}
                recording={recording}
                online={existingOnly}
                onErase={() => setErasing(recording)}
              />
            ))}
        </ul>
      )}

      {upload && (
        <ConsentDialog
          consent={{ kind: 'upload', file: upload }}
          purpose={purpose}
          onPurpose={setPurpose}
          onClose={() => setUpload(null)}
          onConfirm={() => {
            const file = upload
            setUpload(null)
            void probeDuration(file).then((durationMs) =>
              save({
                blob: file,
                fileName: file.name,
                source: 'Upload',
                durationMs,
                purpose: purpose.trim() || DEFAULT_PURPOSE,
              }),
            )
          }}
        />
      )}

      {erasing && (
        <ConfirmDialog
          title="Xoá bản ghi?"
          confirmLabel="Xoá bản ghi"
          pendingLabel="Đang xoá…"
          cancelLabel="Giữ lại"
          tone="danger"
          onClose={() => setErasing(null)}
          onConfirm={async () => {
            try {
              const result = await eraseRecording(erasing.id)
              toast.show(result.message, 'success')
            } catch (error) {
              if (isApiError(error, 403, 'MSG295')) {
                void load()
                throw error
              }
              if (handleAccessLost(error)) return
              throw error
            }
            setErasing(null)
            await load()
          }}
        >
          <p>
            Âm thanh và bản gỡ băng của “{erasing.fileName}” bị xoá vĩnh viễn. Hệ thống chỉ giữ lại dòng ghi nhận đã có
            bản ghi này và ai đã xoá.
          </p>
        </ConfirmDialog>
      )}
    </section>
  )
}

/** The name the server saves a download under (ADR-0069): the recording's own, ending in .mp3. */
function mp3Name(fileName: string) {
  const stem = fileName.replace(/\.[^./\\]*$/, '').trim()
  return `${stem || 'ban-ghi'}.mp3`
}

const SOURCE_LABEL: Record<RecordingSource, string> = {
  BrowserCapture: 'Mic phòng',
  Upload: 'Tải lên',
  Combined: 'Tổng hợp',
}

const TRANSCRIPT_BADGE: Partial<Record<TranscriptStatus, { tone: BadgeTone; label: string }>> = {
  Pending: { tone: 'amber', label: 'Chờ chuyển chữ' },
  Processing: { tone: 'amber', label: 'Đang chuyển chữ' },
  Completed: { tone: 'emerald', label: 'Có bản gỡ băng' },
  Failed: { tone: 'red', label: 'Lỗi chuyển chữ' },
}

function RecordingRow({
  meetingId,
  recording,
  online,
  onErase,
}: {
  meetingId: string
  recording: Recording
  online: boolean
  onErase: () => void
}) {
  const deleted = recording.status === 'Deleted'
  // Open from the start: what the machine wrote down is what people come to the tab for.
  const [open, setOpen] = useState(!deleted)
  const [playback, setPlayback] = useState<
    { kind: 'loading' } | { kind: 'ready'; url: string } | { kind: 'error'; message: string } | null
  >(null)
  // Follows the transcript while it is open, so the badge changes the moment it finishes; a newer
  // status from the list (refreshed while transcripts are pending) wins whenever it changes.
  const [transcriptStatus, setTranscriptStatus] = useState(recording.transcriptStatus)
  const [listedStatus, setListedStatus] = useState(recording.transcriptStatus)
  if (recording.transcriptStatus !== listedStatus) {
    setListedStatus(recording.transcriptStatus)
    setTranscriptStatus(recording.transcriptStatus)
  }
  const audio = useRef<HTMLAudioElement>(null)
  const toast = useToast()
  const [currentMs, setCurrentMs] = useState(0)
  const [lengthMs, setLengthMs] = useState(recording.durationMs)
  const [playing, setPlaying] = useState(false)
  const [speed, setSpeed] = useState(storedSpeed)
  const [volume, setVolume] = useState(1)
  const [muted, setMuted] = useState(false)
  // The element reports its time four times a second at best; the transcript marks the word being said, so while it
  // plays the position is read ten times a second.
  useEffect(() => {
    if (!playing) return
    let frame = 0
    let shownAt = 0
    const tick = (now: number) => {
      const element = audio.current
      if (element && now - shownAt >= 100) {
        shownAt = now
        setCurrentMs(element.currentTime * 1000)
      }
      frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [playing])
  // Where the player was when its file was replaced (it grew, its light copy came, its link expired), to carry on from
  // there once the new one is loaded.
  const resume = useRef<{ ms: number; playing: boolean } | null>(null)
  const seek = (ms: number) => {
    const element = audio.current
    if (!element) return
    const at = Math.max(0, Math.min(lengthMs, ms))
    // Nothing loaded (a refused link, or its new one on the way): kept for when the sound is there.
    if (element.error || !element.readyState) resume.current = { ms: at, playing: resume.current?.playing ?? false }
    else element.currentTime = at / 1000
    setCurrentMs(at)
  }
  const badge = deleted ? undefined : TRANSCRIPT_BADGE[transcriptStatus]
  // The list is read again every few seconds while a transcript is made: its per cent rides on the badge.
  const percent = transcriptStatus === 'Processing' ? recording.transcriptProgressPercent : 0
  const tookMs =
    transcriptStatus === 'Completed'
      ? processingTime(recording.transcriptProcessingStartedAt, recording.transcriptCompletedAt)
      : null

  // ADR-0094: while the light copy is made, the link is asked for again every few seconds; once it is ready the player
  // moves to it where it was, and every later click loads in a moment instead of about five seconds.
  const [copyCheck, setCopyCheck] = useState(0)
  const handledCheck = useRef(0)
  // SCRUM-290: a link works for a few minutes only. When the player's is refused (a seek or a reload after it expired)
  // a new one is asked for and the player carries on where it was. One refused again right after means the file itself is
  // broken: the player stops there, and pressing play asks once more.
  const [relink, setRelink] = useState(0)
  const renewedAt = useRef(0)

  // The player's signed link is fetched each time the row opens: one from an earlier opening may have expired. And
  // again when the file grows (a room-mic take appended, ADR-0041): the player would keep the shorter file it loaded.
  // Then the player and the transcript stay where they are while the new link comes (team test 21/11/2026: the panel
  // collapsed to "Đang mở…" and back each time a take was saved, losing where the reader had scrolled).
  useEffect(() => {
    if (!open || deleted) return
    let gone = false
    let wait: ReturnType<typeof setTimeout> | undefined
    // Asked again only for the copy: a check that finds none yet, or none at all (no converter), leaves the player on
    // the file it plays.
    const recheck = copyCheck !== handledCheck.current
    handledCheck.current = copyCheck
    void Promise.resolve().then(async () => {
      if (gone) return
      setPlayback((shown) => (shown?.kind === 'ready' ? shown : { kind: 'loading' }))
      try {
        const { url, preparing } = await getRecordingPlayback(recording.id)
        if (gone) return
        if (preparing) wait = setTimeout(() => setCopyCheck((n) => n + 1), COPY_CHECK_MS)
        if (recheck && (preparing || !url.includes('&copy=1'))) return
        const element = audio.current
        // After a refused link the player's own state is gone: where it was is what onError kept.
        if (element?.currentSrc && !element.error)
          resume.current = { ms: element.currentTime * 1000, playing: !element.paused }
        setPlayback({ kind: 'ready', url })
      } catch (error) {
        if (gone) return
        setPlayback((shown) => (shown?.kind === 'ready' ? shown : { kind: 'error', message: errorMessage(error) }))
        // The player waits on a refused link and no new one came: it stops, and play asks again.
        if (audio.current?.error) {
          if (resume.current) resume.current.playing = false
          setPlaying(false)
          toast.show(errorMessage(error), 'error')
        }
      }
    })
    return () => {
      gone = true
      clearTimeout(wait)
    }
  }, [open, deleted, recording.id, recording.byteSize, copyCheck, relink, toast])

  const renewLink = (ms: number, playing: boolean) => {
    renewedAt.current = Date.now()
    resume.current = { ms, playing }
    setRelink((n) => n + 1)
  }
  // A signed link followed by the browser itself: a recording can be hundreds of megabytes. Always saved as MP3
  // (ADR-0069), converted on the server while it downloads.
  const download = async () => {
    try {
      const link = document.createElement('a')
      link.href = (await getRecordingDownload(recording.id)).url
      link.download = mp3Name(recording.fileName)
      document.body.append(link)
      link.click()
      link.remove()
    } catch (error) {
      toast.show(errorMessage(error), 'error')
    }
  }

  // Only who kept it (Hải 25/11/2026): the time is on the line, the purpose was agreed when the mic was switched on.
  const details = [
    `Lưu bởi ${recording.createdByName}`,
    deleted && recording.deletedAt && `Đã xoá lúc ${formatDateTime(recording.deletedAt)}`,
  ]
    .filter(Boolean)
    .join(' · ')

  return (
    <li className={`recording-row${deleted ? ' recording-deleted' : ''}${open ? ' recording-open' : ''}`}>
      <span className="recording-icon" aria-hidden="true">
        <Icon name="fileAudio" size={18} />
      </span>
      <div className="recording-main">
        <span className="recording-name" title={recording.fileName}>
          {recording.fileName}
        </span>
        {/* Who kept it: behind an (i) a tap reaches too, never a hover on the line. */}
        <span className="recording-meta">
          <Badge tone="slate">{SOURCE_LABEL[recording.source]}</Badge>
          {deleted ? (
            <Badge tone="red">Đã xoá</Badge>
          ) : (
            <>
              {badge && (
                <Badge tone={badge.tone}>
                  {badge.label}
                  {percent > 0 && ` ${percent}%`}
                </Badge>
              )}
              {tookMs !== null && <span>chuyển chữ {formatSpan(tookMs)}</span>}
              <span>{formatSize(recording.byteSize)}</span>
            </>
          )}
          <span>{formatDateTime(recording.createdAt)}</span>
          <InfoTip text={details} />
        </span>
      </div>
      {!deleted && (
        <div className="row-actions recording-actions">
          <button
            type="button"
            className="btn btn-outline btn-icon btn-sm"
            onClick={() => {
              // A link from this opening may have expired by the next: it is fetched again then.
              if (open) setPlayback(null)
              setOpen(!open)
            }}
            aria-label={open ? 'Thu gọn' : 'Nghe và xem bản gỡ băng'}
            aria-expanded={open}
            data-tooltip={open ? 'Thu gọn' : 'Nghe và xem bản gỡ băng'}
          >
            <Icon name={open ? 'chevronUp' : 'chevronDown'} size={16} />
          </button>
          {recording.canDownload && (
            <button
              type="button"
              className="btn btn-outline btn-icon btn-sm"
              onClick={() => void download()}
              aria-label="Tải MP3"
              data-tooltip="Tải MP3"
            >
              <Icon name="download" size={16} />
            </button>
          )}
          {recording.canErase && (
            <button
              type="button"
              className="btn btn-danger btn-icon btn-sm"
              onClick={onErase}
              aria-label="Xoá bản ghi"
              data-tooltip="Xoá bản ghi"
            >
              <Icon name="trash" size={16} />
            </button>
          )}
        </div>
      )}
      {playback?.kind === 'loading' && <p className="recording-player field-hint">Đang mở…</p>}
      {playback?.kind === 'error' && (
        <p className="recording-player field-error" role="alert">
          {playback.message}
        </p>
      )}
      {playback?.kind === 'ready' && (
        <div className="recording-player recording-detail">
          <audio
            ref={audio}
            preload="metadata"
            src={playback.url}
            onTimeUpdate={(e) => setCurrentMs(e.currentTarget.currentTime * 1000)}
            onLoadedMetadata={(e) => {
              const element = e.currentTarget
              if (Number.isFinite(element.duration)) setLengthMs(element.duration * 1000)
              element.playbackRate = speed
              // The file grew under the player: carry on where it was.
              const was = resume.current
              resume.current = null
              if (was) {
                element.currentTime = was.ms / 1000
                if (was.playing) void element.play().catch(() => undefined)
              }
            }}
            onPlay={() => setPlaying(true)}
            onPause={() => setPlaying(false)}
            onError={(e) => {
              const element = e.currentTarget
              // A new link that fails before its sound loads leaves the element at 0: where it was is still in resume.
              const was = resume.current ?? { ms: element.currentTime * 1000, playing: !element.paused }
              if (Date.now() - renewedAt.current > LINK_RETRY_MS) {
                renewLink(was.ms, was.playing)
                return
              }
              // Said only to someone who pressed play: a broken file must not raise a toast each time the tab opens.
              if (playing || was.playing) toast.show('Không phát được tệp này.', 'error')
              resume.current = { ms: was.ms, playing: false }
              setPlaying(false)
            }}
          />
          <div className="recording-player-bar">
            <PlayerBar
              positionMs={currentMs}
              totalMs={lengthMs}
              playing={playing}
              onToggle={() => {
                const element = audio.current
                if (!element) return
                if (element.error && playing) {
                  // Paused while a new link is on its way: it loads, and waits.
                  if (resume.current) resume.current.playing = false
                  setPlaying(false)
                } else if (element.error) renewLink(resume.current?.ms ?? currentMs, true)
                else if (element.paused)
                  void element.play().catch(() => toast.show('Không phát được tệp này.', 'error'))
                else element.pause()
              }}
              onSeek={seek}
              playLabel="Nghe cả tệp"
              speed={speed}
              onSpeed={(value) => {
                setSpeed(value)
                rememberSpeed(value)
                if (audio.current) audio.current.playbackRate = value
              }}
              volume={volume}
              onVolume={(value) => {
                setVolume(value)
                setMuted(false)
                if (audio.current) {
                  audio.current.volume = value
                  audio.current.muted = false
                }
              }}
              muted={muted}
              onMute={(value) => {
                setMuted(value)
                if (audio.current) audio.current.muted = value
              }}
            />
          </div>
          {recording.source === 'Combined' ? (
            <p className="field-hint">
              {online
                ? 'Mic của từng người họp, ghép theo giờ thật để nghe lại.'
                : 'Mic phòng và mic của từng người họp trực tuyến, ghép theo giờ thật để nghe lại.'}
            </p>
          ) : (
            <TranscriptView
              meetingId={meetingId}
              fileName={recording.fileName}
              recordingId={recording.id}
              takes={recording.takes}
              listedStatus={recording.transcriptStatus}
              currentMs={currentMs}
              playing={playing}
              onPause={() => audio.current?.pause()}
              onSeek={(ms) => {
                const element = audio.current
                if (!element) return
                if (element.error) {
                  renewLink(ms, true)
                  return
                }
                element.currentTime = ms / 1000
                void element.play().catch(() => undefined)
              }}
              onStatus={setTranscriptStatus}
            />
          )}
        </div>
      )}
    </li>
  )
}

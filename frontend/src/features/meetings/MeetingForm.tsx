import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { useBeforeUnload } from 'react-router-dom'
import { BlockedButton } from '../../components/BlockedButton'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { DateField } from '../../components/DateField'
import { Dialog } from '../../components/Dialog'
import { SegmentedControl } from '../../components/SegmentedControl'
import { TimeField } from '../../components/TimeField'
import { fromDateTimeInput, toDateTimeInput } from '../../lib/dateInput'
import { errorMessage, isApiError } from '../../lib/errors'
import {
  MEETING_MODES,
  MEETING_MODE_LABEL,
  RESCHEDULABLE_STATUSES,
  SENSITIVITIES,
  SENSITIVITY_LABEL,
  type Meeting,
  type MeetingMode,
  type MeetingMutationResponse,
  type MeetingRequest,
  type Sensitivity,
} from '../../types/meeting'
import type { ParticipantSeed } from '../../types/participant'
import { rosterError, type RosterEntry } from '../participants/roster'
import { RosterField } from '../participants/RosterField'
import { useAuth } from '../auth/useAuth'
import { createMeetingPrefill } from './meetingDialogLink'
import { Icon } from '../../components/Icon'

/** The backend's limits (MeetingRules). The inputs enforce them; the backend checks again. */
const TITLE_MAX = 300
const LOCATION_MAX = 300
const ONLINE_LINK_MAX = 1000
const DESCRIPTION_MAX = 4000

/** `date` is the form's own field; the two times use the request's names so server errors land on them. */
type Field =
  | 'title'
  | 'description'
  | 'date'
  | 'plannedStartTime'
  | 'plannedEndTime'
  | 'mode'
  | 'sensitivity'
  | 'location'
  | 'onlineLink'
  | 'participants'
type FieldErrors = Partial<Record<Field, string>>

/** Field order on screen, so the first error to focus is the one highest on the page. */
const FIELD_ORDER: Field[] = [
  'title',
  'description',
  'date',
  'plannedStartTime',
  'plannedEndTime',
  'mode',
  'sensitivity',
  'location',
  'onlineLink',
  'participants',
]

interface Values {
  title: string
  description: string
  /** `YYYY-MM-DD` in the viewer's timezone. One meeting is one sitting, so one day (ADR-0013). */
  date: string
  /** `HH:mm` */
  start: string
  end: string
  /**
   * Days from `date` to the end's day. 0 for every meeting the form creates; an older meeting (a
   * migrated multi-session one, or one written through the API) may end on a later day, and the form
   * keeps that rather than silently moving the end onto the start's day.
   */
  endDays: number
  mode: MeetingMode
  sensitivity: Sensitivity
  location: string
  onlineLink: string
}

const MODE_OPTIONS = MEETING_MODES.map((value) => ({ value, label: MEETING_MODE_LABEL[value] }))
const SENSITIVITY_OPTIONS = SENSITIVITIES.map((value) => ({ value, label: SENSITIVITY_LABEL[value] }))
/** ADR-0040: how the meeting will be recorded follows from how it is held, in one line. */
const MODE_HINT: Record<MeetingMode, string> = {
  InPerson: 'Ghi âm: Thư ký ghi cả phòng.',
  Online: 'Ghi âm: mỗi người ghi micro của mình.',
  Hybrid: 'Ghi âm: mic phòng và micro người trực tuyến.',
}
/**
 * What a level changes, read from the rules: BR-009–BR-011 and MeetingDocumentService (documents),
 * PersonalLibraryService (an administrator's view of a library), RecordingContracts.Export, MinutesService
 * (exports). Nội bộ is Thường for members but locks downloads for Guests (MSG485) and logs each download (ADR-0089).
 */
const SENSITIVITY_HINT: Record<Sensitivity, string> = {
  Normal: 'Người dự họp xem và tải tài liệu.',
  Internal: 'Khách không tải tài liệu; mỗi lần tải được ghi nhật ký.',
  Secret: 'Không tải tài liệu, ghi âm, biên bản; mỗi lần xem được ghi nhật ký.',
}
/** AI-eCabinet's quick lengths under the times: one click sets the end from the start. */
const LENGTHS = [
  { minutes: 30, label: '30 phút' },
  { minutes: 60, label: '1 giờ' },
  { minutes: 120, label: '2 giờ' },
]

const toMinutes = (time: string) => {
  const m = /^(\d{2}):(\d{2})$/.exec(time)
  return m ? Number(m[1]) * 60 + Number(m[2]) : null
}

/** `HH:mm` plus some minutes, kept on the same day (the end of a one-day meeting). */
function addMinutes(time: string, minutes: number) {
  const total = Math.min((toMinutes(time) ?? 0) + minutes, 23 * 60 + 59)
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`
}

/** The meeting's length in minutes when both times are set on one day, else null. */
function lengthOf(values: { start: string; end: string }) {
  const start = toMinutes(values.start)
  const end = toMinutes(values.end)
  return start === null || end === null ? null : end - start
}
const FORM_ID = 'meeting-form'

/**
 * Create starts from the defaults the backend would apply anyway (in person, routine sensitivity)
 * and from the window AI-eCabinet fills for the day the calendar showed.
 */
function initialValues(meeting: Meeting | null, day: string | null): Values {
  const start = meeting ? toDateTimeInput(meeting.plannedStartTime) : ''
  const end = meeting ? toDateTimeInput(meeting.plannedEndTime) : ''
  const prefill = meeting ? null : createMeetingPrefill(day)
  return {
    title: meeting?.title ?? '',
    description: meeting?.description ?? '',
    date: prefill?.date ?? start.slice(0, 10),
    start: prefill?.start ?? start.slice(11),
    end: prefill?.end ?? end.slice(11),
    endDays: meeting ? daysBetween(start.slice(0, 10), end.slice(0, 10)) : 0,
    mode: meeting?.mode ?? 'InPerson',
    sensitivity: meeting?.sensitivity ?? 'Normal',
    location: meeting?.location ?? '',
    onlineLink: meeting?.onlineLink ?? '',
  }
}

const DAY = 86_400_000
/** Calendar days between two `YYYY-MM-DD` values; read as UTC so a DST change cannot shave an hour off. */
const daysBetween = (from: string, to: string) => Math.round((Date.parse(to) - Date.parse(from)) / DAY)
const addDays = (date: string, days: number) => new Date(Date.parse(date) + days * DAY).toISOString().slice(0, 10)

const startOf = (values: Values) => (values.date && values.start ? fromDateTimeInput(`${values.date}T${values.start}`) : null)
const endOf = (values: Values) =>
  values.date && values.end ? fromDateTimeInput(`${addDays(values.date, values.endDays)}T${values.end}`) : null

/** BR-029: a meeting not started 24 hours after its planned start is cancelled by the system. */
// ponytail: mirrors the server's default Meetings:AutoCancelAfterHours (24); read it from an endpoint if it is ever changed.
const OVERDUE_MS = 24 * 3_600_000
const OVERDUE_MESSAGE = 'Giờ bắt đầu đã qua hơn 24 giờ nên cuộc họp sẽ bị tự huỷ. Chọn giờ khác.'
/** MSG154, shown by the form itself: saving an edit that changes nothing. */
const NO_CHANGES = 'Không có thay đổi cần lưu.'

/**
 * A Draft or Rejected meeting may be saved with a start already past (it is not announced yet), but
 * once the start is 24 hours past the system cancels it within minutes (BR-029, SCRUM-149): warn
 * while the start is past, refuse past 24 hours. Create and reschedule refuse any past start already.
 */
function pastStart(values: Values): 'past' | 'overdue' | null {
  const start = startOf(values)
  if (!start) return null
  const ago = Date.now() - new Date(start).getTime()
  return ago > OVERDUE_MS ? 'overdue' : ago > 0 ? 'past' : null
}

/** BR-013: checked as soon as both times are known rather than only on submit. */
function endError(values: Values): string | undefined {
  const start = startOf(values)
  const end = endOf(values)
  if (start && end && end <= start) return 'Thời gian kết thúc phải sau thời gian bắt đầu.'
  return undefined
}

/**
 * BR-013 and — on create (BR-013) and reschedule (BR-015) — a start in the future: the same
 * rules the backend applies, so the commonest mistakes never cost a round trip.
 */
function validate(values: Values, needsFutureStart: boolean): FieldErrors {
  const errors: FieldErrors = {}
  if (!values.title.trim()) errors.title = 'Tên cuộc họp không được để trống.'
  if (!values.date) errors.date = 'Vui lòng chọn ngày họp.'
  if (!values.start) errors.plannedStartTime = 'Vui lòng chọn giờ bắt đầu.'
  if (!values.end) errors.plannedEndTime = 'Vui lòng chọn giờ kết thúc.'
  const end = endError(values)
  if (end) errors.plannedEndTime = end
  const start = startOf(values)
  if (needsFutureStart && start && new Date(start).getTime() <= Date.now()) {
    errors.plannedStartTime = 'Thời gian bắt đầu phải sau thời điểm hiện tại.'
  } else if (!needsFutureStart && pastStart(values) === 'overdue') {
    errors.plannedStartTime = OVERDUE_MESSAGE
  }
  if (values.mode !== 'InPerson' && values.onlineLink.trim().length > ONLINE_LINK_MAX) {
    errors.onlineLink = 'Link họp trực tuyến không được vượt quá 1.000 ký tự.'
  }
  return errors
}

/** How long the meeting runs, "1 ngày 2 giờ 30 phút"; null until both ends are set and in order. */
function durationLabel(values: Values) {
  const start = startOf(values)
  const end = endOf(values)
  if (!start || !end) return null
  const minutes = Math.round((Date.parse(end) - Date.parse(start)) / 60_000)
  if (minutes <= 0) return null
  const parts = [
    [Math.floor(minutes / 1440), 'ngày'],
    [Math.floor((minutes % 1440) / 60), 'giờ'],
    [minutes % 60, 'phút'],
  ] as const
  return parts
    .filter(([n]) => n > 0)
    .map(([n, unit]) => `${n} ${unit}`)
    .join(' ')
}

function toRequest(values: Values): MeetingRequest {
  return {
    title: values.title.trim(),
    plannedStartTime: startOf(values)!,
    plannedEndTime: endOf(values)!,
    mode: values.mode,
    // What the mode hides stays in the form (switching back restores it) but is not saved: an online
    // meeting has no room, an in-person one no link.
    location: values.mode === 'Online' ? '' : values.location.trim(),
    onlineLink: values.mode === 'InPerson' ? null : values.onlineLink.trim() || null,
    sensitivity: values.sensitivity,
    description: values.description,
  }
}

/**
 * MSG277 names a picked person by position (`participants[2].userId`); the form shows it on that
 * person's row, and anything about the roster as a whole under the field.
 */
function rosterServerErrors(errors: Record<string, unknown>, roster: RosterEntry[]) {
  const rows: Record<string, string> = {}
  let whole: string | undefined
  for (const [key, raw] of Object.entries(errors)) {
    const message = Array.isArray(raw) ? String(raw[0]) : String(raw)
    const index = /^participants\[(\d+)\]/.exec(key)?.[1]
    const entry = index === undefined ? undefined : roster[Number(index)]
    if (entry) rows[entry.userId] ??= message
    else if (key.startsWith('participants')) whole ??= message
  }
  // A row's own message is enough; the field adds one only for a problem with the list as a whole.
  return { rows, whole }
}

function sameValues(a: Values, b: Values) {
  return (Object.keys(a) as (keyof Values)[]).every((key) => a[key] === b[key])
}

/**
 * UC-13, UC-14 share this form, so creating and editing cannot drift apart. It is a dialog over
 * the current screen, as AI-eCabinet's create and edit forms are, in the same sections: content,
 * time, how, and (create only) who attends. A Published meeting opens it in reschedule mode
 * (UC-14 AF-1): only the times, place and link stay editable (BR-015).
 *
 * The caller owns what differs: where the meeting comes from, what a save calls, and the errors
 * only one of them can hit (404 and 409 exist only for an edit). Everything the user types is kept
 * when a save fails; closing a touched form asks first.
 */
export function MeetingForm({
  meeting,
  day = null,
  title,
  notice,
  submitLabel,
  pendingLabel,
  onSubmit,
  onSaved,
  onError,
  onClose,
}: {
  /** The meeting being edited, or null to create one. */
  meeting: Meeting | null
  /** Create only: the day the calendar showed (`?create=`), which seeds the window. */
  day?: string | null
  title: string
  /** Shown above the sections, e.g. why a rejected meeting is not resubmitted by saving. */
  notice?: ReactNode
  submitLabel: string
  pendingLabel: string
  /** On create the body also carries `participants`; an edit never sends them (the roster has its own tab). */
  onSubmit: (body: MeetingRequest & { participants?: ParticipantSeed[] }) => Promise<MeetingMutationResponse>
  onSaved: (response: MeetingMutationResponse) => void
  /** Returns true when the page has handled the failure itself; otherwise the form shows it. */
  onError: (error: unknown) => boolean
  onClose: () => void
}) {
  const { user } = useAuth()
  const reschedule = !!meeting && RESCHEDULABLE_STATUSES.includes(meeting.status)
  const needsFutureStart = !meeting || reschedule
  const [initial] = useState(() => initialValues(meeting, day))
  const [values, setValues] = useState(initial)
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [formNotice, setFormNotice] = useState<string | null>(null)
  const [pending, setPending] = useState(false)
  const [confirmDiscard, setConfirmDiscard] = useState(false)
  /**
   * Who attends: chosen only when creating; afterwards the attendees tab manages it. It starts with
   * the organizer as Chair, as AI-eCabinet does; they may hand the chair on or leave the list, since
   * an organizer need not attend.
   */
  const [initialRoster] = useState<RosterEntry[]>(() =>
    !meeting && user ? [{ userId: user.id, fullName: user.fullName, email: user.email, role: 'Chair' }] : [],
  )
  const [roster, setRoster] = useState(initialRoster)
  const [rosterRowErrors, setRosterRowErrors] = useState<Record<string, string>>({})
  const formRef = useRef<HTMLFormElement>(null)
  const submitted = useRef(false)
  const messageRef = useRef<HTMLParagraphElement>(null)

  const dirty = !sameValues(values, initial) || JSON.stringify(roster) !== JSON.stringify(initialRoster)
  // What a save would send, as the server compares it: a trailing space alone changes nothing.
  const unchanged = !!meeting && JSON.stringify(toRequest(values)) === JSON.stringify(toRequest(initial))

  // The form's own message sits at its end, which may be below the fold: bring it into view.
  useEffect(() => {
    if (formError || formNotice) messageRef.current?.scrollIntoView({ block: 'nearest' })
  }, [formError, formNotice])

  // Closing the tab or reloading with unsaved input asks first. In-app links are not covered: the
  // app uses <BrowserRouter>, and route blocking needs a data router.
  useBeforeUnload(
    useCallback(
      (event: BeforeUnloadEvent) => {
        if (dirty && !submitted.current) event.preventDefault()
      },
      [dirty],
    ),
  )

  /** Several fields at once (a quick length sets the end and the end's day together). */
  function setMany(patch: Partial<Values>) {
    const next = { ...values, ...patch }
    setValues(next)
    setFormNotice(null)
    setFieldErrors((errors) => {
      const rest: FieldErrors = { ...errors }
      for (const key of Object.keys(patch) as (keyof Values)[]) {
        const field: Field =
          key === 'start' ? 'plannedStartTime' : key === 'end' || key === 'endDays' ? 'plannedEndTime' : key
        delete rest[field]
      }
      // A start judged in the past is as much about the day as the time: a new day clears that message too.
      if ('date' in patch) delete rest.plannedStartTime
      // The end is judged against the start, so changing a day or either time re-checks it.
      if (['date', 'start', 'end', 'endDays'].some((key) => key in patch)) {
        delete rest.plannedEndTime
        const error = endError(next)
        if (error) rest.plannedEndTime = error
      }
      return rest
    })
  }

  function set<K extends keyof Values>(key: K, value: Values[K]) {
    setMany({ [key]: value } as Partial<Values>)
  }

  // AI-eCabinet's "Nhiều ngày": the times split into a start and an end, each with its own day.
  const [multiDay, setMultiDay] = useState(values.endDays > 0)
  const duration = durationLabel(values)
  function toggleMultiDay() {
    if (multiDay) set('endDays', 0)
    setMultiDay(!multiDay)
  }

  function focusFirstError(errors: FieldErrors) {
    const first = FIELD_ORDER.find((field) => errors[field])
    if (!first) return
    const field = formRef.current?.querySelector<HTMLElement>(`[data-field="${first}"]`)
    field?.querySelector<HTMLElement>(':is(input, textarea, button)')?.focus()
    // Focus brings the field into view, not its message under it, which the pinned footer could cover.
    field?.querySelector('.field-error')?.scrollIntoView({ block: 'nearest' })
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    // The server answers an unchanged edit with a success and does nothing; say so instead (SCRUM-149).
    if (unchanged) {
      setFormNotice(NO_CHANGES)
      return
    }
    const errors = validate(values, needsFutureStart)
    const rosterProblem = meeting ? undefined : rosterError(roster)
    if (rosterProblem) errors.participants = rosterProblem
    setFieldErrors(errors)
    setRosterRowErrors({})
    setFormError(null)
    if (Object.keys(errors).length > 0) {
      focusFirstError(errors)
      return
    }

    setPending(true)
    try {
      const body = toRequest(values)
      const response = await onSubmit(
        meeting ? body : { ...body, participants: roster.map(({ userId, role }) => ({ userId, role })) },
      )
      submitted.current = true
      onSaved(response)
    } catch (err) {
      setPending(false)
      if (onError(err)) return
      if (isApiError(err, 400, 'MSG31') && err.body?.errors) {
        // Every invalid field at once, keyed by the request's own field names.
        const serverErrors = err.body.errors as FieldErrors
        setFieldErrors(serverErrors)
        focusFirstError(serverErrors)
      } else if (isApiError(err, 400, 'MSG277')) {
        // The roster no longer holds: someone picked was deactivated meanwhile, or a rule changed.
        const { rows, whole } = rosterServerErrors(err.body?.errors ?? {}, roster)
        setRosterRowErrors(rows)
        const firstRow = Object.keys(rows)[0]
        const serverErrors: FieldErrors = { participants: whole ?? (firstRow ? undefined : err.body?.message) }
        setFieldErrors(serverErrors)
        if (!firstRow) focusFirstError(serverErrors)
        // Bring the first refused person into view, on their role.
        else
          requestAnimationFrame(() =>
            formRef.current?.querySelector<HTMLElement>('.roster-row-invalid .select-trigger')?.focus(),
          )
      } else {
        setFormError(errorMessage(err))
      }
    }
  }

  function cancel() {
    if (pending) return
    if (dirty) setConfirmDiscard(true)
    else onClose()
  }

  // Folded until asked for, unless there is a description already or an error to show on it.

  const errorOf = (field: Field, hint?: string) =>
    fieldErrors[field] ? (
      <small className="field-error">{fieldErrors[field]}</small>
    ) : (
      hint && <small className="field-hint">{hint}</small>
    )

  return (
    <Dialog
      title={title}
      size="xl"
      onClose={cancel}
      footer={
        <>
          {!meeting && (
            <p className="dialog-foot-note">Tạo xong, thêm nội dung và tài liệu ở trang chi tiết rồi gửi duyệt.</p>
          )}
          <button type="button" className="btn btn-outline" onClick={cancel} disabled={pending}>
            Huỷ
          </button>
          <button type="submit" form={FORM_ID} className="btn btn-primary" disabled={pending}>
            <Icon name={meeting ? 'check' : 'plus'} size={16} />
            {pending ? pendingLabel : submitLabel}
          </button>
        </>
      }
    >
      <form id={FORM_ID} ref={formRef} className="meeting-form" onSubmit={handleSubmit} noValidate>
        {reschedule && (
          <p className="alert alert-info">
            Cuộc họp đã công bố: chỉ dời được thời gian, địa điểm và link họp; các mục khác không đổi được. Lưu xong, mọi
            người được mời sẽ nhận thông báo lịch mới.
          </p>
        )}
        {notice}

        <div className="meeting-form-cols">
          <div className="meeting-form-main">
            <label className="field" data-field="title">
              <span className="field-label-row">
                <span className="field-required">Tên cuộc họp</span>
                <small className="field-counter">
                  {values.title.length}/{TITLE_MAX}
                </small>
              </span>
              <input
                name="title"
                value={values.title}
                onChange={(e) => set('title', e.target.value)}
                maxLength={TITLE_MAX}
                placeholder="Ví dụ: Giao ban tuần 40"
                aria-invalid={!!fieldErrors.title}
                disabled={reschedule}
              />
              {errorOf('title')}
            </label>

            <label className="field" data-field="description">
                <span>Mô tả</span>
                <textarea
                  name="description"
                  rows={3}
                  value={values.description}
                  onChange={(e) => set('description', e.target.value)}
                  maxLength={DESCRIPTION_MAX}
                  placeholder={reschedule ? undefined : 'Mục đích, nội dung chính dự kiến bàn…'}
                  aria-invalid={!!fieldErrors.description}
                  disabled={reschedule}
                />
                <span className="field-foot">
                  {fieldErrors.description ? (
                    <small className="field-error">{fieldErrors.description}</small>
                  ) : (
                    <span />
                  )}
                  <small className="field-counter">
                    {values.description.length.toLocaleString('vi-VN')}/{DESCRIPTION_MAX.toLocaleString('vi-VN')}
                  </small>
                </span>
              </label>

            <fieldset className="field form-time" aria-labelledby="meeting-form-time">
              <span id="meeting-form-time" className="field-required">
                Thời gian
              </span>
              {multiDay ? (
                <div className="form-time-days">
                  <label htmlFor="meeting-date" className="form-time-label">
                    Bắt đầu
                  </label>
                  <div className="field" data-field="date">
                    <DateField
                      id="meeting-date"
                      name="date"
                      value={values.date}
                      onChange={(v) => set('date', v)}
                      invalid={!!fieldErrors.date}
                    />
                  </div>
                  <div className="field" data-field="plannedStartTime">
                    <label htmlFor="meeting-start" className="visually-hidden">
                      Giờ bắt đầu
                    </label>
                    <TimeField
                      id="meeting-start"
                      name="start"
                      value={values.start}
                      onChange={(v) => set('start', v)}
                      invalid={!!fieldErrors.plannedStartTime}
                    />
                  </div>
                  <label htmlFor="meeting-end-date" className="form-time-label">
                    Kết thúc
                  </label>
                  <div className="field">
                    <DateField
                      id="meeting-end-date"
                      name="endDate"
                      value={values.date ? addDays(values.date, values.endDays) : ''}
                      onChange={(v) => set('endDays', v && values.date ? daysBetween(values.date, v) : 0)}
                      invalid={!!fieldErrors.plannedEndTime}
                    />
                  </div>
                  <div className="field" data-field="plannedEndTime">
                    <label htmlFor="meeting-end" className="visually-hidden">
                      Giờ kết thúc
                    </label>
                    <TimeField
                      id="meeting-end"
                      name="end"
                      value={values.end}
                      onChange={(v) => set('end', v)}
                      invalid={!!fieldErrors.plannedEndTime}
                    />
                  </div>
                </div>
              ) : (
              <div className="form-time-row">
                <div className="field" data-field="date">
                  <label htmlFor="meeting-date" className="visually-hidden">
                    Ngày họp
                  </label>
                  <DateField
                    id="meeting-date"
                    name="date"
                    value={values.date}
                    onChange={(v) => set('date', v)}
                    invalid={!!fieldErrors.date}
                  />
                </div>
                <div className="field" data-field="plannedStartTime">
                  <label htmlFor="meeting-start" className="visually-hidden">
                    Bắt đầu
                  </label>
                  <TimeField
                    id="meeting-start"
                    name="start"
                    value={values.start}
                    onChange={(v) => set('start', v)}
                    invalid={!!fieldErrors.plannedStartTime}
                  />
                </div>
                <span className="form-time-dash" aria-hidden="true">
                  –
                </span>
                <div className="field" data-field="plannedEndTime">
                  <label htmlFor="meeting-end" className="visually-hidden">
                    Kết thúc
                  </label>
                  <TimeField
                    id="meeting-end"
                    name="end"
                    value={values.end}
                    from={values.start || undefined}
                    onChange={(v) => set('end', v)}
                    invalid={!!fieldErrors.plannedEndTime}
                  />
                </div>
              </div>
              )}
              <div className="form-lengths" role="group" aria-label="Thời lượng">
                {LENGTHS.map((length) => (
                  <BlockedButton
                    key={length.minutes}
                    className="chip-toggle"
                    aria-pressed={!multiDay && lengthOf(values) === length.minutes}
                    blocked={!values.start && 'Chọn giờ bắt đầu trước'}
                    onClick={() => {
                      setMany({ end: addMinutes(values.start, length.minutes), endDays: 0 })
                      setMultiDay(false)
                    }}
                  >
                    {length.label}
                  </BlockedButton>
                ))}
                <button
                  type="button"
                  className="chip-toggle"
                  aria-pressed={multiDay}
                  onClick={toggleMultiDay}
                >
                  Nhiều ngày
                </button>
                {multiDay && duration && <span className="form-length-note">{duration}</span>}
              </div>
              {errorOf('date') ??
                errorOf(
                  'plannedStartTime',
                  needsFutureStart
                    ? undefined
                    : pastStart(values) === 'past'
                      ? 'Giờ bắt đầu đã qua. Quá 24 giờ mà chưa họp, cuộc họp sẽ bị tự huỷ.'
                      : pastStart(values) === 'overdue'
                        ? OVERDUE_MESSAGE
                        : undefined,
                )}
              {errorOf('plannedEndTime')}
            </fieldset>

            {!meeting && (
              <RosterField
                  value={roster}
                  me={user?.id}
                  onChange={(next) => {
                    setRoster(next)
                    setRosterRowErrors({})
                    setFieldErrors((errors) => {
                      const rest = { ...errors }
                      delete rest.participants
                      return rest
                    })
                  }}
                  error={fieldErrors.participants}
                  rowErrors={rosterRowErrors}
                />
            )}
          </div>

          {/* AI-eCabinet's grey side panel: how the meeting is held and how sensitive it is. */}
          <div className="meeting-form-side">
            <div className="field" data-field="mode">
              <span>Hình thức họp</span>
              <SegmentedControl
                value={values.mode}
                options={MODE_OPTIONS}
                onChange={(v) => set('mode', v)}
                label="Hình thức họp"
                disabled={reschedule}
              />
              {errorOf('mode', MODE_HINT[values.mode])}
            </div>

            {/* The place and the link follow the mode: in person needs a room, online a link, hybrid both. */}
            {values.mode !== 'Online' && (
              <label className="field" data-field="location">
                <span>{values.mode === 'Hybrid' ? 'Địa điểm họp trực tiếp' : 'Địa điểm'}</span>
                <input
                  name="location"
                  value={values.location}
                  onChange={(e) => set('location', e.target.value)}
                  maxLength={LOCATION_MAX}
                  placeholder="Ví dụ: Phòng họp A — Tầng 4"
                  aria-invalid={!!fieldErrors.location}
                />
                {errorOf('location')}
              </label>
            )}

            {values.mode !== 'InPerson' && (
              <label className="field" data-field="onlineLink">
                <span>Link họp trực tuyến</span>
                <input
                  name="onlineLink"
                  value={values.onlineLink}
                  onChange={(e) => set('onlineLink', e.target.value)}
                  placeholder="Để trống: phòng họp TrustCabinet"
                  aria-invalid={!!fieldErrors.onlineLink}
                />
                {errorOf('onlineLink')}
              </label>
            )}

            {/* One row per level with what it changes, so nobody has to guess what "Nội bộ" changes. */}
            <fieldset className="field level-choices" data-field="sensitivity">
              <legend className="field-required">Mức độ mật</legend>
              {SENSITIVITY_OPTIONS.map((o) => (
                <label key={o.value} className="level-choice">
                  <input
                    type="radio"
                    name="sensitivity"
                    value={o.value}
                    checked={values.sensitivity === o.value}
                    onChange={() => set('sensitivity', o.value)}
                    disabled={reschedule}
                  />
                  <span className="level-choice-text">
                    <b>{o.label}</b>
                    <small>{SENSITIVITY_HINT[o.value]}</small>
                  </span>
                </label>
              ))}
              {errorOf('sensitivity')}
            </fieldset>
          </div>
        </div>

        {formError && (
          <p ref={messageRef} className="alert alert-error" role="alert">
            {formError}
          </p>
        )}
        {formNotice && (
          <p ref={messageRef} className="alert alert-info" role="status">
            {formNotice}
          </p>
        )}
      </form>

      {confirmDiscard && (
        <ConfirmDialog
          title={meeting ? 'Bỏ thay đổi chưa lưu?' : 'Bỏ cuộc họp đang soạn?'}
          tone="danger"
          confirmLabel={meeting ? 'Bỏ thay đổi' : 'Bỏ cuộc họp'}
          cancelLabel={meeting ? 'Tiếp tục sửa' : 'Tiếp tục soạn'}
          pendingLabel="Đang đóng…"
          onConfirm={async () => onClose()}
          onClose={() => setConfirmDiscard(false)}
        >
          Những gì bạn vừa nhập sẽ không được lưu.
        </ConfirmDialog>
      )}
    </Dialog>
  )
}

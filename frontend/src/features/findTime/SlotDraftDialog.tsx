import { useState, type FormEvent } from 'react'
import { createDraftFromSlot } from '../../api/meetingSlots'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Dialog } from '../../components/Dialog'
import { Icon } from '../../components/Icon'
import { SegmentedControl } from '../../components/SegmentedControl'
import { Select } from '../../components/Select'
import { errorMessage, isApiError } from '../../lib/errors'
import {
  MEETING_MODES,
  MEETING_MODE_LABEL,
  SENSITIVITIES,
  SENSITIVITY_LABEL,
  type MeetingMode,
  type MeetingMutationResponse,
  type Sensitivity,
} from '../../types/meeting'
import type { Slot } from '../../types/meetingSlots'
import { MEETING_ROLES, MEETING_ROLE_LABEL, type MeetingRole } from '../../types/participant'
import { Person } from '../participants/Person'
import type { Invitee } from './InviteePicker'
import { clockOf, dayLabel } from './slotRules'

/** The backend's limits (MeetingRules), as in MeetingForm. */
const TITLE_MAX = 300
const LOCATION_MAX = 300
const ONLINE_LINK_MAX = 1000
const DESCRIPTION_MAX = 4000

const MODE_OPTIONS = MEETING_MODES.map((value) => ({ value, label: MEETING_MODE_LABEL[value] }))
const SENSITIVITY_OPTIONS = SENSITIVITIES.map((value) => ({ value, label: SENSITIVITY_LABEL[value] }))
const FORM_ID = 'slot-draft-form'
const ROLE_OPTIONS = MEETING_ROLES.map((value) => ({ value, label: MEETING_ROLE_LABEL[value] }))

type Field = 'title' | 'location' | 'onlineLink' | 'description' | 'plannedStartTime' | 'userIds' | 'roles'

/** Who does what at first: the first person searched chairs, the finder takes the minutes, as UC-81b first had it. */
function firstRoles(invitees: Invitee[], me: Invitee): Record<string, MeetingRole> {
  return Object.fromEntries([
    ...invitees.map((p, i): [string, MeetingRole] => [p.id, i === 0 ? 'Chair' : 'Member']),
    [me.id, 'Secretary'],
  ])
}

/**
 * UC-81b — a Draft meeting from a found slot. The time is the slot's and does not change here. Each person, the finder
 * included, gets a role from a list, as in the meeting form (RosterField): exactly one Chair, as many Secretaries as
 * wanted (Hải 29/11/2026: arrows only moved who chairs, and the finder was always the one Secretary). It starts as UC-81b
 * had it: the first person searched chairs, the finder is Secretary.
 * The server rechecks the slot against the same shared data as the search (BR-148): someone who became busy since
 * answers 409 MSG446 and the page searches again.
 */
export function SlotDraftDialog({
  slot,
  day,
  invitees,
  me,
  includeMe,
  bufferMinutes,
  onClose,
  onCreated,
  onTaken,
}: {
  slot: Slot
  day: string
  /** In the order searched; the first one chairs unless another is picked. */
  invitees: Invitee[]
  me: Invitee
  includeMe: boolean
  bufferMinutes: number
  onClose: () => void
  onCreated: (response: MeetingMutationResponse) => void
  /** 409 MSG446, with the server's sentence. */
  onTaken: (message: string) => void
}) {
  const [roles, setRoles] = useState(() => firstRoles(invitees, me))
  /** "X chuyển thành Thành viên.", after making someone else Chair; gone with the next change. */
  const [demoted, setDemoted] = useState<string | null>(null)
  const [title, setTitle] = useState('')
  const [mode, setMode] = useState<MeetingMode>('InPerson')
  const [sensitivity, setSensitivity] = useState<Sensitivity>('Normal')
  const [location, setLocation] = useState('')
  const [onlineLink, setOnlineLink] = useState('')
  const [description, setDescription] = useState('')
  const [errors, setErrors] = useState<Partial<Record<Field, string>>>({})
  const [rowErrors, setRowErrors] = useState<Record<string, string>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)
  const [confirmDiscard, setConfirmDiscard] = useState(false)

  const people = [...invitees, me]
  const initial = firstRoles(invitees, me)
  const dirty =
    !!title.trim() ||
    !!location.trim() ||
    !!onlineLink.trim() ||
    !!description.trim() ||
    people.some((p) => roles[p.id] !== initial[p.id])

  // As RosterField: one Chair, so making someone Chair hands the previous one "Thành viên", and a line says so.
  function setRole(id: string, role: MeetingRole) {
    const previous = role === 'Chair' ? people.find((p) => p.id !== id && roles[p.id] === 'Chair') : undefined
    setDemoted(previous ? `${previous.id === me.id ? 'Bạn' : previous.fullName} chuyển thành Thành viên.` : null)
    setRoles((current) => ({ ...current, ...(previous ? { [previous.id]: 'Member' as const } : {}), [id]: role }))
    setRowErrors({})
    setErrors((current) => ({ ...current, roles: undefined }))
  }

  function cancel() {
    if (pending) return
    if (dirty) setConfirmDiscard(true)
    else onClose()
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    const local: Partial<Record<Field, string>> = {}
    if (!title.trim()) local.title = 'Tên cuộc họp không được để trống.'
    if (people.filter((p) => roles[p.id] === 'Chair').length !== 1) local.roles = 'Chọn một Chủ toạ.'
    setErrors(local)
    setFormError(null)
    if (Object.keys(local).length > 0) return

    // The acceptance the search showed: whoever was busy or unknown then may still be (BR-148, plan P2).
    const accepted = [...slot.busyUserIds, ...slot.unknownUserIds]
    setPending(true)
    try {
      const response = await createDraftFromSlot({
        title: title.trim(),
        plannedStartTime: slot.start,
        plannedEndTime: slot.end,
        mode,
        location: mode === 'Online' ? '' : location.trim(),
        onlineLink: mode === 'InPerson' ? null : onlineLink.trim() || null,
        sensitivity,
        description,
        userIds: invitees.map((p) => p.id),
        roles,
        includeMe,
        bufferMinutes,
        acceptedBusyUserIds: accepted,
      })
      onCreated(response)
    } catch (err) {
      setPending(false)
      if (isApiError(err, 409, 'MSG446')) {
        onTaken(errorMessage(err))
        return
      }
      if (isApiError(err, 400, 'MSG31') || isApiError(err, 400, 'MSG277')) {
        const next: Partial<Record<Field, string>> = {}
        const rows: Record<string, string> = {}
        let other: string | null = null
        for (const [key, message] of Object.entries(err.body?.errors ?? {})) {
          const row = /^userIds\[(\d+)\]$/.exec(key)
          if (row && invitees[Number(row[1])]) rows[invitees[Number(row[1])].id] = message
          else if (key === 'title' || key === 'location' || key === 'onlineLink' || key === 'description')
            next[key] = message
          else if (key === 'userIds' || key === 'roles') next[key] = message
          // The slot's own time (passed since the search) has no field here: say it in the form's message.
          else other = message
        }
        setErrors(next)
        setRowErrors(rows)
        setFormError(other ?? (Object.keys(next).length || Object.keys(rows).length ? null : errorMessage(err)))
        return
      }
      setFormError(errorMessage(err))
    }
  }

  const error = (field: Field) => errors[field] && <small className="field-error">{errors[field]}</small>

  return (
    <Dialog
      title="Tạo cuộc họp nháp"
      size="xl"
      onClose={cancel}
      footer={
        <>
          <p className="dialog-foot-note">Cuộc họp ở trạng thái Nháp và đi luồng duyệt bình thường.</p>
          <button type="button" className="btn btn-outline" onClick={cancel} disabled={pending}>
            Huỷ
          </button>
          <button type="submit" form={FORM_ID} className="btn btn-primary" disabled={pending}>
            <Icon name="plus" size={16} />
            {pending ? 'Đang tạo…' : 'Tạo nháp'}
          </button>
        </>
      }
    >
      <form id={FORM_ID} className="meeting-form" onSubmit={submit} noValidate>
        <p className="find-locked">
          <Icon name="lock" size={16} />
          <b>
            {dayLabel(day)}/{day.slice(0, 4)}, {clockOf(slot.start)} – {clockOf(slot.end)}
          </b>
          <span className="find-locked-note">Giờ theo khung đã chọn</span>
        </p>

        <div className="meeting-form-cols">
          <div className="meeting-form-main">
            <label className="field" data-field="title">
              <span className="field-label-row">
                <span className="field-required">Tên cuộc họp</span>
                <small className="field-counter">
                  {title.length}/{TITLE_MAX}
                </small>
              </span>
              <input
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                maxLength={TITLE_MAX}
                placeholder="Ví dụ: Giao ban tuần 40"
                aria-invalid={!!errors.title}
                autoFocus
              />
              {error('title')}
            </label>

            <label className="field" data-field="description">
              <span>Mô tả</span>
              <textarea
                rows={3}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                maxLength={DESCRIPTION_MAX}
                placeholder="Mục đích, nội dung chính dự kiến bàn…"
                aria-invalid={!!errors.description}
              />
              {error('description')}
            </label>

            <div className="field" data-field="userIds">
              <span>Thành phần tham dự</span>
              <ul className="roster-list find-roster" aria-label="Thành phần tham dự">
                {people.map((person) => (
                  <li key={person.id} className={rowErrors[person.id] ? 'roster-row roster-row-invalid' : 'roster-row'}>
                    <div className="roster-row-main">
                      <Person
                        name={person.id === me.id ? `${person.fullName} (Tôi)` : person.fullName}
                        email={person.email}
                      />
                      {rowErrors[person.id] && <small className="field-error">{rowErrors[person.id]}</small>}
                    </div>
                    <div className="roster-role">
                      <Select
                        value={roles[person.id]}
                        options={ROLE_OPTIONS}
                        onChange={(role) => setRole(person.id, role)}
                        label={`Vai trò của ${person.fullName}`}
                      />
                    </div>
                  </li>
                ))}
              </ul>
              {errors.roles || errors.userIds ? (
                <small className="field-error">{errors.roles ?? errors.userIds}</small>
              ) : demoted ? (
                <small className="field-hint" role="status">
                  {demoted}
                </small>
              ) : null}
            </div>
          </div>

          <div className="meeting-form-side">
            <div className="field" data-field="mode">
              <span>Hình thức họp</span>
              <SegmentedControl value={mode} options={MODE_OPTIONS} onChange={setMode} label="Hình thức họp" />
            </div>
            {mode !== 'Online' && (
              <label className="field" data-field="location">
                <span>{mode === 'Hybrid' ? 'Địa điểm họp trực tiếp' : 'Địa điểm'}</span>
                <input
                  value={location}
                  onChange={(e) => setLocation(e.target.value)}
                  maxLength={LOCATION_MAX}
                  placeholder="Ví dụ: Phòng họp A — Tầng 4"
                  aria-invalid={!!errors.location}
                />
                {error('location')}
              </label>
            )}
            {mode !== 'InPerson' && (
              <label className="field" data-field="onlineLink">
                <span>Link họp trực tuyến</span>
                <input
                  value={onlineLink}
                  onChange={(e) => setOnlineLink(e.target.value)}
                  maxLength={ONLINE_LINK_MAX}
                  placeholder="Để trống: phòng họp TrustCabinet"
                  aria-invalid={!!errors.onlineLink}
                />
                {error('onlineLink')}
              </label>
            )}
            <div className="field" data-field="sensitivity">
              <span className="field-required">Mức độ mật</span>
              <SegmentedControl
                value={sensitivity}
                options={SENSITIVITY_OPTIONS}
                onChange={setSensitivity}
                label="Mức độ mật"
              />
            </div>
          </div>
        </div>

        {formError && (
          <p className="alert alert-error" role="alert">
            {formError}
          </p>
        )}
      </form>

      {confirmDiscard && (
        <ConfirmDialog
          title="Bỏ cuộc họp đang soạn?"
          tone="danger"
          confirmLabel="Bỏ cuộc họp"
          cancelLabel="Tiếp tục soạn"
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

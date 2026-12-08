import type { ReactNode } from 'react'
import { SENSITIVITIES, SENSITIVITY_LABEL, type Sensitivity } from '../../types/meeting'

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

type Props = {
  value: Sensitivity
  onChange: (value: Sensitivity) => void
  /** Radio group name; give each form on a page its own. */
  name?: string
  disabled?: boolean
  error?: ReactNode
}

/**
 * Mức độ mật as one row per level with what it changes, so nobody has to guess what "Nội bộ" changes.
 * Shared by the meeting form and the draft from Tìm lịch họp, so both pick a level the same way.
 */
export function SensitivityChoices({ value, onChange, name = 'sensitivity', disabled, error }: Props) {
  return (
    <fieldset className="field level-choices" data-field="sensitivity">
      <legend className="field-required">Mức độ mật</legend>
      {SENSITIVITIES.map((level) => (
        <label key={level} className="level-choice">
          <input
            type="radio"
            name={name}
            value={level}
            checked={value === level}
            onChange={() => onChange(level)}
            disabled={disabled}
          />
          <span className="level-choice-text">
            <b>{SENSITIVITY_LABEL[level]}</b>
            <small>{SENSITIVITY_HINT[level]}</small>
          </span>
        </label>
      ))}
      {error}
    </fieldset>
  )
}

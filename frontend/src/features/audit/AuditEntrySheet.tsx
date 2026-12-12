import { Fragment, useState } from 'react'
import { Dialog } from '../../components/Dialog'
import { Icon } from '../../components/Icon'
import { avatarColors, initials } from '../../lib/avatar'
import type { AuditActor, AuditLogItem } from '../../types/auditLog'
import { AiInputSheet } from './AiInputSheet'
import { detailLabel, detailValue } from './detailLabels'
import { objectTypeLabel } from './objectTypes'

/** UC-12: an account, a Guest by the invitation's name, or the system. */
export function ActorCell({ actor }: { actor: AuditActor }) {
  if (actor.kind === 'system') {
    return (
      <span className="person">
        <span className="avatar audit-system" aria-hidden="true">
          <Icon name="settings" size={16} />
        </span>
        <span className="person-name">Hệ thống</span>
      </span>
    )
  }
  const name = actor.name ?? 'Không rõ'
  const { bg, fg } = avatarColors(name)
  return (
    <span className="person">
      <span className="avatar" style={{ backgroundColor: bg, color: fg }} aria-hidden="true">
        {initials(name)}
      </span>
      <span>
        <span className="person-name">
          {name}
          {actor.kind === 'guest' && <span className="person-self">Khách</span>}
        </span>
        {/* On a phone the email wraps before an "@" or a "." rather than mid-word. */}
        {actor.email && (
          <span className="cell-sub">
            {actor.email.split(/(?=[@.])/).map((part, i) => (
              <Fragment key={i}>
                {i > 0 && <wbr />}
                {part}
              </Fragment>
            ))}
          </span>
        )}
      </span>
    </span>
  )
}

/** Evidence: entries of one minute are told apart by the second. */
const withSeconds = new Intl.DateTimeFormat('vi-VN', {
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
})

/**
 * UC-12 AF-2: one entry, read-only, beside the list. `details` is shown key by key exactly as recorded —
 * its field names differ between event types, so none is singled out.
 */
export function AuditEntrySheet({ item, onClose }: { item: AuditLogItem; onClose: () => void }) {
  const details =
    item.details && typeof item.details === 'object' && !Array.isArray(item.details)
      ? Object.entries(item.details as Record<string, unknown>)
      : item.details == null
        ? []
        : [['', item.details] as [string, unknown]]
  // Lộc 12/12/2026: a "Tạo dự thảo AI" entry opens what the AI was given for that draft (ADR-0109). Nothing of a Mật
  // meeting is shown in the log, so it has no button.
  const hasAiInput = item.action === 'summary.requested' && !item.objectSecret
  const [showingInput, setShowingInput] = useState(false)

  return (
    <Dialog
      title={item.actionLabel}
      description={withSeconds.format(new Date(item.occurredAt)).replace(', ', ' ')}
      onClose={onClose}
      size="sheet"
      actions={
        hasAiInput && (
          <button
            type="button"
            id="audit-ai-input"
            className="icon-button audit-ai-input"
            aria-label="Hồ sơ đầu vào AI"
            data-tooltip="Hồ sơ đầu vào AI"
            onClick={() => setShowingInput(true)}
          >
            <Icon name="sparkles" size={18} />
          </button>
        )
      }
    >
      <dl className="audit-facts">
        <div>
          <dt>Người thực hiện</dt>
          <dd>
            <ActorCell actor={item.actor} />
          </dd>
        </div>
        <div>
          <dt>Mã sự kiện</dt>
          <dd>
            <code className="audit-code">{item.action}</code>
          </dd>
        </div>
        <div>
          <dt>Đối tượng</dt>
          <dd>
            {objectTypeLabel(item.objectType)}
            {item.objectSecret ? ' · Họp Mật' : item.objectName && ` · ${item.objectName}`}
            {item.objectId && <code className="audit-code">{item.objectId}</code>}
          </dd>
        </div>
        <div>
          <dt>Địa chỉ IP</dt>
          <dd>{item.ipAddress || <span className="audit-none">Không có</span>}</dd>
        </div>
      </dl>

      <h3 className="audit-details-title">Chi tiết</h3>
      {details.length === 0 ? (
        <p className="audit-none">Không có chi tiết.</p>
      ) : (
        <dl className="audit-facts audit-details">
          {details.map(([key, value]) => (
            <div key={key}>
              <dt>{detailLabel(key)}</dt>
              <dd>
                <DetailValue field={key} value={value} />
              </dd>
            </div>
          ))}
        </dl>
      )}
      {showingInput && <AiInputSheet entryId={item.id} onClose={() => setShowingInput(false)} />}
    </Dialog>
  )
}

function DetailValue({ field, value }: { field: string; value: unknown }) {
  if (value === null || value === undefined || value === '') return <span className="audit-none">Chưa có</span>
  if (typeof value === 'object') return <pre className="audit-json">{JSON.stringify(value, null, 2)}</pre>
  if (typeof value === 'string' || typeof value === 'number' || typeof value === 'boolean')
    return <span className="audit-value">{detailValue(field, value)}</span>
  return <span className="audit-value">{String(value)}</span>
}

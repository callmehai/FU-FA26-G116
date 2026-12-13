import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { getAuditAiInput } from '../../api/auditLog'
import { Dialog } from '../../components/Dialog'
import { Icon } from '../../components/Icon'
import { useToast } from '../../components/toastContext'
import { errorMessage } from '../../lib/errors'
import { formatClock, formatDateTime } from '../../lib/format'
import type { SummaryCall, SummaryInputFacts, SummaryInputState, SummaryInputStatus } from '../../types/summary'

type Load = { kind: 'loading' } | { kind: 'error'; message: string } | { kind: 'ready'; data: SummaryInputState }

/** Why an entry has no input to show, in one line. */
const NONE: Record<Exclude<SummaryInputStatus, 'ready'>, string> = {
  pending: 'AI đang viết dự thảo của lần tạo này. Mở lại khi viết xong.',
  failed: 'Lần tạo này không thành công nên không có hồ sơ đầu vào.',
  replaced: 'Dự thảo của lần tạo này đã được thay bằng một lần tạo sau. Mở dòng “Tạo dự thảo AI” mới hơn để xem.',
  secret: 'Cuộc họp Mật: nhật ký không hiện hồ sơ đầu vào AI.',
  'not-kept': 'Lần tạo này không lưu hồ sơ đầu vào.',
}

/**
 * "Hồ sơ đầu vào AI" (ADR-0109; Hải 12/12/2026: a teacher asked how the AI reached its text; Lộc 12/12/2026: read from the
 * audit log, not the minutes tab): what the system handed the AI for the draft one "Tạo dự thảo AI" entry asked for — the
 * records it drew on, the rules every call carried, and each call with its prompt and its answer word for word.
 */
export function AiInputSheet({ entryId, onClose }: { entryId: string; onClose: () => void }) {
  const [state, setState] = useState<Load>({ kind: 'loading' })

  const load = useCallback(async () => {
    try {
      setState({ kind: 'ready', data: await getAuditAiInput(entryId) })
    } catch (error) {
      setState({ kind: 'error', message: errorMessage(error) })
    }
  }, [entryId])

  useEffect(() => {
    void Promise.resolve().then(load)
  }, [load])

  const data = state.kind === 'ready' ? state.data : null
  const input = data?.input ?? null
  const total = input ? input.calls.reduce((ms, c) => ms + c.milliseconds, 0) : 0

  return (
    <Dialog
      size="sheet"
      title="Hồ sơ đầu vào AI"
      description={
        input && data?.generatedAt
          ? `Dự thảo lúc ${formatDateTime(data.generatedAt)} · ${data.model} · ${input.calls.length} lần gọi, ${duration(total)}`
          : 'Dữ liệu hệ thống đưa cho AI khi viết dự thảo của lần tạo này.'
      }
      onClose={onClose}
    >
      {state.kind === 'loading' && <div className="skeleton ai-input-skeleton" aria-busy="true" />}
      {state.kind === 'error' && (
        <div className="alert alert-error" role="alert">
          <p>{state.message}</p>
          <button type="button" className="btn btn-outline btn-sm" onClick={() => void load()}>
            <Icon name="refresh" size={16} />
            Thử lại
          </button>
        </div>
      )}
      {data && data.state !== 'ready' && <p className="field-hint ai-input-none">{NONE[data.state]}</p>}
      {input && (
        <div className="ai-input">
          <section aria-labelledby="ai-input-facts">
            <h3 id="ai-input-facts" className="ai-input-heading">
              Hồ sơ đã dùng
            </h3>
            <Facts facts={input.facts} />
          </section>

          <section aria-labelledby="ai-input-calls">
            <h3 id="ai-input-calls" className="ai-input-heading">
              Lời nhắc gửi AI
            </h3>
            <ol className="ai-input-calls">
              <li>
                <details className="ai-call">
                  <summary>
                    <span className="ai-call-no" aria-hidden="true">
                      <Icon name="settings" size={12} />
                    </span>
                    <span className="ai-call-step">Quy tắc chung</span>
                    <span className="ai-call-meta">gửi kèm mọi lần gọi</span>
                    <Icon name="chevronDown" size={16} />
                  </summary>
                  <TextBlock label="Lời nhắc hệ thống" text={input.rules} />
                </details>
              </li>
              {input.calls.map((call, i) => (
                <li key={i}>
                  <Call call={call} no={i + 1} />
                </li>
              ))}
            </ol>
          </section>
        </div>
      )}
    </Dialog>
  )
}

/** The records as rows: what each source gave the AI, and which never reached it. */
function Facts({ facts }: { facts: SummaryInputFacts }) {
  const span = facts.from && facts.to ? ` · ${formatClock(facts.from)}–${formatClock(facts.to)}` : ''
  return (
    <table className="ai-input-facts">
      <tbody>
        <Row label="Cuộc họp">{facts.title}</Row>
        <Row label="Chương trình">
          {facts.agendaItems === 0
            ? 'Không có, AI tự chia theo vấn đề'
            : `${facts.agendaItems} nội dung${facts.agendaConclusions > 0 ? ` · ${facts.agendaConclusions} kết luận của chủ trì` : ''}`}
        </Row>
        <Row label="Lời thoại">
          <span>
            {facts.lines} câu{span}
          </span>
          {facts.speakers.length > 0 && (
            <span className="chip-row ai-input-speakers">
              {facts.speakers.map((s) => (
                <span key={s} className="badge badge-slate">
                  {s}
                </span>
              ))}
            </span>
          )}
        </Row>
        {facts.handOutLines > 0 && <Row label="Câu giao việc">{facts.handOutLines} câu, đưa riêng cho bước viết mục I và III</Row>}
        <Row label="Tài liệu">
          {facts.documents.length === 0 ? (
            'Không có'
          ) : (
            <>
              <span className="badge badge-outline">Chỉ tên tệp</span>
              <span className="ai-input-list">{facts.documents.join(' · ')}</span>
            </>
          )}
        </Row>
        <Row label="Biểu quyết">
          {facts.votes.length === 0 ? (
            'Không có'
          ) : (
            <>
              <span className="badge badge-emerald">Không qua AI</span>
              <span>Hệ thống tự chép {facts.votes.length} kết quả vào mục III</span>
            </>
          )}
        </Row>
      </tbody>
    </table>
  )
}

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <tr>
      <th scope="row">{label}</th>
      <td>
        <div className="ai-input-cell">{children}</div>
      </td>
    </tr>
  )
}

function Call({ call, no }: { call: SummaryCall; no: number }) {
  return (
    <details className="ai-call">
      <summary>
        <span className="ai-call-no">{no}</span>
        <span className="ai-call-step">{call.step}</span>
        <span className="ai-call-meta">{duration(call.milliseconds)}</span>
        <Icon name="chevronDown" size={16} />
      </summary>
      <TextBlock label="Gửi cho AI" text={call.prompt} />
      <TextBlock label="AI trả lời" text={call.answer} answer />
    </details>
  )
}

function TextBlock({ label, text, answer }: { label: string; text: string; answer?: boolean }) {
  const toast = useToast()
  return (
    <div className={answer ? 'ai-text is-answer' : 'ai-text'}>
      <div className="ai-text-head">
        <span>{label}</span>
        <span className="ai-text-size">{text.length.toLocaleString('vi-VN')} ký tự</span>
        <button
          type="button"
          className="icon-button icon-button-sm"
          aria-label={`Sao chép: ${label}`}
          data-tooltip="Sao chép"
          onClick={() =>
            void navigator.clipboard
              ?.writeText(text)
              .then(() => toast.show('Đã sao chép.', 'success'))
              .catch(() => toast.show('Không sao chép được.', 'error'))
          }
        >
          <Icon name="copy" size={14} />
        </button>
      </div>
      <pre tabIndex={0}>{text}</pre>
    </div>
  )
}

/** "41 giây", "2 phút 5 giây": how long a call took, as a person reads it. */
function duration(ms: number): string {
  const s = Math.max(1, Math.round(ms / 1000))
  if (s < 60) return `${s} giây`
  const m = Math.floor(s / 60)
  return s % 60 === 0 ? `${m} phút` : `${m} phút ${s % 60} giây`
}

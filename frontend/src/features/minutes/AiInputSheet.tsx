import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { getSummaryInput } from '../../api/summary'
import { Dialog } from '../../components/Dialog'
import { Icon } from '../../components/Icon'
import { useToast } from '../../components/toastContext'
import { errorMessage } from '../../lib/errors'
import { formatClock, formatDateTime } from '../../lib/format'
import type { SummaryCall, SummaryInputFacts, SummaryInputState } from '../../types/summary'

type Load = { kind: 'loading' } | { kind: 'error'; message: string } | { kind: 'ready'; data: SummaryInputState }

/**
 * "AI đã dùng gì" (ADR-0109, Hải 12/12/2026: a teacher asked how the AI reached its text): what the system handed the AI
 * to write the draft that stands — the records it drew on, the rules every call carried, and each call with its prompt and
 * its answer word for word — read beside the draft in a sheet. A Secret meeting's text is not offered for copying.
 */
export function AiInputSheet({ meetingId, secret, onClose }: { meetingId: string; secret: boolean; onClose: () => void }) {
  const [state, setState] = useState<Load>({ kind: 'loading' })

  const load = useCallback(async () => {
    try {
      setState({ kind: 'ready', data: await getSummaryInput(meetingId) })
    } catch (error) {
      setState({ kind: 'error', message: errorMessage(error) })
    }
  }, [meetingId])

  useEffect(() => {
    void Promise.resolve().then(load)
  }, [load])

  const data = state.kind === 'ready' ? state.data : null
  const input = data?.input ?? null
  const total = input ? input.calls.reduce((ms, c) => ms + c.milliseconds, 0) : 0

  return (
    <Dialog
      size="sheet"
      title="AI đã dùng gì"
      description={
        input && data?.generatedAt
          ? `Dự thảo lúc ${formatDateTime(data.generatedAt)} · ${data.model} · ${input.calls.length} lần gọi, ${duration(total)}`
          : 'Dữ liệu hệ thống đưa cho AI khi viết dự thảo.'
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
      {state.kind === 'ready' && !input && (
        <p className="field-hint ai-input-none">Dự thảo này được tạo trước khi hệ thống lưu dữ liệu đầu vào. Bấm “Tạo lại” để xem.</p>
      )}
      {input && (
        <div className="ai-input">
          <section aria-labelledby="ai-input-facts">
            <h3 id="ai-input-facts" className="ai-input-heading">
              Hồ sơ đầu vào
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
                  <TextBlock label="Lời nhắc hệ thống" text={input.rules} copy={!secret} />
                </details>
              </li>
              {input.calls.map((call, i) => (
                <li key={i}>
                  <Call call={call} no={i + 1} copy={!secret} />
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

function Call({ call, no, copy }: { call: SummaryCall; no: number; copy: boolean }) {
  return (
    <details className="ai-call">
      <summary>
        <span className="ai-call-no">{no}</span>
        <span className="ai-call-step">{call.step}</span>
        <span className="ai-call-meta">{duration(call.milliseconds)}</span>
        <Icon name="chevronDown" size={16} />
      </summary>
      <TextBlock label="Gửi cho AI" text={call.prompt} copy={copy} />
      <TextBlock label="AI trả lời" text={call.answer} copy={copy} answer />
    </details>
  )
}

function TextBlock({ label, text, copy, answer }: { label: string; text: string; copy: boolean; answer?: boolean }) {
  const toast = useToast()
  return (
    <div className={answer ? 'ai-text is-answer' : 'ai-text'}>
      <div className="ai-text-head">
        <span>{label}</span>
        <span className="ai-text-size">{text.length.toLocaleString('vi-VN')} ký tự</span>
        {copy && (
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
        )}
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

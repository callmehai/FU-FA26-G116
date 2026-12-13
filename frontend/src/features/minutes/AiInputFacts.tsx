import type { ReactNode } from 'react'
import { formatClock } from '../../lib/format'
import type { SummaryInputFacts } from '../../types/summary'

/**
 * "Hồ sơ đã dùng": the records as rows, what each source gave the AI, and which never reached it. Shown to the officers
 * from the Biên bản tab (ADR-0111) and to administrators from the audit log, above the prompts (ADR-0109).
 */
export function AiInputFacts({ facts }: { facts: SummaryInputFacts }) {
  const span = facts.from && facts.to ? ` · ${formatClock(facts.from)}–${formatClock(facts.to)}` : ''
  return (
    <section aria-labelledby="ai-input-facts">
      <h3 id="ai-input-facts" className="ai-input-heading">
        Hồ sơ đã dùng
      </h3>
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
          {facts.handOutLines > 0 && (
            <Row label="Câu giao việc">{facts.handOutLines} câu, đưa riêng cho bước viết mục I và III</Row>
          )}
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
    </section>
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

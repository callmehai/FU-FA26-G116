import { useCallback, useEffect, useState } from 'react'
import { listAiPrompts, resetAiPrompt, updateAiPrompt } from '../../api/aiPrompts'
import { ApiError } from '../../api/client'
import { Badge } from '../../components/Badge'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { InfoTip } from '../../components/InfoTip'
import { PageHeader } from '../../components/PageHeader'
import { useToast } from '../../components/toastContext'
import { errorMessage, isApiError } from '../../lib/errors'
import { formatDateTime } from '../../lib/format'
import { useRefetchOnFocus } from '../../lib/useRefetchOnFocus'
import type { AiPrompt } from '../../types/aiPrompt'
import { useAccessLost } from '../auth/useAccessLost'

/** Mirrors AiPromptCatalog.MaxLength on the backend, which rejects anything longer with MSG493. */
const MAX_LENGTH = 8000
const MSG493_INVALID = 'MSG493'

/**
 * ADR-0115: an administrator reads and rewords the instructions the AI minutes draft gives the model. Each one saves
 * on its own; "Khôi phục mặc định" drops the reworded text so the built-in one, and any later improvement to it,
 * applies again. The draft already running keeps the text it started with.
 */
export function AiPromptsPage() {
  const toast = useToast()
  const handleAccessLost = useAccessLost()

  const [prompts, setPrompts] = useState<AiPrompt[] | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [drafts, setDrafts] = useState<Record<string, string>>({})
  const [errors, setErrors] = useState<Record<string, string | undefined>>({})
  const [saving, setSaving] = useState<string | null>(null)
  const [resetTarget, setResetTarget] = useState<AiPrompt | null>(null)

  const load = useCallback(async () => {
    try {
      const { items } = await listAiPrompts()
      setPrompts(items)
      setLoadError(null)
    } catch (error) {
      if (!handleAccessLost(error)) setLoadError(errorMessage(error))
    }
  }, [handleAccessLost])

  useEffect(() => {
    void Promise.resolve().then(load)
  }, [load])
  // Another administrator's change shows on coming back to the tab, but never over text being edited or saved.
  useRefetchOnFocus(() => void load(), {
    enabled: Object.keys(drafts).length === 0 && saving === null && !resetTarget,
  })

  function replace(next: AiPrompt) {
    setPrompts((all) => all?.map((prompt) => (prompt.key === next.key ? next : prompt)) ?? all)
    discard(next.key)
  }

  function edit(prompt: AiPrompt, text: string) {
    setDrafts((all) => {
      const rest = { ...all }
      if (text === prompt.text) delete rest[prompt.key]
      else rest[prompt.key] = text
      return rest
    })
    setErrors((all) => ({ ...all, [prompt.key]: undefined }))
  }

  function discard(key: string) {
    setDrafts((all) => {
      const rest = { ...all }
      delete rest[key]
      return rest
    })
    setErrors((all) => ({ ...all, [key]: undefined }))
  }

  async function save(prompt: AiPrompt) {
    const text = drafts[prompt.key]
    if (text === undefined) return
    setSaving(prompt.key)
    try {
      const response = await updateAiPrompt(prompt.key, text)
      replace(response.prompt)
      toast.show(response.message)
    } catch (error) {
      if (handleAccessLost(error)) return
      if (isApiError(error, 400, MSG493_INVALID)) {
        setErrors((all) => ({ ...all, [prompt.key]: fieldError(error) }))
      } else if (isApiError(error, 404)) {
        toast.show('Prompt này không còn. Danh sách đã được cập nhật.', 'error')
        void load()
      } else {
        setErrors((all) => ({ ...all, [prompt.key]: errorMessage(error) }))
      }
    } finally {
      setSaving(null)
    }
  }

  async function reset(prompt: AiPrompt) {
    try {
      const response = await resetAiPrompt(prompt.key)
      replace(response.prompt)
      toast.show(response.message)
    } catch (error) {
      if (handleAccessLost(error)) return
      throw error
    }
  }

  const customCount = prompts?.filter((prompt) => prompt.isCustom).length ?? 0

  return (
    <>
      <PageHeader
        title="System prompt"
        description={prompts ? `${prompts.length} prompt · ${customCount} đã sửa` : undefined}
      />

      {loadError ? (
        <div className="cell-empty">
          <p className="cell-error">{loadError}</p>
          <button type="button" className="btn btn-outline btn-sm" onClick={() => void load()}>
            Thử lại
          </button>
        </div>
      ) : !prompts ? (
        <p className="card-pending">Đang tải…</p>
      ) : (
        <div className="ai-prompt-list">
          {prompts.map((prompt) => {
            const draft = drafts[prompt.key]
            const value = draft ?? prompt.text
            const dirty = draft !== undefined
            const busy = saving === prompt.key
            const error = errors[prompt.key]
            const fieldId = `ai-prompt-${prompt.key}`
            return (
              <section key={prompt.key} className="card ai-prompt-card" aria-labelledby={`${fieldId}-title`}>
                <div className="ai-prompt-head">
                  <h2 id={`${fieldId}-title`} className="ai-prompt-title">
                    {prompt.title}
                  </h2>
                  <InfoTip text={prompt.description} />
                  {prompt.isCustom ? <Badge tone="blue">Đã sửa</Badge> : <Badge tone="outline">Mặc định</Badge>}
                  {prompt.isCustom && prompt.updatedAt && (
                    <span className="ai-prompt-meta">
                      {prompt.updatedBy ?? 'Không rõ'} · {formatDateTime(prompt.updatedAt)}
                    </span>
                  )}
                </div>

                <textarea
                  id={fieldId}
                  aria-label={prompt.title}
                  aria-invalid={error ? true : undefined}
                  aria-describedby={error ? `${fieldId}-error` : undefined}
                  className="ai-prompt-text"
                  value={value}
                  rows={rowsFor(value)}
                  spellCheck={false}
                  disabled={busy}
                  onChange={(event) => edit(prompt, event.target.value)}
                />

                <div className="ai-prompt-foot">
                  <span className={`ai-prompt-count${value.length > MAX_LENGTH ? ' is-over' : ''}`}>
                    {value.length.toLocaleString('vi-VN')}/{MAX_LENGTH.toLocaleString('vi-VN')}
                  </span>
                  {error && (
                    <span id={`${fieldId}-error`} className="field-error" role="alert">
                      {error}
                    </span>
                  )}
                  <div className="ai-prompt-actions">
                    {prompt.isCustom && !dirty && (
                      <button type="button" className="btn btn-outline btn-sm" onClick={() => setResetTarget(prompt)}>
                        Khôi phục mặc định
                      </button>
                    )}
                    {dirty && (
                      <button type="button" className="btn btn-outline btn-sm" disabled={busy} onClick={() => discard(prompt.key)}>
                        Bỏ thay đổi
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn btn-primary btn-sm"
                      disabled={!dirty || busy}
                      onClick={() => void save(prompt)}
                    >
                      {busy ? 'Đang lưu…' : 'Lưu'}
                    </button>
                  </div>
                </div>
              </section>
            )
          })}
        </div>
      )}

      {resetTarget && (
        <ConfirmDialog
          title="Khôi phục prompt mặc định?"
          confirmLabel="Khôi phục"
          pendingLabel="Đang khôi phục…"
          onConfirm={() => reset(resetTarget)}
          onClose={() => setResetTarget(null)}
        >
          “{resetTarget.title}” quay về bản gốc của hệ thống. Bản đã sửa sẽ mất; dự thảo tạo sau đó dùng bản gốc.
        </ConfirmDialog>
      )}
    </>
  )
}

/**
 * Tall enough for a short instruction to show whole without empty space under it, and capped so the long ones scroll
 * inside the field instead of pushing the other cards a screen away. About 150 characters fit a line at desktop width.
 */
function rowsFor(text: string) {
  const lines = text.split('\n').reduce((sum, line) => sum + Math.max(1, Math.ceil(line.length / 150)), 0)
  return Math.min(12, Math.max(3, lines + 1))
}

/** The backend puts the reason a text was refused under `errors.text`. */
function fieldError(error: ApiError) {
  return error.body?.errors?.text ?? errorMessage(error)
}

import type { AiPromptList, AiPromptMutationResponse } from '../types/aiPrompt'
import { api } from './client'

/** ADR-0115: the AI draft's instructions. The backend rechecks AdminUsers on every request. */
export const listAiPrompts = () => api.get<AiPromptList>('/api/ai-prompts')

export const updateAiPrompt = (key: string, text: string) =>
  api.put<AiPromptMutationResponse>(`/api/ai-prompts/${encodeURIComponent(key)}`, { text })

export const resetAiPrompt = (key: string) =>
  api.delete<AiPromptMutationResponse>(`/api/ai-prompts/${encodeURIComponent(key)}`)

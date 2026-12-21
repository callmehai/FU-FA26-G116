/** One instruction the AI minutes draft gives the language model (ADR-0115), as `GET /api/ai-prompts` returns it. */
export interface AiPrompt {
  key: string
  title: string
  description: string
  text: string
  defaultText: string
  /** True when an administrator reworded it; false means the built-in default is in use. */
  isCustom: boolean
  updatedAt: string | null
  updatedBy: string | null
}

export interface AiPromptList {
  items: AiPrompt[]
}

export interface AiPromptMutationResponse {
  code: string
  message: string
  prompt: AiPrompt
}

import { finishSpeaking, startSpeaking } from '../../api/speaking'
import type { Speaking } from './useSpeaking'

/**
 * The start and end of one's own turn (UC-50 steps 6–7). Being invited never turns the microphone on; pressing
 * "Bắt đầu phát biểu" is the speaker's own choice, so it does, and ending the turn turns it off: one press each instead
 * of a second one for the microphone (Lộc 30/11/2026).
 */
export async function startTurn(speaking: Speaking, meetingId: string, requestId: string, onTurn: (on: boolean) => void) {
  if (await speaking.run(() => startSpeaking(meetingId, requestId))) onTurn(true)
}

export async function finishTurn(speaking: Speaking, meetingId: string, requestId: string, onTurn: (on: boolean) => void) {
  if (await speaking.run(() => finishSpeaking(meetingId, requestId))) onTurn(false)
}

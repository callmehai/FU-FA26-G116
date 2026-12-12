import type {
  PersonVoiceCollection,
  VoiceConfirmation,
  ProxySample,
  VoiceMutation,
  VoiceProfile,
  VoiceSample,
} from '../types/voice'
import { api } from './client'

/**
 * The caller's own Voice ID (SCRUM-35). Contract in docs/03-api/13-nhan-dien-giong-noi.md. No
 * /api/me/voice call names another person: nobody consents for someone else. The one way to record
 * someone else's voice is the meeting Secretary's collection below (ADR-0060).
 */

export const getMyVoice = () => api.get<VoiceProfile>('/api/me/voice')

export const grantVoiceConsent = (noticeVersion: string) =>
  api.post<VoiceMutation<VoiceProfile>>('/api/me/voice/consent', { noticeVersion })

export const withdrawVoiceConsent = () => api.delete<VoiceMutation<VoiceProfile>>('/api/me/voice/consent')

/** ADR-0107 — the caller's answer to a consent a collector recorded for them. Only ever their own. */
export const getVoiceConfirmation = () => api.get<VoiceConfirmation>('/api/me/voice/confirmation')

export const confirmVoiceConsent = (noticeVersion: string) =>
  api.post<VoiceMutation<VoiceProfile>>('/api/me/voice/confirmation', { noticeVersion })

/** Ends the consent like a withdrawal: every sample is erased. */
export const refuseVoiceConsent = () => api.delete<VoiceMutation<VoiceProfile>>('/api/me/voice/confirmation')

export function addVoiceSample(audio: Blob, fileName: string) {
  const form = new FormData()
  form.append('file', audio, fileName)
  return api.postForm<VoiceMutation<VoiceSample>>('/api/me/voice/samples', form)
}

/** The caller's own sample recording, to hear it back (as AI-eCabinet does). Nobody else's can be fetched. */
export const voiceSampleAudio = (sampleId: string) => api.blob(`/api/me/voice/samples/${sampleId}/audio`)

export const deleteVoiceSample = (sampleId: string) =>
  api.delete<VoiceMutation<VoiceProfile>>(`/api/me/voice/samples/${sampleId}`)

/** ADR-0071 — one person, with no meeting: needs `VoiceCollector`, rechecked server-side (403 without it). */
export const getPersonVoiceCollection = (userId: string) =>
  api.get<PersonVoiceCollection>(`/api/users/${userId}/voice-collection`)

/**
 * `personAgreed`: the collector asked the person, there and then, and they agreed to this take (ADR-0073). The server
 * refuses a proxy sample without it (400 MSG483); only the dialog's ticked box sets it.
 */
export function collectPersonVoiceSample(userId: string, audio: Blob, fileName: string, personAgreed: boolean) {
  const form = new FormData()
  form.append('file', audio, fileName)
  form.append('personAgreed', String(personAgreed))
  return api.postForm<VoiceMutation<ProxySample>>(`/api/users/${userId}/voice-collection/samples`, form)
}

/** Every play is audited server-side: the voice is someone else's. */
export const personSampleAudio = (userId: string, sampleId: string) =>
  api.blob(`/api/users/${userId}/voice-collection/samples/${sampleId}/audio`)

export const deletePersonSample = (userId: string, sampleId: string) =>
  api.delete<VoiceMutation<{ id: string }>>(`/api/users/${userId}/voice-collection/samples/${sampleId}`)

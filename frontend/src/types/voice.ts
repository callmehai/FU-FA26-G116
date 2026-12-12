/** Mirrors /api/me/voice in docs/03-api/13-nhan-dien-giong-noi.md (SCRUM-35). */

export interface VoiceConsent {
  grantedAt: string
  noticeVersion: string
  purpose: string
  /** ADR-0107: a collector agreed for the person, who has not confirmed it yet; their samples are not used meanwhile. */
  awaitsConfirmation: boolean
  /** ADR-0107: when an unconfirmed on-behalf consent lapses and its samples are deleted; null otherwise. */
  confirmBy: string | null
}

export interface VoiceSample {
  id: string
  createdAt: string
  speechMs: number
  /** Its recording was kept, so its owner can hear it back; false for a sample taken before that. */
  playable?: boolean
  /** ADR-0107: when the sample is deleted, at most `retentionMonths` after it was recorded. */
  expiresAt?: string | null
}

export interface VoiceProfile {
  /** Null until the person agrees, and again after they withdraw. */
  consent: VoiceConsent | null
  samples: VoiceSample[]
  maxSamples: number
  /** The notice in force: shown before agreeing, and sent back so consent is to the words read. */
  noticeVersion: string
  purpose: string
  /** Who controls the voice data; consent is valid only when the person knows (Luật 91/2025, Điều 9.2.b). */
  controller: string
  /** ADR-0060, ADR-0071: the second set, recorded for the person by a holder of "Thu giọng mẫu hộ". */
  proxy: ProxyVoiceProfile
  /** ADR-0107: how long a sample is kept, and how long an on-behalf consent waits for the person. Part of the notice. */
  retentionMonths: number
  confirmationDays: number
}

/** GET /api/me/voice/confirmation — ADR-0107: whether a consent a collector recorded for the caller waits for them. */
export interface VoiceConfirmation {
  pending: boolean
  grantedAt: string | null
  confirmBy: string | null
  sampleCount: number
  /** Who recorded the samples for them. */
  collectedBy: string[]
  noticeVersion: string
  purpose: string
  controller: string
  retentionMonths: number
  confirmationDays: number
}

/** The samples Secretaries took for the person, under the same one Voice ID consent (ADR-0060). */
export interface ProxyVoiceProfile {
  /** The consent is to notice 1.3 or later, which names Secretaries recording on the room's mic. */
  allowed: boolean
  samples: ProxySample[]
  maxSamples: number
}

export interface ProxySample extends VoiceSample {
  /** Null for a sample taken outside any meeting by a holder of "Thu giọng mẫu hộ" (ADR-0071). */
  meetingId: string | null
  meetingTitle: string | null
  collectedByName: string
}

/** GET /api/users/{userId}/voice-collection — one person, as a holder of "Thu giọng mẫu hộ" sees them (ADR-0071). */
export interface PersonVoiceCollection {
  userId: string
  fullName: string
  /** Their consent is to notice 1.4 or later, which names recording outside a meeting. */
  consented: boolean
  /** Consented, or never had a consent (the collector agrees for them, ADR-0104), and under their limit of proxy samples. */
  canCollect: boolean
  maxSamples: number
  /** The notice in force, read to a person who has not consented before the collector agrees for them. */
  purpose: string
  controller: string
  /** Every sample anyone took for them, in a meeting or not. */
  samples: ProxySample[]
  /** ADR-0107: their consent was given by a collector and they have not confirmed it; their samples are not used yet. */
  awaitsConfirmation: boolean
  retentionMonths: number
  confirmationDays: number
}

export interface VoiceMutation<T> {
  code: string
  message: string
  data: T
}

export type VoiceRejection =
  'too_short' | 'too_quiet' | 'clipped' | 'multiple_speakers' | 'too_long' | 'unreadable_audio'

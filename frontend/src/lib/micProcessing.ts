/**
 * How a person's own mic is processed: the call's (LiveKit) and the per-mic capture (SCRUM-109). Both can open the same
 * device at once, so they ask for the same processing: the browser then shares one capture between them, instead of
 * two that fight over the mic (SCRUM-283).
 *
 * Echo cancellation keeps the call's loudspeaker out. Automatic gain stays off (ADR-0029): it lifts a quiet owner's mic
 * to the level of the neighbour it overhears (AI-eCabinet, crosstalk between personal mics).
 */
export const MIC_PROCESSING = {
  echoCancellation: true,
  autoGainControl: false,
  noiseSuppression: true,
  channelCount: 1,
} as const

/**
 * How the room mic is processed (ADR-0041, ADR-0072), and the voice sample recorded to match against it: as a person's
 * mic, but with automatic gain on (ADR-0092), so a speaker at the far end of the table is lifted too. ADR-0090 had
 * turned it off for the "nổ" of SCRUM-283; the cause turned out to be frames dropped while reading the mic (ADR-0091),
 * and three weeks of room takes and every voice sample were recorded with it on.
 */
export const ROOM_MIC_PROCESSING = { ...MIC_PROCESSING, autoGainControl: true } as const

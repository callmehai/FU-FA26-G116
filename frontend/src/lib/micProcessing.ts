/**
 * How every mic the app opens is processed: the call's (LiveKit), the per-mic capture (SCRUM-109) and the room mic
 * (ADR-0041, ADR-0072) alike. Two of them can open the same device at once, so they ask for the same processing: the
 * browser then shares one capture between them, instead of two that fight over the mic (SCRUM-283).
 *
 * Echo cancellation keeps the call's loudspeaker out. Automatic gain stays off (ADR-0090): on Windows and macOS,
 * Chrome and Edge apply it by moving the system's own mic level, before the sound is digitised. Raised during a quiet
 * stretch, that level overloads the mic on the next loud voice, which is heard as "nổ" and cannot be repaired after;
 * a meeting mic with gain of its own fights it; and the level stays moved after the call. It also lifts a quiet
 * owner's mic to the level of the neighbour it overhears (AI-eCabinet, crosstalk between personal mics). The speech
 * worker evens out a room take itself (up to 30 dB), so the transcript does not need it.
 */
export const MIC_PROCESSING = {
  echoCancellation: true,
  autoGainControl: false,
  noiseSuppression: true,
  channelCount: 1,
} as const

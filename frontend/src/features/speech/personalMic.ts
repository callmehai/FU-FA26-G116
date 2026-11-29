/**
 * How a person's own mic is opened, by the call (LiveKit) and by the per-mic capture (SCRUM-109) alike. Both open the
 * same device at once, so they ask for the same processing: the browser then shares one capture between them, instead
 * of two that fight over the mic (SCRUM-283).
 *
 * Echo cancellation keeps the call's loudspeaker out. Automatic gain stays off: on Windows, Chrome and Edge apply it
 * by moving the system's own mic level, which clips a loud voice (heard as "nổ") and lifts a quiet owner's mic to the
 * level of the neighbour it overhears (AI-eCabinet, crosstalk between personal mics). A meeting mic does its own gain.
 */
export const PERSONAL_MIC = {
  echoCancellation: true,
  autoGainControl: false,
  noiseSuppression: true,
  channelCount: 1,
} as const

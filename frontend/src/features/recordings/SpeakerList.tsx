import { useId, useState } from 'react'
import { assignLineSpeaker, assignSpeaker } from '../../api/transcripts'
import { Select } from '../../components/Select'
import { Icon } from '../../components/Icon'
import { useToast } from '../../components/toastContext'
import { errorMessage } from '../../lib/errors'
import type { Transcript, TranscriptPerson, TranscriptSegment, TranscriptSpeaker } from '../../types/transcript'
import { formatDuration } from './format'
import { speakerColor, speakerName, voiceName, voicesOf, type Voice } from './speakers'

/**
 * SCRUM-35 — who each voice is. The machine's guess leads the picker as "Khớp giọng nhất"; only a name replaces
 * "Người nói N". A sure match the machine names itself (PO 01/11/2026), and the Secretary can still pick someone else.
 *
 * Each person is one small cell, several to a row, as AI-eCabinet's speaker grid: voices the Secretary gave one name
 * fold into one cell, with their speech added up, and naming it names every voice it holds.
 *
 * As in AI-eCabinet, two voices may be suggested as one person when the machine split them in two: the weaker
 * says "Cùng giọng với Người nói N" and its picker offers that person for both voices at once.
 */

const NOBODY = ''
const BOTH = 'both:'

/**
 * The voices as the per-mic record lists its speakers: "Người nói N" over one card each, beside the lines on a wide
 * card and above them when narrow (TranscriptView lays it out), as AI-eCabinet's RoomTranscript.
 */
export function SpeakerList({
  transcript,
  onChanged,
  filter = null,
  onFilter,
}: {
  transcript: Transcript
  onChanged: () => void
  /** The voice the lines are filtered to, by its key in `voicesOf`; null shows everyone. */
  filter?: string | null
  /** As the per-mic record (SpeechTimeline): each voice's time ends its row as a filter (Quang Huy, 28/11/2026). */
  onFilter?: (voice: string | null) => void
}) {
  const headingId = useId()
  if (transcript.speakers.length === 0) return null
  const { voices } = voicesOf(transcript.speakers)
  const filters = !!onFilter && voices.size > 1
  return (
    <aside className="transcript-speakers" aria-labelledby={headingId}>
      <h3 id={headingId} className="tl-speakers-title">
        Người nói <span className="tl-pill">{voices.size}</span>
      </h3>
      <ul className="speaker-list">
        {[...voices.entries()].map(([key, voice]) => {
          const spoke = formatDuration(voice.speechMs)
          // A voice no one is named as yet reads quieter than a person, by its text alone: no box of its own.
          const unnamed = !assignedOf(voice.speaker)
          const on = filters && filter === key
          const name = voiceName(voice.speaker)
          return (
            <li
              key={voice.speaker.label}
              className={`speaker-row${unnamed ? ' is-unnamed' : ''}${filters ? ' tl-speaker' : ''}${on ? ' is-on' : ''}`}
            >
              {transcript.canEdit ? (
                <SpeakerPicker transcript={transcript} voice={voice} onChanged={onChanged} />
              ) : (
                <span className="speaker-name">
                  <span
                    className="select-dot"
                    style={{ background: speakerColor(voice.speaker.label) }}
                    aria-hidden="true"
                  />
                  {voiceName(voice.speaker)}
                </span>
              )}
              {filters ? (
                <button
                  type="button"
                  className={on ? 'tl-filter is-on' : 'tl-filter'}
                  aria-pressed={on}
                  aria-label={on ? 'Bỏ lọc' : `Chỉ xem lời của ${name}, nói tổng cộng ${spoke}`}
                  data-tooltip={on ? 'Xem lại lời của mọi người' : `Chỉ xem lời của ${name}`}
                  onClick={() => onFilter(on ? null : key)}
                >
                  <Icon name={on ? 'filterOff' : 'filter'} size={14} />
                  {on ? 'Bỏ lọc' : spoke}
                </button>
              ) : (
                <span className="speaker-time" tabIndex={0} data-tooltip={`Nói tổng cộng ${spoke}`}>
                  {spoke}
                </span>
              )}
            </li>
          )
        })}
      </ul>
    </aside>
  )
}

/** Who the Secretary named the voice as: a user or a guest of the meeting. */
const assignedOf = (speaker: TranscriptSpeaker) => speaker.assignedUserId ?? speaker.assignedGuestId ?? null

/** The voice suggested as the same person more surely, read as its speaker. */
function leadOf(transcript: Transcript, speaker: TranscriptSpeaker) {
  if (assignedOf(speaker) || !speaker.suggestedUserId || !speaker.sameAsLabel) return null
  return transcript.speakers.find((s) => s.label === speaker.sameAsLabel) ?? null
}

/**
 * The Secretary's picker for who a speaker is, in the voice list and on each run of lines (`inline`): picking someone
 * names every voice of that speaker; a voice the machine split off the same person can be named along with it.
 */
export function SpeakerPicker({
  transcript,
  voice,
  onChanged,
  inline = false,
}: {
  transcript: Transcript
  voice: Voice
  onChanged: () => void
  /** On a run of lines: the name reads as the heading, with no dot of its own (the rail has it). */
  inline?: boolean
}) {
  const toast = useToast()
  const [saving, setSaving] = useState(false)
  const { speaker } = voice
  // A voice already gathered with the one it sounds like needs no "both" choice.
  const lead = [leadOf(transcript, speaker)].find((l) => l && !voice.labels.includes(l.label)) ?? null

  // With `alsoLead`, the voice it sounds like is named too: one person the machine split in two.
  const assign = async (id: string | null, alsoLead = false) => {
    setSaving(true)
    try {
      const labels = alsoLead && lead ? [...voice.labels, lead.label] : voice.labels
      const who = transcript.people.find((p) => p.id === id) ?? null
      let message = ''
      for (const label of labels) message = (await assignSpeaker(transcript.recordingId, label, who)).message
      toast.show(message, 'success')
      onChanged()
    } catch (error) {
      toast.show(errorMessage(error), 'error')
      onChanged()
    } finally {
      setSaving(false)
    }
  }

  const label = speakerName(speaker.label)
  // The machine's guess is a person, not a score: it leads the picker as "Khớp giọng nhất", tagged even once someone
  // is picked (PO 01/11/2026), and names itself on hover. A percentage meant nothing to the people reading it.
  const suggested = speaker.suggestedUserId
  const same = lead ? voiceName(lead) : null
  const hint = speaker.autoAssigned
    ? `Máy tự gán vì giọng khớp rõ với ${speaker.assignedName} — chọn lại nếu sai`
    : suggested && speaker.suggestedName
      ? `Khớp giọng nhất: ${speaker.suggestedName}${same ? ` · cùng giọng với ${same}, có thể là một người bị tách làm hai` : ''}`
      : undefined
  const both = lead && !assignedOf(lead) && speaker.suggestedName ? speaker.suggestedName : null
  const ordered = suggested
    ? [...transcript.people].sort((a, b) => Number(b.id === suggested) - Number(a.id === suggested))
    : transcript.people
  const picker = (
    <Select
      size="sm"
      label={`Tên của ${voiceName(speaker)}`}
      value={assignedOf(speaker)}
      placeholder={label}
      marker={inline ? undefined : speakerColor(speaker.label)}
      // A long name may end in "…" in the cell: hovering always tells it in full.
      tooltip={hint ?? (assignedOf(speaker) ? voiceName(speaker) : undefined)}
      disabled={saving}
      options={[
        ...(both ? [{ value: `${BOTH}${suggested}`, label: both, hint: `Cả ${same}` }] : []),
        ...ordered.map((p) => ({
          value: p.id,
          label: p.fullName,
          hint: p.id === suggested ? 'Khớp giọng nhất' : p.guest ? 'Khách' : undefined,
          hintAccent: p.id === suggested,
        })),
        ...(assignedOf(speaker) ? [{ value: NOBODY, label: `Bỏ tên, để lại "${label}"` }] : []),
      ]}
      onChange={(value) =>
        void (value.startsWith(BOTH) ? assign(value.slice(BOTH.length), true) : assign(value === NOBODY ? null : value))
      }
    />
  )
  return inline ? <span className="tl-name-pick">{picker}</span> : picker
}

const VOICE = 'voice:'

/**
 * Who said ONE line, as AI-eCabinet's LineSpeaker: picking someone moves this line to their voice — a new voice, with
 * its own card, colour and time, when no voice is named as them — and every other line keeps its voice. The voices no
 * one is named as yet ("Người nói N") are offered too, to move a line back to the voice it was taken from; a named
 * voice is reached through its person. The voice itself is named from its card above. `icon` is the small person
 * button among a line's tools; otherwise the name heading a run is the picker.
 */
export function LineSpeakerPicker({
  transcript,
  segment,
  voice,
  time,
  onChanged,
  icon = false,
}: {
  transcript: Transcript
  segment: TranscriptSegment
  /** The voice the line belongs to, when it has one. */
  voice: Voice | undefined
  time: string
  onChanged: () => void
  icon?: boolean
}) {
  const toast = useToast()
  const [saving, setSaving] = useState(false)
  const owner = voice ? assignedOf(voice.speaker) : null
  const voiceLabel = voice ? voiceName(voice.speaker) : speakerName(segment.speakerLabel)
  const unnamed = [...voicesOf(transcript.speakers).voices.values()].filter((v) => !assignedOf(v.speaker))

  const move = async (to: TranscriptPerson | { label: string }) => {
    setSaving(true)
    try {
      toast.show((await assignLineSpeaker(segment.id, to)).message, 'success')
    } catch (error) {
      toast.show(errorMessage(error), 'error')
    } finally {
      setSaving(false)
      onChanged()
    }
  }

  const current = owner ?? (voice ? `${VOICE}${voice.speaker.label}` : null)
  return (
    <Select
      size="sm"
      icon={icon ? 'user' : undefined}
      label={`Người nói câu lúc ${time}`}
      value={current}
      placeholder={voiceLabel}
      tooltip={icon ? `Đổi người nói của riêng câu này (đang là ${voiceLabel})` : 'Đổi người nói của riêng câu này'}
      disabled={saving}
      options={[
        ...transcript.people.map((p) => ({
          value: p.id,
          label: p.fullName,
          hint: p.id === owner ? 'Giọng này' : p.guest ? 'Khách' : undefined,
        })),
        ...unnamed.map((v) => ({
          value: `${VOICE}${v.speaker.label}`,
          label: speakerName(v.speaker.label),
          dot: speakerColor(v.speaker.label),
          hint: v === voice ? 'Giọng này' : undefined,
        })),
      ]}
      onChange={(value) => {
        // The line's own voice, or its own person: nothing to move.
        if (value === current) return
        if (value.startsWith(VOICE)) return void move({ label: value.slice(VOICE.length) })
        const who = transcript.people.find((p) => p.id === value)
        if (who) void move(who)
      }}
    />
  )
}

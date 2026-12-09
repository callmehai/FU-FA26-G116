import { HubConnectionState, type HubConnection } from "@microsoft/signalr";
import { useEffect, useRef } from "react";
import { createHubConnection, retryDelay } from "../../api/hubs";
import type { AttendanceChangedEvent } from "../../types/attendance";
import type { DocumentsChangedEvent } from "../../types/document";
import type { NotesChange } from "../../types/note";
import type { AgendaChangedEvent, MeetingRereadEvent } from "../../types/meeting";
import type { ParticipantsChangedEvent } from "../../types/participant";
import type { SpeakingChangedEvent } from "../../types/speaking";
import type { SpeechChangedEvent } from "../../types/speech";
import type { VoteChangedEvent } from "../../types/vote";

/**
 * What the meeting's hub announces; each only says "re-read". `agendaChanged` is any change to the
 * agenda (SCRUM-25), the item in progress included; `meetingEnded` is the one that ending the meeting
 * sends (SCRUM-69), the only change of status anyone else hears about, so it is told to both.
 * `documentsChanged` follows an upload (SCRUM-21). The per-mic transcript (SCRUM-109) says `speechChanged` for a
 * sentence added or corrected, which a read of what changed since the last one catches, and `speechRemoved` for a
 * sentence taken back or the capture mode changed, which only a full read shows. The room recordings (ADR-0041) say
 * `recordingsChanged` when a take opens or is saved, a file is kept or erased, or a transcript is done, and
 * `transcriptChanged` when the Secretary names a voice of a transcript or corrects or moves one of its lines. Votes
 * (SCRUM-28) say `voteChanged` for any change, and `voteOpened` as well when the Chair opens one, so the call room
 * can tell everyone. `voteListChanged` is every vote change but a ballot or a conclusion: what a list of the votes and
 * their documents shows (UC-35a AF-1) does not move with each ballot, and a meeting of N voters sends N of them.
 * `notesChanged` (SCRUM-30) reaches only the Chair and the Secretary: a note was saved in another window.
 * `speakingChanged` (SCRUM-27) is any change to the queue of raised hands; `speakingInvited` reaches only the person
 * the Chair just invited, with the same event id, so the room can tell them it is their turn.
 * `meetingChanged` is any change to the meeting itself made by someone else: a workflow step (submitted, approved,
 * rejected, published, cancelled — by a person or the system — started, ended, organizer transferred), an edit or a
 * reschedule. It also reaches a reader who just lost access, whose re-read then answers 404. `minutesChanged` is the AI
 * draft or the minutes moving (asked for, being written, written or failed, corrected, reviewed, built, saved, sent,
 * returned, issued, corrected again). `commentsChanged` is a comment posted on any of the meeting's documents; it does
 * not say which, so an open comment panel re-reads its own.
 */
export type MeetingEvent =
  | "participantsChanged"
  | "attendanceChanged"
  | "agendaChanged"
  | "meetingEnded"
  | "documentsChanged"
  | "speechChanged"
  | "speechRemoved"
  | "recordingsChanged"
  | "roomMicStarted"
  | "transcriptChanged"
  | "voteChanged"
  | "voteOpened"
  | "voteListChanged"
  | "notesChanged"
  | "speakingChanged"
  | "speakingInvited"
  | "meetingChanged"
  | "minutesChanged"
  | "commentsChanged";

interface Listener {
  events: readonly MeetingEvent[];
  notify: () => void;
  /** False for a listener that announces an event rather than re-reading: a gap is not that event happening. */
  onGap: boolean;
}

interface Channel {
  listeners: Set<Listener>;
  close: () => void;
  /** Set while the last listener has left, so a remount in the same tick keeps the connection. */
  closing?: number;
}

type RereadEvent =
  | ParticipantsChangedEvent
  | AttendanceChangedEvent
  | DocumentsChangedEvent
  | NotesChange
  | MeetingRereadEvent;

/** One `/hubs/meetings` connection per meeting on screen, shared by the page and its panels. */
const channels = new Map<string, Channel>();

/**
 * Opens the connection and joins the meeting's group. Events only say "re-read": a listener is told
 * on the events it asked for (each event once, by id — delivery is at least once), and every
 * listener again once joined and whenever the connection comes back after a gap, because events
 * pushed before the join are not replayed.
 */
function open(meetingId: string): Channel {
  const connection: HubConnection = createHubConnection("/hubs/meetings");
  const listeners = new Set<Listener>();
  const seen = new Set<string>();
  let closed = false;
  let attempt = 0;
  let retryTimer: number | undefined;
  const notify = (event?: MeetingEvent) =>
    listeners.forEach(
      (listener) =>
        (event ? listener.events.includes(event) : listener.onGap) && listener.notify(),
    );

  // A meeting the caller can no longer read refuses the join; the next re-read shows why.
  const join = () =>
    connection.invoke("JoinMeeting", meetingId).then(
      () => true,
      () => false,
    );

  for (const name of [
    "participantsChanged",
    "attendanceChanged",
    "documentsChanged",
    "notesChanged",
    "meetingChanged",
    "minutesChanged",
    "commentsChanged",
  ] as const) {
    connection.on(name, (event: RereadEvent) => {
      if (event.meetingId.toLowerCase() !== meetingId.toLowerCase() || seen.has(event.eventId))
        return;
      seen.add(event.eventId);
      notify(name);
    });
  }
  connection.on("agendaChanged", (event: AgendaChangedEvent) => {
    if (event.meetingId.toLowerCase() !== meetingId.toLowerCase() || seen.has(event.eventId))
      return;
    seen.add(event.eventId);
    notify("agendaChanged");
    if (event.changeType === "MeetingEnded") notify("meetingEnded");
  });
  connection.on("speechChanged", (event: SpeechChangedEvent) => {
    if (event.meetingId.toLowerCase() !== meetingId.toLowerCase() || seen.has(event.eventId))
      return;
    seen.add(event.eventId);
    notify(
      event.changeType === "RecordingsChanged"
        ? "recordingsChanged"
        : event.changeType === "RoomMicStarted"
          ? "roomMicStarted"
          : event.changeType === "TranscriptChanged"
            ? "transcriptChanged"
            : event.changeType === "ClipDeleted"
              ? "speechRemoved"
              : "speechChanged",
    );
  });
  connection.on("voteChanged", (event: VoteChangedEvent) => {
    if (event.meetingId.toLowerCase() !== meetingId.toLowerCase() || seen.has(event.eventId))
      return;
    seen.add(event.eventId);
    notify("voteChanged");
    if (event.changeType === "Opened") notify("voteOpened");
    if (event.changeType !== "BallotCast" && event.changeType !== "ConclusionRecorded")
      notify("voteListChanged");
  });
  // Both carry the same event id, so each is told apart in `seen` by its name.
  for (const name of ["speakingChanged", "speakingInvited"] as const) {
    connection.on(name, (event: SpeakingChangedEvent) => {
      const key = `${name}:${event.eventId}`;
      if (event.meetingId.toLowerCase() !== meetingId.toLowerCase() || seen.has(key)) return;
      seen.add(key);
      notify(name);
    });
  }
  connection.onreconnected(() => void join().then(() => notify()));
  connection.onclose(() => {
    if (!closed) schedule();
  });

  function schedule() {
    window.clearTimeout(retryTimer);
    retryTimer = window.setTimeout(start, retryDelay(attempt++));
  }

  async function start() {
    if (closed || connection.state !== HubConnectionState.Disconnected) return;
    try {
      await connection.start();
    } catch {
      if (!closed) schedule();
      return;
    }
    await join();
    // The first join is a gap too: the page read the roster before it was in the group, and a change
    // in between (a second or so to a far server) was sent without it. Re-read once now.
    notify();
    attempt = 0;
  }

  // A tab coming back to the foreground catches up at once instead of waiting for the next retry.
  function catchUp() {
    if (
      document.visibilityState !== "visible" ||
      connection.state !== HubConnectionState.Disconnected
    )
      return;
    window.clearTimeout(retryTimer);
    void start();
  }

  document.addEventListener("visibilitychange", catchUp);
  window.addEventListener("online", catchUp);
  void start();

  return {
    listeners,
    close: () => {
      closed = true;
      window.clearTimeout(retryTimer);
      document.removeEventListener("visibilitychange", catchUp);
      window.removeEventListener("online", catchUp);
      void connection.stop();
    },
  };
}

function subscribe(meetingId: string, listener: Listener) {
  const key = meetingId.toLowerCase();
  let channel = channels.get(key);
  if (!channel) {
    channel = open(meetingId);
    channels.set(key, channel);
  }
  window.clearTimeout(channel.closing);
  channel.listeners.add(listener);
  const current = channel;
  return () => {
    current.listeners.delete(listener);
    if (current.listeners.size > 0) return;
    // StrictMode unmounts and remounts at once in development: keep the connection for that.
    current.closing = window.setTimeout(() => {
      if (current.listeners.size > 0) return;
      current.close();
      channels.delete(key);
    });
  };
}

const ROSTER_EVENTS: readonly MeetingEvent[] = ["participantsChanged"];

/**
 * Calls `onChange` whenever one of `events` arrives — by default the roster changing (SCRUM-20) —
 * or the connection recovers from a gap. The caller re-reads what it shows; it never trusts an
 * event's payload as data. A caller that announces the event itself (a toast saying "the room mic
 * is on") passes `onGap: false`: joining or reconnecting is a reason to re-read, not proof the
 * event happened.
 */
export function useMeetingEvents(
  meetingId: string,
  onChange: () => void,
  events: readonly MeetingEvent[] = ROSTER_EVENTS,
  { onGap = true }: { onGap?: boolean } = {},
) {
  const onChangeRef = useRef(onChange);
  useEffect(() => {
    onChangeRef.current = onChange;
  });
  const key = events.join();
  useEffect(
    () =>
      subscribe(meetingId, {
        events: key.split(",") as MeetingEvent[],
        notify: () => onChangeRef.current(),
        onGap,
      }),
    [meetingId, key, onGap],
  );
}

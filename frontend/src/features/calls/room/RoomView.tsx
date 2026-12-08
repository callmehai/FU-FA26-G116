import {
  createContext,
  useContext,
  useEffect,
  useId,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  useSyncExternalStore,
  type CSSProperties,
  type KeyboardEvent,
  type MouseEvent as ReactMouseEvent,
  type PointerEvent as ReactPointerEvent,
  type ReactNode,
} from "react";
import { createPortal } from "react-dom";
import { useBeforeUnload } from "react-router-dom";
import {
  RoomAudioRenderer,
  RoomContext,
  VideoTrack,
  isTrackReference,
  useAudioPlayback,
  useChat,
  useIsSpeaking,
  useLocalParticipant,
  useParticipants,
  useSpeakingParticipants,
  useTracks,
  type ReceivedChatMessage,
  type TrackReferenceOrPlaceholder,
} from "@livekit/components-react";
import {
  ConnectionState,
  type Participant,
  ParticipantEvent,
  type Room,
  RoomEvent,
  Track,
  type TrackPublication,
} from "livekit-client";
import { muteCallParticipant } from "../../../api/calls";
import { lowerHand, raiseHand } from "../../../api/speaking";
import { finishTurn, startTurn } from "../../speaking/turn";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { Icon, type IconName } from "../../../components/Icon";
import { useToast } from "../../../components/toastContext";
import { avatarColors, initials } from "../../../lib/avatar";
import { errorMessage, isApiError } from "../../../lib/errors";
import { routes } from "../../../lib/routes";
import { MEETING_ROLE_LABEL, type MeetingRole } from "../../../types/call";
import type { GuestMeeting } from "../../../types/guest";
import { type Meeting } from "../../../types/meeting";
import { AgendaPanel } from "../../agenda/AgendaPanel";
import { AttendancePanel } from "../../attendance/AttendancePanel";
import { DocumentsPanel } from "../../documents/DocumentsPanel";
import { NotesPanel } from "../../notes/NotesPanel";
import { SpeakingPanel } from "../../speaking/SpeakingPanel";
import { useRaisedHandAlerts } from "../../speaking/useRaisedHandAlerts";
import { useSpeaking, type Speaking } from "../../speaking/useSpeaking";
import { VoteOpenedNotice } from "../../votes/VoteOpenedNotice";
import { VotingPanel } from "../../votes/VotingPanel";
import { ConsentDialog } from "../../recordings/ConsentDialog";
import { roomMicStopsOnMute } from "../../recordings/hybridMic";
import { useHeldRoomMic } from "../../recordings/roomMicContext";
import { isFirstTake, useRoomRecordings } from "../../recordings/useRoomRecordings";
import { MyClips } from "../../speech/MyClips";
import { useSpeech } from "../../speech/useSpeech";
import { SensitivityBadge } from "../../meetings/StatusBadge";
import { useAccessLost } from "../../auth/useAccessLost";
import { useGuest, useMeetingHome } from "../../guest/guestContext";
import { isInstalledApp, showInTab } from "../meetingTabs";
import { DeviceSelect, MicLevel } from "./devices";
import { usePipWindow } from "./pipWindow";
import { RoomRolesContext, useRoleOf, useRoomRoles } from "./roomRoles";
import { playCue, setCueOutput } from "./roomSounds";
import { deviceErrorMessage, roomMessage, sendsRoomMic } from "./roomSupport";
import { useRoomMicStartedToast } from "../../recordings/useRoomMicStartedToast";

/** How long a chat message pops up over the stage while the chat panel is closed. */
const CHAT_TOAST_MS = 6000;

/** ⌘ on a Mac, Ctrl elsewhere — the modifier of the mic and camera shortcuts. */
const IS_MAC = /Mac|iPhone|iPad/.test(navigator.platform);
const MOD = IS_MAC ? "⌘" : "Ctrl";

type PanelId =
  "people" | "speaking" | "agenda" | "notes" | "attendance" | "documents" | "votes" | "chat";

const PANEL_LABEL: Record<PanelId, string> = {
  people: "Người dự",
  speaking: "Phát biểu",
  agenda: "Nội dung họp",
  notes: "Ghi chú",
  attendance: "Điểm danh",
  documents: "Tài liệu",
  votes: "Biểu quyết",
  chat: "Chat",
};

/** On a phone only "Người dự" and "Chat" fit beside the call controls; these go behind ⋯, as in Meet. */
const TUCKED_PANELS: { id: PanelId; icon: IconName }[] = [
  { id: "speaking", icon: "hand" },
  { id: "agenda", icon: "list" },
  { id: "notes", icon: "notes" },
  { id: "attendance", icon: "userCheck" },
  { id: "documents", icon: "fileText" },
  { id: "votes", icon: "vote" },
];

const CHAT_MAX = 1000;

/**
 * Screen sharing only where it can work, as Meet does. Phones and tablets cannot share a screen:
 * Safari on iOS and iPadOS, and Chrome and Firefox on Android, have no getDisplayMedia. A device with
 * only a touch screen is treated the same even when its browser reports the API, so a phone never
 * shows a button that would fail. Watching someone else present still works everywhere.
 */
const TOUCH_ONLY = window.matchMedia("(hover: none) and (pointer: coarse)").matches;
const CAN_SHARE_SCREEN =
  typeof navigator.mediaDevices?.getDisplayMedia === "function" && !TOUCH_ONLY;

const ROLE_ORDER: Record<MeetingRole, number> = { Chair: 0, Secretary: 1, Member: 2, Guest: 3 };

/**
 * Whether the caller's own hand is up (SCRUM-27), for the hand on their own tile. Only their own: the queue names
 * people, not their LiveKit identities, so another tile cannot be matched to a request without guessing by name.
 */
const MyHandContext = createContext(false);

/**
 * Inside the room (SCRUM-41). Everything reads the Room through RoomContext, so the LiveKit hooks
 * re-render on the events they care about. Nothing in here navigates the tab: the side panels are
 * where meeting features live while the call runs (ADR-0011).
 */
export function RoomView({
  room,
  meeting,
  myRole,
  lobbyMic,
  onLeave,
}: {
  room: Room;
  meeting: Meeting | GuestMeeting;
  myRole: MeetingRole;
  /** The mic as the lobby left it, for the room mic of a hybrid meeting's Secretary to open on joining (ADR-0072). */
  lobbyMic?: LobbyMic;
  onLeave: () => Promise<void>;
}) {
  // The role the room was joined with holds only until the roster says otherwise (UC-43).
  const roleOf = useRoomRoles(meeting.id);
  const currentRole = roleOf(room.localParticipant) ?? myRole;
  useRoomMicStartedToast(meeting.id, currentRole === "Secretary");
  // Register to Speak (SCRUM-27): the raise-hand button, the "Đến lượt bạn" banner, the Chair's alerts, the panel and
  // the hand on the caller's own tile share one read.
  const speaking = useSpeaking(meeting.id);

  return (
    <RoomContext.Provider value={room}>
      <RoomRolesContext.Provider value={roleOf}>
        <MyHandContext.Provider value={speaking.mine !== null}>
          <RoomLayout
            room={room}
            meeting={meeting}
            myRole={currentRole}
            speaking={speaking}
            lobbyMic={lobbyMic}
            onLeave={onLeave}
          />
        </MyHandContext.Provider>
      </RoomRolesContext.Provider>
      <RoomAudioRenderer />
    </RoomContext.Provider>
  );
}

function RoomLayout({
  room,
  meeting,
  myRole,
  speaking,
  lobbyMic,
  onLeave,
}: {
  room: Room;
  meeting: Meeting | GuestMeeting;
  myRole: MeetingRole;
  speaking: Speaking;
  lobbyMic?: LobbyMic;
  onLeave: () => Promise<void>;
}) {
  // As in Meet, the stage starts with the whole width; the panels open on demand.
  const [chosenPanel, setPanel] = useState<PanelId | null>(null);
  // The Secretary's notes (SCRUM-30) are the Chair's and the Secretary's; the panel closes if the role is taken away.
  const takesNotes = myRole === "Chair" || myRole === "Secretary";
  const panel = chosenPanel === "notes" && !takesNotes ? null : chosenPanel;
  const tucked = takesNotes ? TUCKED_PANELS : TUCKED_PANELS.filter((item) => item.id !== "notes");
  const [confirmingLeave, setConfirmingLeave] = useState(false);
  const [reconnecting, setReconnecting] = useState(false);
  const participants = useParticipants();
  const chat = useChat();
  const [seenMessages, setSeenMessages] = useState(0);
  const unread = panel === "chat" ? 0 : chat.chatMessages.length - seenMessages;
  // Someone else's newest message the reader has not seen pops up over the stage while the chat is closed (team
  // meeting 19/11), until it times out, is closed, or the chat opens.
  const [hiddenToast, setHiddenToast] = useState<string | null>(null);
  const incoming =
    panel === "chat"
      ? undefined
      : chat.chatMessages.slice(seenMessages).findLast((m) => !m.from?.isLocal);
  const chatToast = incoming && incoming.id !== hiddenToast ? incoming : undefined;
  const toast = useToast();
  const selfMuting = useRef(false);
  const { isMicrophoneEnabled, isCameraEnabled, isScreenShareEnabled, localParticipant } =
    useLocalParticipant();
  const screenShares = useTracks([Track.Source.ScreenShare], { onlySubscribed: false });
  // One presenter at a time. A share the server muted to enforce that is still published for a
  // moment, so it is skipped; if two overlap briefly, the one who started last is shown.
  const presenter = screenShares.filter((t) => t.publication && !t.publication.isMuted).at(-1);
  const [cameraBusy, setCameraBusy] = useState(false);
  const floating = usePipWindow();
  const tray = useDeviceTray();
  const micTrack = localParticipant.getTrackPublication(Track.Source.Microphone)?.audioTrack;
  const guest = useGuest();
  const home = useMeetingHome(meeting.id);
  const queued = speaking.data?.canManage
    ? speaking.data.requests.filter((r) => r.status === "Queued").length
    : 0;
  useRaisedHandAlerts(speaking, panel === "speaking");
  const roomMic = useRoomMicInCall(room, meeting, myRole, lobbyMic);
  // The one switch: the room mic for a hybrid meeting's Secretary, the call's own mic for everyone else.
  const micOn = roomMic ? roomMic.on : isMicrophoneEnabled;
  const roomMicRef = useRef(roomMic);
  useEffect(() => {
    roomMicRef.current = roomMic;
  });

  // Closing the tab while connected asks first; the browser shows its own wording. Once "Rời phòng" has hung up,
  // the tab closes itself without asking.
  useBeforeUnload((event) => {
    if (room.state !== ConnectionState.Disconnected) event.preventDefault();
  });

  useEffect(() => {
    const onReconnecting = () => setReconnecting(true);
    const onReconnected = () => setReconnecting(false);
    // A microphone that goes muted without the user clicking was muted by the chair.
    const onMuted = (publication: TrackPublication, participant: Participant) => {
      if (
        participant.isLocal &&
        publication.source === Track.Source.Microphone &&
        !selfMuting.current
      ) {
        toast.show(roomMessage.mutedByChair, "info");
        // ADR-0085: a hybrid meeting's Secretary has one mic. Muted in the call is off: the room mic stops too, its take
        // is saved, and the button says off rather than on over a muted call.
        if (roomMicStopsOnMute(false)) roomMicRef.current?.stop();
      }
    };
    // Someone else started presenting while I am: step aside (SCRUM-43). The server mutes the
    // older share as well, for a client that does not do this.
    const onPublished = (publication: TrackPublication, participant: Participant) => {
      if (publication.source !== Track.Source.ScreenShare || participant.isLocal) return;
      if (!room.localParticipant.isScreenShareEnabled) return;
      void room.localParticipant.setScreenShareEnabled(false);
      toast.show(roomMessage.shareTakenOver(participant.name || "Người khác"), "info");
    };
    room.on(RoomEvent.TrackPublished, onPublished);
    room.on(RoomEvent.Reconnecting, onReconnecting);
    room.on(RoomEvent.Reconnected, onReconnected);
    room.on(RoomEvent.TrackMuted, onMuted);
    return () => {
      room.off(RoomEvent.TrackPublished, onPublished);
      room.off(RoomEvent.Reconnecting, onReconnecting);
      room.off(RoomEvent.Reconnected, onReconnected);
      room.off(RoomEvent.TrackMuted, onMuted);
    };
  }, [room, toast]);

  // Google Meet's cues (Hải 20/11): a chime when someone joins and when someone starts presenting. Never for oneself,
  // for the people already here when one arrives, or for the roster LiveKit replays while it reconnects.
  useEffect(() => {
    const quietUntil = { at: Date.now() + 2000 };
    const quiet = () => Date.now() < quietUntil.at;
    setCueOutput(room.getActiveDevice("audiooutput"));
    const onJoined = () => {
      if (!quiet()) playCue("join");
    };
    const onShare = (publication: TrackPublication, participant: Participant) => {
      if (publication.source === Track.Source.ScreenShare && !participant.isLocal && !quiet())
        playCue("share");
    };
    const onReconnecting = () => {
      quietUntil.at = Number.POSITIVE_INFINITY;
    };
    const onReconnected = () => {
      quietUntil.at = Date.now() + 3000;
    };
    const onDevice = (kind: MediaDeviceKind, deviceId: string) => {
      if (kind === "audiooutput") setCueOutput(deviceId);
    };
    room.on(RoomEvent.ParticipantConnected, onJoined);
    room.on(RoomEvent.TrackPublished, onShare);
    room.on(RoomEvent.Reconnecting, onReconnecting);
    room.on(RoomEvent.Reconnected, onReconnected);
    room.on(RoomEvent.ActiveDeviceChanged, onDevice);
    return () => {
      room.off(RoomEvent.ParticipantConnected, onJoined);
      room.off(RoomEvent.TrackPublished, onShare);
      room.off(RoomEvent.Reconnecting, onReconnecting);
      room.off(RoomEvent.Reconnected, onReconnected);
      room.off(RoomEvent.ActiveDeviceChanged, onDevice);
    };
  }, [room]);

  // Each new pop-up chimes once (the cue itself spaces a burst out) and stays a few seconds.
  const chatToastId = chatToast?.id;
  useEffect(() => {
    if (!chatToastId) return;
    playCue("chat");
    const timer = window.setTimeout(() => setHiddenToast(chatToastId), CHAT_TOAST_MS);
    return () => window.clearTimeout(timer);
  }, [chatToastId]);

  // Meet's shortcuts: ⌘/Ctrl + D for the microphone, ⌘/Ctrl + E for the camera. They override the
  // browser's own (bookmark, search bar) only while in the room.
  const shortcuts = useRef({ mic: () => {}, camera: () => {} });
  useEffect(() => {
    shortcuts.current = { mic: () => void toggleMic(), camera: () => void toggleCamera() };
  });
  useEffect(() => {
    const onKey = (event: globalThis.KeyboardEvent) => {
      if (!(IS_MAC ? event.metaKey : event.ctrlKey) || event.altKey || event.shiftKey) return;
      const key = event.key.toLowerCase();
      if (key !== "d" && key !== "e") return;
      event.preventDefault();
      if (key === "d") shortcuts.current.mic();
      else shortcuts.current.camera();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  function togglePanel(id: PanelId) {
    if (panel === "chat") setSeenMessages(chat.chatMessages.length);
    setPanel((current) => (current === id ? null : id));
  }

  async function toggleMic() {
    if (roomMic) {
      roomMic.toggle();
      return;
    }
    selfMuting.current = true;
    try {
      await localParticipant.setMicrophoneEnabled(!isMicrophoneEnabled);
    } catch (err) {
      toast.show(deviceErrorMessage(err, "micro"), "error");
    } finally {
      selfMuting.current = false;
    }
  }

  /** The microphone to a given state: a turn to speak turns it on when it starts and off when it ends (Lộc 30/11/2026). */
  async function setMic(on: boolean) {
    if (micOn !== on) await toggleMic();
  }

  /** Camera on or off without leaving the call (SCRUM-42): the track is muted, not the call redone. */
  async function toggleCamera() {
    setCameraBusy(true);
    try {
      await localParticipant.setCameraEnabled(!isCameraEnabled);
    } catch (err) {
      toast.show(deviceErrorMessage(err, "camera"), "error");
    } finally {
      setCameraBusy(false);
    }
  }

  /**
   * Straight to the browser's own picker, like Meet or Discord: it already shows what will be shared.
   * Cancelling it is not an error worth telling anyone about.
   */
  async function startScreenShare() {
    try {
      await localParticipant.setScreenShareEnabled(true, {
        audio: true,
        // The room's own tab is offered too: presenting a TrustCabinet screen is common.
        selfBrowserSurface: "include",
        surfaceSwitching: "include",
        contentHint: "detail",
      });
    } catch (err) {
      if (err instanceof Error && err.name === "NotAllowedError") return;
      toast.show(roomMessage.shareFailed, "error");
    }
  }

  function toggleScreenShare() {
    if (isScreenShareEnabled) void localParticipant.setScreenShareEnabled(false);
    else void startScreenShare();
  }

  const sensitivity = "sensitivity" in meeting ? meeting.sensitivity : null;
  const restricted = sensitivity === "Secret";

  return (
    <div className={`room${panel ? " room-with-panel" : ""}`}>
      {/* One line, as the meeting page's own heading: the way to the meeting page, the title, then how many are here
          and how sensitive it is. The meeting page has a tab of its own (PO, 2026-11-19): going there keeps this call
          on, so nothing asks. A browser that blocks the tab can only show the page here, which leaves the call: that
          asks first, like "Rời phòng". */}
      <header className="room-header">
        <button
          type="button"
          className="room-back"
          aria-label="Trang cuộc họp"
          data-tooltip={
            isInstalledApp()
              ? "Rời phòng, về trang cuộc họp"
              : "Mở trang cuộc họp, vẫn ở trong phòng"
          }
          onClick={() => {
            if (!showInTab(home)) setConfirmingLeave(true);
          }}
        >
          <Icon name="chevronLeft" size={20} />
          <span className="room-back-label">Trang cuộc họp</span>
        </button>
        <h1 className="room-title">{meeting.title}</h1>
        <span className="room-count">
          <Icon name="users" size={13} />
          {participants.length}
          <span className="room-count-label">người trong phòng</span>
        </span>
        {restricted && sensitivity && <SensitivityBadge sensitivity={sensitivity} />}
        {/* SCRUM-109, SCRUM-129: a member's and a guest's own mic alike; a guest confirmed the notice to get here. */}
        {roomMic?.on && (
          <span className="room-recording is-static">
            <Icon name="mic" size={13} />
            <span className="room-recording-long">Đang ghi cả phòng</span>
            <span className="room-recording-short" aria-hidden="true">
              Đang ghi
            </span>
          </span>
        )}
        {/* The room mic's sound is the room take already: the Secretary's own sentences are not captured again. */}
        <SpeechCapture
          meeting={meeting}
          micOn={roomMic ? false : isMicrophoneEnabled}
          deviceId={room.getActiveDevice("audioinput")}
          identity={localParticipant.identity}
          asGuest={guest !== null}
        />
      </header>

      {reconnecting && (
        <div className="room-banner" role="status">
          {roomMessage.reconnecting}
        </div>
      )}
      <StartAudioBanner />
      <TurnBanner meetingId={meeting.id} speaking={speaking} onTurn={(on) => void setMic(on)} />

      <div className="room-body">
        {/* Floats over the top of the stage, below whatever banners show (MSG333 reconnecting, start audio, your
            turn), so it never hides one of them. */}
        <VoteOpenedNotice
          meetingId={meeting.id}
          panelOpen={panel === "votes"}
          onShow={() => {
            if (panel === "chat") setSeenMessages(chat.chatMessages.length);
            setPanel("votes");
          }}
        />
        {chatToast && (
          <div className="room-chat-toast" role="status">
            <button
              type="button"
              className="room-chat-toast-open"
              data-tooltip="Mở Chat"
              onClick={() => togglePanel("chat")}
            >
              <Icon name="messageSquare" size={18} />
              <strong>{chatToast.from?.name || "Người dự"}</strong>
              <span>{chatToast.message}</span>
            </button>
            <button
              type="button"
              className="icon-button icon-button-sm"
              aria-label="Đóng"
              data-tooltip="Đóng"
              onClick={() => setHiddenToast(chatToast.id)}
            >
              <Icon name="x" size={16} />
            </button>
          </div>
        )}
        <main className="room-stage" aria-label="Người trong phòng">
          {floating.pip ? (
            // As in Meet: while the call lives in the floating window, the stage says so instead of
            // playing every video twice, and offers to bring it back.
            <section className="room-elsewhere" aria-label="Cuộc họp đang ở cửa sổ nổi">
              <Icon name="pictureInPicture" size={40} />
              <h2>Cuộc họp đang ở cửa sổ nổi</h2>
              <p>Bạn vẫn đang trong phòng và có thể làm việc khác ở tab hoặc ứng dụng khác.</p>
              <button type="button" className="btn btn-primary" onClick={floating.close}>
                Đưa cuộc họp về cửa sổ này
              </button>
            </section>
          ) : presenter ? (
            <div className="room-presenting">
              {/* Like Meet, the presenter sees their own share too, to know what everyone sees. */}
              <figure className="room-screen">
                <VideoTrack trackRef={presenter} className="room-screen-video" />
                <figcaption className="room-tile-name">
                  <Icon name="monitor" size={14} />
                  <span>
                    {presenter.participant.isLocal
                      ? "Bạn đang trình bày cho mọi người"
                      : `${presenter.participant.name || "Người dự"} đang trình bày`}
                  </span>
                </figcaption>
              </figure>
              <div className="room-filmstrip">
                <ParticipantGrid compact />
              </div>
            </div>
          ) : (
            <ParticipantGrid />
          )}
        </main>

        {panel && (
          <aside className="room-panel" aria-label={PANEL_LABEL[panel]}>
            {panel === "people" ? (
              <ParticipantsPanel
                meetingId={meeting.id}
                participants={participants}
                isChair={myRole === "Chair"}
              />
            ) : panel === "speaking" ? (
              <SpeakingPanel
                meetingId={meeting.id}
                speaking={speaking}
                onTurn={(on) => void setMic(on)}
              />
            ) : panel === "agenda" ? (
              <AgendaPanel meetingId={meeting.id} variant="room" />
            ) : panel === "notes" ? (
              <NotesPanel meetingId={meeting.id} variant="room" />
            ) : panel === "attendance" ? (
              <AttendancePanel meetingId={meeting.id} />
            ) : panel === "documents" ? (
              <DocumentsPanel meeting={meeting} variant="room" onMeetingStale={guest?.recheck} />
            ) : panel === "votes" ? (
              <VotingPanel meetingId={meeting.id} variant="room" />
            ) : (
              <ChatPanel messages={chat.chatMessages} send={chat.send} isSending={chat.isSending} />
            )}
          </aside>
        )}
      </div>

      {/* Laid out like Google Meet: the call controls centred, the panels on the right, icons only
          with a tooltip — the label stays the button's accessible name. */}
      <footer className="room-controls">
        <div className="room-controls-spacer" aria-hidden="true" />
        <div
          className={`room-controls-main${tray.open ? " is-open" : ""}`}
          ref={tray.panelRef}
          onPointerEnter={tray.onPanelEnter}
          onPointerMove={tray.onPanelMove}
          onPointerLeave={tray.onPanelLeave}
        >
          {/* Stays rendered while the panel closes, so it can fade out with it. */}
          <div
            className="room-tray"
            ref={tray.trayRef}
            id={tray.id}
            inert={!tray.open}
            {...(tray.shown && {
              role: "group",
              "aria-label": tray.shown === "audio" ? "Cài đặt âm thanh" : "Cài đặt video",
            })}
          >
            {tray.shown === "audio" && (
              <>
                <DeviceSelect
                  key="audioinput"
                  kind="audioinput"
                  icon="mic"
                  title="Micro"
                  pick={roomMic?.pick}
                />
                <DeviceSelect key="audiooutput" kind="audiooutput" icon="volume" title="Loa" />
              </>
            )}
            {tray.shown === "video" && (
              <DeviceSelect key="videoinput" kind="videoinput" icon="video" title="Camera" />
            )}
          </div>
          <div className="room-controls-row" ref={tray.rowRef}>
            <DeviceSplit
              label="Cài đặt âm thanh"
              open={tray.open === "audio"}
              trayId={tray.id}
              onToggle={(event) => tray.toggle("audio", event)}
              onArrowEnter={(event) => tray.onArrowEnter("audio", event)}
              onArrowLeave={tray.onArrowLeave}
              level={micOn && micTrack ? <MicLevel track={micTrack} /> : undefined}
            >
              <ControlButton
                icon={micOn ? "mic" : "micOff"}
                label={
                  roomMic
                    ? micOn
                      ? "Tắt mic phòng"
                      : "Bật mic phòng"
                    : micOn
                      ? "Tắt micro"
                      : "Bật micro"
                }
                shortcut={`${MOD} + D`}
                off={!micOn}
                disabled={roomMic?.busy}
                onClick={() => void toggleMic()}
              />
            </DeviceSplit>
            <DeviceSplit
              label="Cài đặt video"
              open={tray.open === "video"}
              trayId={tray.id}
              onToggle={(event) => tray.toggle("video", event)}
              onArrowEnter={(event) => tray.onArrowEnter("video", event)}
              onArrowLeave={tray.onArrowLeave}
            >
              <ControlButton
                icon={isCameraEnabled ? "video" : "videoOff"}
                label={isCameraEnabled ? "Tắt camera" : "Bật camera"}
                shortcut={`${MOD} + E`}
                off={!isCameraEnabled}
                disabled={cameraBusy}
                onClick={() => void toggleCamera()}
              />
            </DeviceSplit>
            {CAN_SHARE_SCREEN && (
              <ControlButton
                icon="monitor"
                label={isScreenShareEnabled ? "Dừng chia sẻ" : "Chia sẻ màn hình"}
                active={isScreenShareEnabled}
                onClick={toggleScreenShare}
              />
            )}
            {/* In the panel, as Meet keeps picture-in-picture among the call controls. */}
            {floating.supported && (
              <ControlButton
                icon="pictureInPicture"
                label={floating.pip ? "Đóng cửa sổ nổi" : "Mở cửa sổ nổi"}
                className="room-control-pip"
                active={floating.pip !== null}
                onClick={() => (floating.pip ? floating.close() : void floating.open())}
              />
            )}
            <HandButton
              meetingId={meeting.id}
              speaking={speaking}
              onTurn={(on) => void setMic(on)}
            />
            <ControlButton
              icon="phoneOff"
              label="Rời phòng"
              leave
              onClick={() => setConfirmingLeave(true)}
            />
          </div>
        </div>
        <div className="room-controls-side">
          <ControlButton
            icon="users"
            label="Người dự"
            side
            active={panel === "people"}
            onClick={() => togglePanel("people")}
          />
          {tucked.map((item) => (
            <ControlButton
              key={item.id}
              icon={item.icon}
              label={PANEL_LABEL[item.id]}
              side
              className="room-control-tucked"
              active={panel === item.id}
              // The Chair sees how many hands wait, as the chat shows unread messages.
              badge={item.id === "speaking" && queued > 0 ? queued : undefined}
              onClick={() => togglePanel(item.id)}
            />
          ))}
          <MorePanels
            panel={panel}
            panels={tucked}
            badge={queued > 0 ? queued : undefined}
            onPick={togglePanel}
          />
          <ControlButton
            icon="messageSquare"
            label="Chat"
            side
            active={panel === "chat"}
            badge={unread > 0 ? unread : undefined}
            onClick={() => togglePanel("chat")}
          />
        </div>
      </footer>

      {floating.pip &&
        createPortal(
          <PipView
            presenter={presenter}
            mic={{ on: micOn, toggle: () => void toggleMic() }}
            camera={{ on: isCameraEnabled, busy: cameraBusy, toggle: () => void toggleCamera() }}
            share={{ on: isScreenShareEnabled, toggle: toggleScreenShare }}
            onLeave={() => void onLeave()}
          />,
          floating.pip.document.body,
        )}

      {roomMic?.asking && (
        <ConsentDialog
          consent={{ kind: "record" }}
          purpose={roomMic.purpose}
          onPurpose={roomMic.setPurpose}
          onClose={roomMic.cancel}
          onConfirm={roomMic.confirm}
        />
      )}

      {confirmingLeave && (
        <ConfirmDialog
          title="Rời phòng họp"
          confirmLabel="Rời phòng"
          pendingLabel="Đang rời phòng…"
          cancelLabel="Ở lại"
          tone="danger"
          onConfirm={onLeave}
          onClose={() => setConfirmingLeave(false)}
        >
          Cuộc họp vẫn tiếp tục với những người khác. Bạn có thể vào lại khi cuộc họp còn đang diễn
          ra.
        </ConfirmDialog>
      )}
    </div>
  );
}

/** The lobby's mic switch and the mic picked there. */
export interface LobbyMic {
  on: boolean;
  deviceId?: string;
}

/**
 * ADR-0072 — a hybrid meeting's Secretary sits in the room: their call mic is the room mic. One switch opens it as the
 * room take (ADR-0041, with the notice before the meeting's first take) and sends a copy of the same sound into the
 * call, so the people online hear the room with no second mic and no second recording. The mic itself is held above
 * the routes, so it outlives this screen: back on the meeting page in this tab it is still on. Null for everyone else.
 */
function useRoomMicInCall(
  room: Room,
  meeting: Meeting | GuestMeeting,
  role: MeetingRole,
  lobbyMic: LobbyMic | undefined,
) {
  const toast = useToast();
  const sends = sendsRoomMic(meeting, role);
  const recordings = useRoomRecordings(meeting.id, sends);
  const held = useHeldRoomMic(meeting.id, undefined, recordings.reload);
  const mic = sends ? held : null;
  const [asking, setAsking] = useState(false);
  const [deviceId, setDeviceId] = useState<string | undefined>(
    () => lobbyMic?.deviceId || undefined,
  );
  const { localParticipant } = room;

  const phase = mic?.phase ?? "off";
  const toggle = () => {
    if (!mic) return;
    if (phase === "on") mic.stop();
    else if (phase !== "off") return;
    // A take this laptop kept from a tab cut off goes on, as the floating card's "Ghi tiếp". The call room takes the
    // mic over from another tab of this browser that still holds it (ADR-0085).
    else if (mic.unfinished) mic.resumeUnfinished(deviceId, true);
    else if (isFirstTake(recordings.list)) setAsking(true);
    else mic.start(false, deviceId, true);
  };

  // Joined with the lobby's mic on: the room mic opens, once the recordings tell whether the notice is due.
  const opened = useRef(false);
  const toggleRef = useRef(toggle);
  useEffect(() => {
    toggleRef.current = toggle;
  });
  const ready = mic !== null && recordings.list !== null;
  useEffect(() => {
    if (opened.current || !ready) return;
    opened.current = true;
    if (lobbyMic?.on && phase === "off") toggleRef.current();
  }, [ready, lobbyMic?.on, phase]);

  // What went wrong, or why the mic stopped on its own, as the floating card would say it.
  const error = mic?.error;
  const notice = mic?.notice;
  useEffect(() => {
    if (error) toast.show(error, "error");
  }, [error, toast]);
  useEffect(() => {
    if (notice) toast.show(notice, "info");
  }, [notice, toast]);

  // A copy of the room mic is the Secretary's microphone in the call while it is on. The copy is the call's to stop;
  // the room take keeps the original.
  const track = phase === "on" ? (mic?.track ?? null) : null;
  useEffect(() => {
    if (!track) return;
    const sent = track.clone();
    let gone = false;
    localParticipant.publishTrack(sent, { source: Track.Source.Microphone, name: "room-mic" }).then(
      () => {
        if (gone) void localParticipant.unpublishTrack(sent).catch(() => undefined);
      },
      (failure: unknown) => {
        sent.stop();
        if (!gone) toast.show(deviceErrorMessage(failure, "micro"), "error");
      },
    );
    return () => {
      gone = true;
      void localParticipant.unpublishTrack(sent).catch(() => undefined);
      sent.stop();
    };
  }, [track, localParticipant, toast]);

  if (!mic) return null;
  return {
    on: phase === "on",
    busy: phase === "starting" || phase === "saving",
    toggle,
    asking,
    purpose: mic.purpose,
    setPurpose: mic.setPurpose,
    cancel: () => setAsking(false),
    confirm: () => {
      setAsking(false);
      mic.start(true, deviceId, true);
    },
    /** Off without the switch: the chair muted the Secretary in the call (ADR-0085). */
    stop: mic.stop,
    /** The mic picked in the call's audio settings: the room mic switches to it, and the take goes on. */
    pick: {
      activeId: deviceId,
      onPick: (id: string) => {
        setDeviceId(id);
        if (phase === "on") mic.switchDevice(id);
      },
    },
  };
}

/**
 * SCRUM-109, ADR-0040: what this person says goes into the per-mic record while their call mic is on. The call's mic
 * is the one switch: muted, nobody hears them and nothing is written down. Everyone was told before joining.
 * A guest (SCRUM-129) is captured the same way, after confirming the recording notice to join: the server sends them
 * only their own sentences, and they have no meeting record to open.
 */
function SpeechCapture({
  meeting,
  micOn,
  deviceId,
  identity,
  asGuest,
}: {
  meeting: Meeting | GuestMeeting;
  micOn: boolean;
  deviceId: string | undefined;
  identity: string;
  asGuest: boolean;
}) {
  const speech = useSpeech(meeting.id, { micOn, deviceId });
  const [myClips, setMyClips] = useState(false);
  const failedClips = speech.capture.refused + speech.capture.retrying;

  return (
    <>
      {speech.capture.state === "elsewhere" && speech.capturing ? (
        // Two tabs of one person would write every sentence twice: one records, this one can take over.
        <button type="button" className="room-recording" onClick={speech.capture.takeOver}>
          <Icon name="mic" size={13} />
          <span className="room-recording-long">Đang ghi ở tab khác · Ghi ở đây</span>
          <span className="room-recording-short" aria-hidden="true">
            Ghi ở đây
          </span>
        </button>
      ) : speech.capture.state === 'error' && speech.capturing ? (
        // The call carries the voice but the sentence tap could not open the mic: saying "Đang ghi" here hid that
        // nothing reached the record (team test 02/12/2026). Tapping opens it again.
        <button
          type="button"
          className="room-recording is-error"
          onClick={speech.capture.takeOver}
          data-tooltip={`${speech.capture.error ?? 'Không mở được micro.'} Bấm để thử lại.`}
        >
          <Icon name="alertCircle" size={13} />
          <span className="room-recording-long">Chưa ghi được lời bạn · Thử lại</span>
          <span className="room-recording-short" aria-hidden="true">
            Chưa ghi · Thử lại
          </span>
        </button>
      ) : (
        (speech.capturing || failedClips > 0) && (
          <button
            type="button"
            className="room-recording"
            onClick={() => setMyClips(true)}
            data-tooltip="Ghi âm của tôi"
          >
            <Icon name={speech.capturing ? "mic" : "alertCircle"} size={13} />
            {/* A phone's header has no room for the whole sentence; the dot says the rest. */}
            <span className="room-recording-long">
              {speech.capturing ? "Đang ghi lời bạn" : "Chưa gửi hết lời bạn"}
            </span>
            <span className="room-recording-short" aria-hidden="true">
              {speech.capturing ? "Đang ghi" : "Chưa gửi"}
            </span>
            {failedClips > 0 && <span className="room-recording-badge">{failedClips}</span>}
          </button>
        )
      )}
      {myClips && (
        <MyClips
          clips={asGuest ? speech.clips : speech.clips.filter((c) => c.speakerId === identity)}
          pending={speech.capture.pending}
          startedAt={"actualStartedAt" in meeting ? meeting.actualStartedAt : null}
          recordHref={asGuest ? undefined : `${routes.meeting(meeting.id)}?tab=recordings`}
          onClose={() => setMyClips(false)}
          onChanged={speech.reload}
        />
      )}
    </>
  );
}

/**
 * The floating window's content, like Meet's: whoever is presenting (or the person talking, or the
 * first camera), your own camera in a corner, and the four controls that matter while you are in
 * another tab. Leaving from here leaves at once — there is no main window in view to confirm in.
 */
function PipView({
  presenter,
  mic,
  camera,
  share,
  onLeave,
}: {
  presenter: TrackReferenceOrPlaceholder | undefined;
  mic: { on: boolean; toggle: () => void };
  camera: { on: boolean; busy: boolean; toggle: () => void };
  share: { on: boolean; toggle: () => void };
  onLeave: () => void;
}) {
  const cameras = useTracks([{ source: Track.Source.Camera, withPlaceholder: true }], {
    onlySubscribed: false,
  });
  const speakers = useSpeakingParticipants();
  const self = cameras.find((t) => t.participant.isLocal);
  const others = cameras.filter((t) => !t.participant.isLocal);
  const speaking = others.find((t) => speakers.some((p) => p.identity === t.participant.identity));
  // Alone in the room, Meet fills the window with your own tile (camera, or your initials) rather than a sentence.
  const main = speaking ?? others[0] ?? self;

  return (
    <div className="room room-pip">
      {presenter && isTrackReference(presenter) && (
        <p className="room-pip-bar">
          <Icon name="monitor" size={14} />
          <span>
            {presenter.participant.isLocal
              ? `${presenter.participant.name || "Bạn"} (Bạn, đang trình bày)`
              : `${presenter.participant.name || "Người dự"} đang trình bày`}
          </span>
        </p>
      )}
      <div className="room-pip-stage">
        {presenter && isTrackReference(presenter) ? (
          <figure className="room-screen">
            <VideoTrack trackRef={presenter} className="room-screen-video" />
          </figure>
        ) : main ? (
          <ParticipantTile trackRef={main} />
        ) : null}
        {self && ((presenter && isTrackReference(presenter)) || main !== self) && (
          <div className="room-pip-self">
            <ParticipantTile trackRef={self} />
          </div>
        )}
      </div>
      <div className="room-pip-controls">
        <ControlButton
          icon={mic.on ? "mic" : "micOff"}
          label={mic.on ? "Tắt micro" : "Bật micro"}
          off={!mic.on}
          onClick={mic.toggle}
        />
        <ControlButton
          icon={camera.on ? "video" : "videoOff"}
          label={camera.on ? "Tắt camera" : "Bật camera"}
          off={!camera.on}
          disabled={camera.busy}
          onClick={camera.toggle}
        />
        <ControlButton
          icon="monitor"
          label={share.on ? "Dừng chia sẻ" : "Chia sẻ màn hình"}
          active={share.on}
          onClick={share.toggle}
        />
        <ControlButton icon="phoneOff" label="Rời phòng" leave onClick={onLeave} />
      </div>
    </div>
  );
}

/**
 * ⋯ on a phone (hidden by CSS on wider screens): a menu of the panels that do not fit on the bar.
 * Lit while one of them is open, like the buttons it stands in for.
 */
function MorePanels({
  panel,
  panels,
  badge,
  onPick,
}: {
  panel: PanelId | null;
  panels: { id: PanelId; icon: IconName }[];
  /** Hands waiting for the Chair (SCRUM-27), which a phone would otherwise hide behind ⋯. */
  badge?: number;
  onPick: (id: PanelId) => void;
}) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const menuId = useId();

  useEffect(() => {
    if (!open) return;
    root.current?.querySelector<HTMLElement>('[role="menuitem"]')?.focus();
    const onDown = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    // A menu's keys (WAI-ARIA menu pattern): arrows move through the items and wrap, Home and End
    // jump to the ends, Escape closes and hands focus back to ⋯.
    const onKey = (event: globalThis.KeyboardEvent) => {
      if (event.key === "Escape") {
        setOpen(false);
        root.current?.querySelector<HTMLElement>("button")?.focus();
        return;
      }
      const items = [...(root.current?.querySelectorAll<HTMLElement>('[role="menuitem"]') ?? [])];
      const at = items.indexOf(document.activeElement as HTMLElement);
      const next =
        event.key === "ArrowDown"
          ? (at + 1) % items.length
          : event.key === "ArrowUp"
            ? (at - 1 + items.length) % items.length
            : event.key === "Home"
              ? 0
              : event.key === "End"
                ? items.length - 1
                : -1;
      if (next < 0) return;
      event.preventDefault();
      items[next]?.focus();
    };
    document.addEventListener("pointerdown", onDown);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onDown);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  const lit = panels.some((item) => item.id === panel);
  return (
    <div className="room-more" ref={root}>
      <button
        type="button"
        className={`room-control room-control-side${lit ? " room-control-active" : ""}`}
        aria-label="Thêm"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        onClick={() => setOpen(!open)}
      >
        <Icon name="more" size={20} />
        {badge !== undefined && <span className="room-badge">{badge > 99 ? "99+" : badge}</span>}
      </button>
      {open && (
        <div className="room-select-menu room-more-menu" role="menu" id={menuId} aria-label="Thêm">
          {panels.map((item) => (
            <button
              key={item.id}
              type="button"
              role="menuitem"
              className={`room-select-item${panel === item.id ? " is-active" : ""}`}
              onClick={() => {
                setOpen(false);
                onPick(item.id);
              }}
            >
              <Icon name={item.icon} size={18} />
              <span className="room-select-text">{PANEL_LABEL[item.id]}</span>
            </button>
          ))}
        </div>
      )}
    </div>
  );
}

function ControlButton({
  icon,
  label,
  onClick,
  off = false,
  active = false,
  disabled = false,
  side = false,
  leave = false,
  className = "",
  shortcut,
  badge,
}: {
  icon: IconName;
  label: string;
  onClick: () => void;
  /** A device the user switched off: red, as in every call app. */
  off?: boolean;
  /** A share or an open panel. */
  active?: boolean;
  disabled?: boolean;
  /** A panel toggle on the right: flat until hovered or open. */
  side?: boolean;
  leave?: boolean;
  className?: string;
  /** A keyboard shortcut shown in the tooltip, as Meet does ("Tắt micro (⌘ + D)"). */
  shortcut?: string;
  badge?: number;
}) {
  const variant = leave
    ? " room-control-leave"
    : off
      ? " room-control-off"
      : active
        ? " room-control-active"
        : "";
  return (
    <button
      type="button"
      disabled={disabled}
      className={`room-control${side ? " room-control-side" : ""}${variant} ${className}`.trimEnd()}
      aria-label={label}
      aria-keyshortcuts={shortcut ? shortcut.replace(" + ", "+").replace("⌘", "Meta") : undefined}
      aria-pressed={
        side || icon === "monitor" || icon === "pictureInPicture" || icon === "hand"
          ? active
          : undefined
      }
      onClick={onClick}
    >
      <Icon name={icon} size={20} />
      <span className="room-control-tip" aria-hidden="true">
        {shortcut ? `${label} (${shortcut})` : label}
      </span>
      {badge !== undefined && <span className="room-badge">{badge > 99 ? "99+" : badge}</span>}
    </button>
  );
}

/** Browsers block audio until the user interacts with the page; this is that interaction. */
function StartAudioBanner() {
  const { canPlayAudio, startAudio } = useAudioPlayback();
  if (canPlayAudio) return null;
  return (
    <div className="room-banner room-banner-action" role="status">
      <span>{roomMessage.audioBlocked}</span>
      <button type="button" className="btn btn-primary btn-sm" onClick={() => void startAudio()}>
        <Icon name="volume" size={16} />
        Bấm để nghe mọi người
      </button>
    </div>
  );
}

/**
 * Raise or lower one's hand from the call controls, as in Meet (SCRUM-27, UC-50 step 1, AF-1). During one's own turn
 * the same button closes it (step 7), and the microphone goes off with it. It waits for the first read of the queue:
 * the server records someone as in the room only once LiveKit reports them joined, so a click in the first seconds can
 * still answer MSG458, said in a toast.
 */
function HandButton({
  meetingId,
  speaking,
  onTurn,
}: {
  meetingId: string;
  speaking: Speaking;
  onTurn: (on: boolean) => void;
}) {
  const { data, mine, pending, run } = speaking;
  if (!data || data.meetingStatus !== "InProgress") return null;
  const label = !mine ? "Giơ tay" : mine.status === "Speaking" ? "Kết thúc phát biểu" : "Hạ tay";
  return (
    <ControlButton
      icon="hand"
      label={label}
      className="room-control-hand"
      active={mine !== null}
      disabled={pending}
      onClick={() => {
        if (!mine) void run(() => raiseHand(meetingId));
        else if (mine.status === "Speaking") void finishTurn(speaking, meetingId, mine.id, onTurn);
        else void run(() => lowerHand(meetingId, mine.id));
      }}
    />
  );
}

/**
 * Under the title bar while the turn is the caller's (UC-50 steps 5–7): "Đến lượt bạn" with the start of the turn
 * while the Chair's invitation waits, then "Bạn đang phát biểu" with its end, so ending a turn never means opening the
 * Phát biểu panel.
 */
function TurnBanner({
  meetingId,
  speaking,
  onTurn,
}: {
  meetingId: string;
  speaking: Speaking;
  onTurn: (on: boolean) => void;
}) {
  const { mine, pending } = speaking;
  if (mine?.status === "Invited")
    return (
      <div className="room-banner room-banner-turn" role="status">
        <Icon name="hand" size={18} />
        <strong>Đến lượt bạn phát biểu</strong>
        <button
          type="button"
          className="btn btn-primary btn-sm"
          disabled={pending}
          onClick={() => void startTurn(speaking, meetingId, mine.id, onTurn)}
        >
          <Icon name="mic" size={16} />
          Bắt đầu phát biểu
        </button>
      </div>
    );
  if (mine?.status === "Speaking")
    return (
      <div className="room-banner room-banner-turn" role="status">
        <span className="status status-live">Bạn đang phát biểu</span>
        <button
          type="button"
          className="btn btn-primary btn-sm"
          disabled={pending}
          onClick={() => void finishTurn(speaking, meetingId, mine.id, onTurn)}
        >
          Kết thúc phát biểu
        </button>
      </div>
    );
  return null;
}

const WIDE_PAGE = 9;
const NARROW_PAGE = 4;

function ParticipantGrid({ compact = false }: { compact?: boolean }) {
  // One tile per participant: their camera when on, a placeholder otherwise.
  const tracks = useTracks([{ source: Track.Source.Camera, withPlaceholder: true }], {
    onlySubscribed: false,
  });
  const shares = useTracks([Track.Source.ScreenShare], { onlySubscribed: false });
  const speakers = useSpeakingParticipants();
  const wideOrNarrow = usePageSize();
  // Beside a shared screen the cameras shrink to a strip of four.
  const pageSize = compact ? NARROW_PAGE : wideOrNarrow;
  const [order, setOrder] = useState<string[]>([]);
  const [page, setPage] = useState(0);

  const localIdentity = tracks.find((t) => t.participant.isLocal)?.participant.identity;
  const nextOrder = tileOrder(order, {
    present: tracks.map((t) => t.participant.identity),
    presenting: shares.filter((t) => !t.publication?.isMuted).map((t) => t.participant.identity),
    speaking: speakers.map((p) => p.identity),
    cameraOn: tracks
      .filter((t) => isTrackReference(t) && !t.publication.isMuted)
      .map((t) => t.participant.identity),
    self: localIdentity,
    pageSize,
  });
  // Adjusting state while rendering, guarded so it settles: the order is kept between renders.
  if (nextOrder.join() !== order.join()) setOrder(nextOrder);

  const pages = Math.max(1, Math.ceil(nextOrder.length / pageSize));
  const current = Math.min(page, pages - 1);
  const byIdentity = new Map(tracks.map((t) => [t.participant.identity, t]));
  // Only the visible page is rendered, so adaptive stream stops downloading everyone else's video.
  const visible = nextOrder
    .slice(current * pageSize, (current + 1) * pageSize)
    .map((id) => byIdentity.get(id))
    .filter((t): t is TrackReferenceOrPlaceholder => t !== undefined);

  return (
    <div className="room-grid-wrap">
      {compact ? (
        <div className="room-grid">
          {visible.map((trackRef) => (
            <ParticipantTile key={trackRef.participant.identity} trackRef={trackRef} />
          ))}
        </div>
      ) : (
        <FittedTiles tiles={visible} />
      )}
      {pages > 1 && (
        <nav className="room-pager" aria-label="Trang người dự">
          <button
            type="button"
            className="icon-button"
            aria-label="Trang trước"
            disabled={current === 0}
            onClick={() => setPage(current - 1)}
          >
            <Icon name="chevronLeft" />
          </button>
          <span>
            Trang {current + 1}/{pages}
          </span>
          <button
            type="button"
            className="icon-button"
            aria-label="Trang sau"
            disabled={current >= pages - 1}
            onClick={() => setPage(current + 1)}
          >
            <Icon name="chevronRight" />
          </button>
        </nav>
      )}
    </div>
  );
}

const TILE_GAP = 12;
const TILE_GAP_PHONE = 8;

/**
 * The biggest tiles that fit `count` of them in the box, as Meet lays out its grid: 16:9 on a wide
 * stage; on a tall one (a phone held upright) as tall as 3:4, so two people stacked fill the screen.
 * Rows that are not full are centred.
 */
function fitTiles(width: number, height: number, count: number, gap: number) {
  const [narrowest, widest] = width >= height ? [16 / 9, 16 / 9] : [3 / 4, 16 / 9];
  let best = { columns: 1, width: 0, height: 0 };
  for (let columns = 1; columns <= count; columns++) {
    const rows = Math.ceil(count / columns);
    const cellWidth = (width - gap * (columns - 1)) / columns;
    const cellHeight = (height - gap * (rows - 1)) / rows;
    if (cellWidth <= 0 || cellHeight <= 0) continue;
    const aspect = Math.min(widest, Math.max(narrowest, cellWidth / cellHeight));
    const tileWidth = Math.min(cellWidth, cellHeight * aspect);
    const tileHeight = tileWidth / aspect;
    if (tileWidth * tileHeight > best.width * best.height) {
      best = { columns, width: Math.floor(tileWidth), height: Math.floor(tileHeight) };
    }
  }
  return best;
}

/**
 * The stage's tiles, sized from the space they have rather than from their content, so however
 * many people there are and whether a panel is open, every tile is whole and none slides under the
 * control bar.
 */
function FittedTiles({ tiles }: { tiles: TrackReferenceOrPlaceholder[] }) {
  const ref = useRef<HTMLDivElement>(null);
  const [box, setBox] = useState({ width: 0, height: 0 });

  useLayoutEffect(() => {
    const area = ref.current;
    if (!area) return;
    const measure = () => {
      const { width, height } = area.getBoundingClientRect();
      setBox((current) =>
        current.width === Math.floor(width) && current.height === Math.floor(height)
          ? current
          : { width: Math.floor(width), height: Math.floor(height) },
      );
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(area);
    return () => observer.disconnect();
  }, []);

  const gap = box.width < 600 ? TILE_GAP_PHONE : TILE_GAP;
  const fit = fitTiles(box.width, box.height, tiles.length, gap);

  // Opening or closing a panel, or someone arriving, re-flows the grid (two tiles side by side become a column). Each
  // tile glides from where it was instead of jumping there (Hải 20/11/2026): FLIP — measure, then animate the
  // difference away. Skipped for people who asked the system for less motion.
  const fitRef = useRef<HTMLDivElement>(null);
  const lastRects = useRef(new Map<string, DOMRect>());
  const identities = tiles.map((t) => t.participant.identity).join("|");
  useLayoutEffect(() => {
    const grid = fitRef.current;
    if (!grid) return;
    const still = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const ids = identities.split("|");
    const next = new Map<string, DOMRect>();
    Array.from(grid.children).forEach((child, i) => {
      const id = ids[i];
      if (!id || !(child instanceof HTMLElement)) return;
      const now = child.getBoundingClientRect();
      next.set(id, now);
      const before = lastRects.current.get(id);
      if (still || !before || now.width === 0 || now.height === 0) return;
      const dx = before.left - now.left;
      const dy = before.top - now.top;
      const sx = before.width / now.width;
      const sy = before.height / now.height;
      if (
        Math.abs(dx) < 1 &&
        Math.abs(dy) < 1 &&
        Math.abs(sx - 1) < 0.01 &&
        Math.abs(sy - 1) < 0.01
      )
        return;
      child.animate(
        [
          {
            transformOrigin: "top left",
            transform: `translate(${dx}px, ${dy}px) scale(${sx}, ${sy})`,
          },
          { transformOrigin: "top left", transform: "none" },
        ],
        { duration: 220, easing: "cubic-bezier(0.2, 0, 0, 1)" },
      );
    });
    lastRects.current = next;
  }, [fit.columns, fit.width, fit.height, gap, identities]);

  return (
    <div className="room-grid-area" ref={ref}>
      {fit.width > 0 && (
        <div
          ref={fitRef}
          className="room-grid-fit"
          style={{ gap, width: fit.columns * fit.width + (fit.columns - 1) * gap }}
        >
          {tiles.map((trackRef) => (
            <ParticipantTile
              key={trackRef.participant.identity}
              trackRef={trackRef}
              style={{ width: fit.width, height: fit.height }}
            />
          ))}
        </div>
      )}
    </div>
  );
}

/**
 * Who gets a tile on the first page, the way Google Meet decides it: yourself always, then whoever
 * is presenting, whoever is talking, whoever has their camera on, then everyone else.
 *
 * The order is kept between renders so tiles do not reshuffle on every word. Newcomers go to the
 * end, and someone off the first page is pulled onto it only when they outrank the weakest tile
 * there — the one dropped is that weakest tile, everyone else stays put. You sit in the first
 * page's last slot.
 */
function tileOrder(
  previous: string[],
  now: {
    present: string[];
    presenting: string[];
    speaking: string[];
    cameraOn: string[];
    self: string | undefined;
    pageSize: number;
  },
) {
  const { present, presenting, speaking, cameraOn, self, pageSize } = now;
  const rank = (id: string) =>
    presenting.includes(id) ? 0 : speaking.includes(id) ? 1 : cameraOn.includes(id) ? 2 : 3;
  const kept = previous.filter((id) => present.includes(id) && id !== self);
  const order = [...kept, ...present.filter((id) => !kept.includes(id) && id !== self)];
  // One slot of the first page is yours.
  const slots = self ? pageSize - 1 : pageSize;

  for (let at = slots; at < order.length; at++) {
    const candidate = order[at];
    const first = order.slice(0, slots);
    let weakest = -1;
    for (let k = first.length - 1; k >= 0; k--) {
      if (weakest < 0 || rank(first[k]) > rank(first[weakest])) weakest = k;
    }
    if (weakest >= 0 && rank(candidate) < rank(first[weakest])) {
      // Swap them: the promoted tile takes the weakest one's place, which goes where it was.
      order[at] = first[weakest];
      order[weakest] = candidate;
    }
  }

  if (!self) return order;
  return [...order.slice(0, slots), self, ...order.slice(slots)];
}

/** 9 tiles on a wide window, 4 on a narrow one — matching the grid's breakpoint in global.css. */
function usePageSize() {
  return useSyncExternalStore(
    (onChange) => {
      const query = window.matchMedia("(max-width: 1023px)");
      query.addEventListener("change", onChange);
      return () => query.removeEventListener("change", onChange);
    },
    () => (window.matchMedia("(max-width: 1023px)").matches ? NARROW_PAGE : WIDE_PAGE),
  );
}

function ParticipantTile({
  trackRef,
  style,
}: {
  trackRef: TrackReferenceOrPlaceholder;
  style?: CSSProperties;
}) {
  const participant = trackRef.participant;
  const speaking = useIsSpeaking(participant);
  const micMuted = !useMicrophoneOn(participant);
  const name = participant.name || "Người dự";
  const role = useRoleOf()(participant);
  const handUp = useContext(MyHandContext) && participant.isLocal;
  const showVideo = isTrackReference(trackRef) && !trackRef.publication.isMuted;
  const colors = avatarColors(name);

  return (
    <figure className={`room-tile${speaking ? " room-tile-speaking" : ""}`} style={style}>
      {handUp && (
        <span className="room-tile-hand" role="img" aria-label="Đang giơ tay">
          <Icon name="hand" size={16} />
        </span>
      )}
      {showVideo ? (
        <VideoTrack
          trackRef={trackRef}
          className={`room-tile-video${participant.isLocal ? " room-tile-video-self" : ""}`}
        />
      ) : (
        <span
          className="room-tile-avatar"
          style={{ backgroundColor: colors.bg, color: colors.fg }}
          aria-hidden="true"
        >
          {initials(name)}
        </span>
      )}
      <figcaption className="room-tile-name">
        {micMuted && <Icon name="micOff" size={14} />}
        <span>{participant.isLocal ? `${name} (Bạn)` : name}</span>
        {role === "Chair" && <span className="room-role">Chủ toạ</span>}
        {role === "Guest" && <span className="room-role">{MEETING_ROLE_LABEL.Guest}</span>}
      </figcaption>
    </figure>
  );
}

function ParticipantsPanel({
  meetingId,
  participants,
  isChair,
}: {
  meetingId: string;
  participants: Participant[];
  isChair: boolean;
}) {
  const toast = useToast();
  const handleAccessLost = useAccessLost();
  const [pending, setPending] = useState<string | null>(null);
  const roleOf = useRoleOf();

  const sorted = useMemo(
    () =>
      [...participants].sort((a, b) => {
        const byRole = ROLE_ORDER[roleOf(a) ?? "Member"] - ROLE_ORDER[roleOf(b) ?? "Member"];
        return byRole || (a.name ?? "").localeCompare(b.name ?? "", "vi", { numeric: true });
      }),
    [participants, roleOf],
  );

  async function mute(participant: Participant) {
    setPending(participant.identity);
    try {
      await muteCallParticipant(meetingId, participant.identity);
      toast.show(roomMessage.muted(participant.name || "người này"), "success");
    } catch (err) {
      // 403 MSG123 is "not the chair" — the caller can still see the meeting, so it is not access lost.
      if (!isApiError(err, 403, "MSG123") && handleAccessLost(err)) return;
      toast.show(errorMessage(err), "error");
    } finally {
      setPending(null);
    }
  }

  return (
    <div className="room-panel-body">
      <h2 className="room-panel-title">Người dự ({participants.length})</h2>
      <ul className="room-people">
        {sorted.map((participant) => (
          <PersonRow
            key={participant.identity}
            participant={participant}
            canMute={isChair && !participant.isLocal}
            pending={pending === participant.identity}
            onMute={() => void mute(participant)}
          />
        ))}
      </ul>
    </div>
  );
}

function PersonRow({
  participant,
  canMute,
  pending,
  onMute,
}: {
  participant: Participant;
  canMute: boolean;
  pending: boolean;
  onMute: () => void;
}) {
  const speaking = useIsSpeaking(participant);
  const micMuted = !useMicrophoneOn(participant);
  const name = participant.name || "Người dự";
  const role = useRoleOf()(participant);
  const colors = avatarColors(name);

  return (
    <li className="room-person">
      <span
        className="avatar avatar-sm"
        style={{ backgroundColor: colors.bg, color: colors.fg }}
        aria-hidden="true"
      >
        {initials(name)}
      </span>
      <span className="room-person-name">
        <strong>
          {name}
          {participant.isLocal && " (Bạn)"}
        </strong>
        {/* A guest's name is the one they gave; nothing here shows their email (SCRUM-59). */}
        {role === "Guest" ? (
          <small tabIndex={0} data-tooltip="Tên tự khai">
            {MEETING_ROLE_LABEL.Guest}
          </small>
        ) : (
          <small>{role ? MEETING_ROLE_LABEL[role] : "Thành viên"}</small>
        )}
      </span>
      {speaking && <span className="room-speaking-dot" title="Đang nói" aria-label="Đang nói" />}
      <span
        className={`room-person-mic${micMuted ? " is-muted" : ""}`}
        title={micMuted ? "Micro tắt" : "Micro bật"}
      >
        <Icon name={micMuted ? "micOff" : "mic"} size={16} />
      </span>
      {canMute && !micMuted && (
        <button
          type="button"
          className="btn btn-outline btn-sm"
          disabled={pending}
          onClick={onMute}
        >
          {pending ? "Đang tắt…" : "Tắt mic"}
        </button>
      )}
    </li>
  );
}

function ChatPanel({
  messages,
  send,
  isSending,
}: {
  messages: ReceivedChatMessage[];
  send: (message: string) => Promise<ReceivedChatMessage>;
  isSending: boolean;
}) {
  const [draft, setDraft] = useState("");
  const [error, setError] = useState<string | null>(null);
  const listRef = useRef<HTMLOListElement>(null);

  // Keep the newest message in view.
  useEffect(() => {
    listRef.current?.scrollTo({ top: listRef.current.scrollHeight });
  }, [messages.length]);

  async function submit() {
    const text = draft.trim();
    if (!text || isSending) return;
    setError(null);
    try {
      await send(text);
      setDraft("");
    } catch {
      setError(roomMessage.chatFailed);
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault();
      void submit();
    }
  }

  return (
    <div className="room-panel-body room-chat">
      <h2 className="room-panel-title">Chat</h2>
      <p className="room-chat-note">
        Tin nhắn chỉ hiện với người đang trong phòng và không được lưu lại sau cuộc họp.
      </p>
      <ol className="room-chat-list" ref={listRef}>
        {messages.length === 0 && <li className="room-chat-empty">Chưa có tin nhắn nào.</li>}
        {messages.map((m) => (
          <li key={m.id} className={`room-chat-message${m.from?.isLocal ? " is-mine" : ""}`}>
            <span className="room-chat-meta">
              <strong>{m.from?.isLocal ? "Bạn" : m.from?.name || "Người dự"}</strong>
              <time dateTime={new Date(m.timestamp).toISOString()}>
                {new Date(m.timestamp).toLocaleTimeString("vi-VN", {
                  hour: "2-digit",
                  minute: "2-digit",
                })}
              </time>
            </span>
            <p>{m.message}</p>
          </li>
        ))}
      </ol>
      {error && (
        <div className="alert alert-error" role="alert">
          <p>{error}</p>
        </div>
      )}
      <form
        className="room-chat-form"
        onSubmit={(event) => {
          event.preventDefault();
          void submit();
        }}
      >
        <textarea
          rows={2}
          maxLength={CHAT_MAX}
          value={draft}
          // A phone's keyboard has no Shift+Enter to speak of: the hint is a desktop's.
          placeholder={
            TOUCH_ONLY ? "Nhập tin nhắn" : "Nhập tin nhắn — Enter để gửi, Shift+Enter xuống dòng"
          }
          aria-label="Tin nhắn"
          onChange={(event) => setDraft(event.target.value)}
          onKeyDown={onKeyDown}
        />
        <div className="room-chat-actions">
          <span className="field-hint">
            {draft.length}/{CHAT_MAX}
          </span>
          <button
            type="submit"
            className="btn btn-primary btn-sm"
            disabled={!draft.trim() || isSending}
          >
            Gửi
          </button>
        </div>
      </form>
    </div>
  );
}

const MIC_EVENTS = [
  ParticipantEvent.TrackPublished,
  ParticipantEvent.TrackUnpublished,
  ParticipantEvent.LocalTrackPublished,
  ParticipantEvent.LocalTrackUnpublished,
  ParticipantEvent.TrackMuted,
  ParticipantEvent.TrackUnmuted,
] as const;

/**
 * Whether the participant has a live microphone. Not useIsMuted: that reports "not muted" for
 * someone who never published a microphone at all, which would offer the chair a mute button for
 * a microphone that does not exist.
 */
function useMicrophoneOn(participant: Participant) {
  return useSyncExternalStore(
    (onChange) => {
      for (const event of MIC_EVENTS) participant.on(event, onChange);
      return () => {
        for (const event of MIC_EVENTS) participant.off(event, onChange);
      };
    },
    () => participant.isMicrophoneEnabled,
  );
}

type TrayKind = "audio" | "video";

/** Whether the control panel's height is still animating. */
function isResizing(panel: HTMLElement) {
  return panel
    .getAnimations()
    .some(
      (a) =>
        a instanceof CSSTransition &&
        a.transitionProperty === "height" &&
        a.playState !== "finished",
    );
}

/** How long the pointer rests on an arrow before its tray opens, and how long the panel waits after
 *  the pointer leaves before it closes — both measured on Google Meet. */
const TRAY_HOVER_OPEN_MS = 180;
const TRAY_LEAVE_CLOSE_MS = 500;

/**
 * Switch microphone, camera and speaker without leaving the room (SCRUM-42), as Google Meet does:
 * resting the mouse on the arrow beside the microphone or camera (or clicking it) grows the control
 * panel upwards into a tray of device pickers. Moving the mouse off the panel closes it again,
 * unless a picker's menu is open; so do a click outside, the arrow, and Escape once no menu is open.
 */
function useDeviceTray() {
  const [open, setOpen] = useState<TrayKind | null>(null);
  // The last tray shown, kept while the panel closes so the tray fades out instead of vanishing.
  const [shown, setShown] = useState<TrayKind | null>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  const trayRef = useRef<HTMLDivElement>(null);
  const rowRef = useRef<HTMLDivElement>(null);
  const openTimer = useRef(0);
  const closeTimer = useRef(0);
  // Where the mouse last moved inside the panel, and the listener waiting for it to move outside.
  const lastMove = useRef({ x: NaN, y: NaN });
  const stopWaiting = useRef<(() => void) | null>(null);
  const id = useId();

  const menuOpen = () => panelRef.current?.querySelector('[role="menu"]') != null;

  function cancelClose() {
    window.clearTimeout(closeTimer.current);
    stopWaiting.current?.();
    stopWaiting.current = null;
  }

  function show(kind: TrayKind | null) {
    window.clearTimeout(openTimer.current);
    cancelClose();
    setOpen(kind);
    if (kind) setShown(kind);
  }

  function scheduleClose() {
    cancelClose();
    closeTimer.current = window.setTimeout(() => {
      if (menuOpen()) waitForMoveOutside();
      else show(null);
    }, TRAY_LEAVE_CLOSE_MS);
  }

  /** Close only once the mouse really moves somewhere outside the panel, with no menu open. */
  function waitForMoveOutside() {
    if (stopWaiting.current) return;
    const onMove = (event: PointerEvent) => {
      if (event.pointerType !== "mouse" || menuOpen()) return;
      if (panelRef.current?.contains(event.target as Node)) return;
      scheduleClose();
    };
    document.addEventListener("pointermove", onMove);
    stopWaiting.current = () => document.removeEventListener("pointermove", onMove);
  }

  useEffect(
    () => () => {
      window.clearTimeout(openTimer.current);
      window.clearTimeout(closeTimer.current);
      stopWaiting.current?.();
    },
    [],
  );

  // As in Meet, the panel keeps its width — that of the buttons — and only grows upwards: its
  // height is set in pixels so it can spring. The tray sits just above the buttons, and while the
  // panel moves it clips to its rounded edge, so the rising edge uncovers the tray and the falling
  // one covers it again, never over the buttons. At rest it does not clip, so menus and tooltips
  // can stand out.
  useLayoutEffect(() => {
    const panel = panelRef.current;
    const tray = trayRef.current;
    const row = rowRef.current;
    if (!panel || !tray || !row) return;
    const fit = () => {
      const style = getComputedStyle(panel);
      const pad = parseFloat(style.getPropertyValue("--panel-pad")) || 0;
      const gap = parseFloat(style.getPropertyValue("--tray-gap")) || 0;
      panel.style.setProperty("--row-height", `${row.offsetHeight}px`);
      const height = `${row.offsetHeight + 2 * pad + (open ? tray.offsetHeight + gap : 0)}px`;
      if (height === panel.style.height) return;
      if (panel.style.height && parseFloat(style.transitionDuration) > 0) {
        panel.classList.add("is-resizing");
        // Should nothing animate after all, do not leave it clipped.
        requestAnimationFrame(() =>
          requestAnimationFrame(() => {
            if (!isResizing(panel)) panel.classList.remove("is-resizing");
          }),
        );
      }
      panel.style.height = height;
    };
    fit();
    const observer = new ResizeObserver(fit);
    observer.observe(row);
    observer.observe(tray);
    return () => observer.disconnect();
  }, [open, shown]);

  useEffect(() => {
    const panel = panelRef.current;
    if (!panel) return;
    const onEnd = (event: TransitionEvent) => {
      if (event.target === panel && !isResizing(panel)) panel.classList.remove("is-resizing");
    };
    panel.addEventListener("transitionend", onEnd);
    panel.addEventListener("transitioncancel", onEnd);
    return () => {
      panel.removeEventListener("transitionend", onEnd);
      panel.removeEventListener("transitioncancel", onEnd);
    };
  }, []);

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: PointerEvent) => {
      if (!panelRef.current?.contains(event.target as Node)) show(null);
    };
    const onKey = (event: globalThis.KeyboardEvent) => {
      // A picker's own menu takes the first Escape.
      if (event.key !== "Escape" || panelRef.current?.querySelector('[role="menu"]')) return;
      if (trayRef.current?.contains(document.activeElement)) {
        panelRef.current
          ?.querySelector<HTMLElement>(`[aria-controls="${CSS.escape(id)}"]`)
          ?.focus();
      }
      show(null);
    };
    document.addEventListener("pointerdown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open, id]);

  return {
    open,
    shown,
    id,
    panelRef,
    trayRef,
    rowRef,
    toggle(kind: TrayKind, event: ReactMouseEvent) {
      show(open === kind ? null : kind);
      // Opened from the keyboard: the tray sits before the buttons in tab order, so step into it,
      // once its first picker has its device list (a moment after it appears).
      if (open !== kind && event.detail === 0) {
        const arrow = event.currentTarget;
        requestAnimationFrame(() => {
          const tray = trayRef.current;
          if (!tray) return;
          const focus = (picker: HTMLElement | null | undefined) => {
            if (picker && document.activeElement === arrow) picker.focus();
          };
          const first = () => tray.querySelector<HTMLButtonElement>(".room-select-trigger");
          const step = () => {
            const picker = first();
            if (!picker || picker.disabled) return false;
            focus(picker);
            return true;
          };
          if (step()) return;
          const observer = new MutationObserver(() => {
            if (step()) observer.disconnect();
          });
          observer.observe(tray, {
            subtree: true,
            childList: true,
            attributes: true,
            attributeFilter: ["disabled"],
          });
          // A microphone without permission never gets a list; settle for the next picker then.
          window.setTimeout(() => {
            observer.disconnect();
            focus(tray.querySelector<HTMLElement>(".room-select-trigger:not(:disabled)"));
          }, 1500);
        });
      }
    },
    onArrowEnter(kind: TrayKind, event: ReactPointerEvent) {
      if (event.pointerType !== "mouse" || open === kind) return;
      window.clearTimeout(openTimer.current);
      openTimer.current = window.setTimeout(() => show(kind), TRAY_HOVER_OPEN_MS);
    },
    onArrowLeave() {
      window.clearTimeout(openTimer.current);
    },
    onPanelEnter() {
      cancelClose();
    },
    onPanelMove(event: ReactPointerEvent) {
      lastMove.current = { x: event.clientX, y: event.clientY };
    },
    onPanelLeave(event: ReactPointerEvent) {
      if (event.pointerType !== "mouse" || !open) return;
      // A leave where the mouse has not moved means the page moved instead: a picked item's menu
      // went away from under it, or the window was resized. That is not the user leaving.
      if (event.clientX === lastMove.current.x && event.clientY === lastMove.current.y)
        waitForMoveOutside();
      else scheduleClose();
    },
  };
}

/** The microphone or camera button with its tray arrow on the left, in one pill. */
function DeviceSplit({
  label,
  open,
  trayId,
  onToggle,
  onArrowEnter,
  onArrowLeave,
  level,
  children,
}: {
  label: string;
  open: boolean;
  trayId: string;
  onToggle: (event: ReactMouseEvent) => void;
  onArrowEnter: (event: ReactPointerEvent) => void;
  onArrowLeave: () => void;
  /** Shown in the arrow's place while the device is on (the microphone's voice level). */
  level?: ReactNode;
  children: ReactNode;
}) {
  return (
    <div className="room-split">
      <button
        type="button"
        className={`room-split-more${level ? " has-level" : ""}`}
        aria-label={label}
        aria-expanded={open}
        aria-controls={open ? trayId : undefined}
        onClick={onToggle}
        onPointerEnter={onArrowEnter}
        onPointerLeave={onArrowLeave}
      >
        {level}
        <Icon name="chevronUp" size={16} />
      </button>
      {children}
    </div>
  );
}

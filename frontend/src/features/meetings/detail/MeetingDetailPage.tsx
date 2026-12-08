import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { Link, useLocation, useParams, useSearchParams } from "react-router-dom";
import { getMeetingCall } from "../../../api/calls";
import { BackLink } from "../../../components/BackLink";
import { BlockedButton } from "../../../components/BlockedButton";
import { Dialog } from "../../../components/Dialog";
import { Icon } from "../../../components/Icon";
import { useTabName } from "../../calls/meetingTabs";
import { RoomLink } from "../../calls/TabLinks";
import { NotFound } from "../../../components/NotFound";
import { useToast } from "../../../components/toastContext";
import { isApiError } from "../../../lib/errors";
import { formatDateTime, formatSchedule } from "../../../lib/format";
import { useBackTarget, type BackTarget } from "../../../lib/backTarget";
import { useActiveTabInView } from "../../../lib/useActiveTabInView";
import { routes } from "../../../lib/routes";
import {
  CANCELLABLE_STATUSES,
  EDITABLE_STATUSES,
  MEETING_MODE_LABEL,
  RESCHEDULABLE_STATUSES,
  type Meeting,
  type MeetingApprover,
} from "../../../types/meeting";
import { placeLabel } from "../place";
import { useAccessLost } from "../../auth/useAccessLost";
import { useAuth } from "../../auth/useAuth";
import { useNotifications } from "../../notifications/notificationsContext";
import { AgendaPanel } from "../../agenda/AgendaPanel";
import { DocumentsPanel } from "../../documents/DocumentsPanel";
import { ParticipantsPanel } from "../../participants/ParticipantsPanel";
import { RecorderCard } from "../../recordings/RecorderCard";
import { MinutesPanel } from "../../minutes/MinutesPanel";
import { NotesPanel } from "../../notes/NotesPanel";
import { RecordingsPanel } from "../../recordings/RecordingsPanel";
import { useCallFailed } from "../../calls/callFailed";
import { useHeldRoomMic } from "../../recordings/roomMicContext";
import { showsRoomMicCard } from "../../recordings/hybridMic";
import { useRoomRecordings } from "../../recordings/useRoomRecordings";
import { SpeechPanel } from "../../speech/SpeechPanel";
import { useSpeech } from "../../speech/useSpeech";
import { VotingPanel } from "../../votes/VotingPanel";
import { RsvpButtons, RsvpChip } from "../../participants/Rsvp";
import { SensitivityBadge, StatusBadge } from "../StatusBadge";
import { useMeeting } from "../useMeeting";
import { EditMeetingDialog } from "../MeetingDialogs";
import { EDIT_PARAM, NOTES_PARAM, useEditMeetingLink } from "../meetingDialogLink";
import { useMeetingEvents } from "../useMeetingEvents";
import { useMeetingApprovers } from "../useMeetingApprovers";
import { CancelMeetingDialog } from "../workflow/CancelMeetingDialog";
import { MeetingHistory } from "../workflow/MeetingHistory";
import { lifecycleAction } from "../workflow/lifecycle";
import { MeetingLifecycleActions } from "../workflow/MeetingLifecycleActions";
import { MeetingWorkflowBar, type WorkflowRole } from "../workflow/MeetingWorkflowBar";
import { useMeetingHistory } from "../workflow/useMeetingHistory";
import type { WorkflowOutcome } from "../workflow/workflowOutcome";
import { useRoomMicStartedToast } from "../../recordings/useRoomMicStartedToast";

/** The detail screen is split by lifecycle concern rather than by data table. */
const TABS = [
  { id: "overview", label: "Thông tin chung" },
  { id: "attendees", label: "Thành phần tham dự" },
  { id: "agenda", label: "Nội dung cuộc họp" },
  { id: "documents", label: "Tài liệu" },
  { id: "votes", label: "Biểu quyết" },
  { id: "recordings", label: "Bản ghi" },
  { id: "minutes", label: "Biên bản" },
] as const;

type TabId = (typeof TABS)[number]["id"];

/**
 * Why a tab cannot be opened yet, as AI-eCabinet locks its meeting tabs: Bản ghi opens when the meeting starts and
 * Biên bản when it ends — before that they have nothing in them (nothing is recorded before the start, and minutes are
 * built only once the meeting is over, MSG386/MSG398). The tab still shows, dimmed with a lock, so the bar keeps its
 * shape and says what is coming; Thông tin chung, the roster, the agenda, the documents and the votes are prepared
 * before the meeting and never lock.
 */
function tabLock(id: TabId, meeting: Meeting): string | null {
  const cancelled = meeting.status === "Cancelled";
  if (id === "recordings") {
    if (meeting.status === "InProgress" || meeting.status === "Ended") return null;
    return cancelled ? "Cuộc họp đã huỷ" : "Mở khi cuộc họp bắt đầu";
  }
  if (id === "minutes" && meeting.status !== "Ended")
    return cancelled ? "Cuộc họp đã huỷ" : "Mở khi cuộc họp kết thúc";
  return null;
}

/**
 * The Secretary's notes (SCRUM-30) are the Chair's and the Secretary's alone, and exist only once the sitting starts.
 * Hiding the card is presentation; the server answers 404 to anyone else (UC-55b). They are not one of the page's main
 * sections, so they open in a dialog from a card under the status history rather than from a tab of their own.
 */
const showsNotes = (meeting: { myMeetingRole: string | null; status: string }) =>
  (meeting.myMeetingRole === "Chair" || meeting.myMeetingRole === "Secretary") &&
  (meeting.status === "InProgress" || meeting.status === "Ended");

/** Marks a navigation that only switched the tab (see `setTab`). */
const TAB_SWITCH = "tabSwitch";

/**
 * The hub events that tell an open page someone else moved the meeting: ended (SCRUM-69), or any other workflow step,
 * edit or reschedule (`meetingChanged`).
 */
const MEETING_CHANGED = ["meetingEnded", "meetingChanged"] as const;

/** The approval workflow ends at publishing; after that the bar has nothing left to say. */
const REVIEW_STATUSES = ["WaitingApproval", "Rejected", "Approved"] as const;

/**
 * UC-15 View Meeting Details, reading GET /api/meetings/{id} (SCRUM-17), with the approval
 * workflow and the lifecycle history of SCRUM-19. A meeting the caller has no relationship with
 * answers 404 exactly like an unknown id, and renders the same NotFound.
 */
export function MeetingDetailPage() {
  const { meetingId } = useParams();
  const { state, retry, reload, replace } = useMeeting(meetingId);
  // Back to wherever the meeting was opened from (the calendar on its week and view, the list with
  // its filters); the plain list when it was opened from a notification or a typed URL.
  const back = useBackTarget({ to: routes.meetings, label: "Cuộc họp" });
  // The room opens in its own tab; this one keeps a name it can be found by from there.
  useTabName(routes.meeting(meetingId ?? ""));

  if (state.kind === "notFound") return <NotFound />;

  if (state.kind !== "loaded") {
    return (
      <>
        <BackLink to={back.to}>{back.label}</BackLink>
        {state.kind === "loading" ? (
          <DetailSkeleton />
        ) : (
          <div className="alert alert-error page-alert" role="alert">
            <p>{state.message}</p>
            <button type="button" className="btn btn-outline btn-sm" onClick={retry}>
              <Icon name="refresh" size={16} />
              Thử lại
            </button>
          </div>
        )}
      </>
    );
  }

  // Keyed by id: another meeting opened from a notification starts with a fresh history.
  return (
    <MeetingDetail
      key={state.meeting.id}
      meeting={state.meeting}
      back={back}
      reload={reload}
      replace={replace}
    />
  );
}

function MeetingDetail({
  meeting,
  back,
  reload,
  replace,
}: {
  meeting: Meeting;
  back: BackTarget;
  reload: () => Promise<void>;
  replace: (meeting: Meeting) => void;
}) {
  const { user, can, reloadSession } = useAuth();
  const toast = useToast();
  const handleAccessLost = useAccessLost();
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  // The tab lives in the URL, so the browser's Back from a document returns to the tab it was opened from. The
  // state goes along: it holds where "‹ Cuộc họp" leads (useBackTarget), and marks the change as a tab switch, which
  // the re-read below leaves alone.
  // The recordings are the participants' (personal data): someone who only organised or approved the meeting is not
  // on its roster and the server answers 404, so the tab is not offered, and a link straight to it opens the overview.
  const onRoster = meeting.myMeetingRole !== null;
  const tabs = onRoster ? TABS : TABS.filter((t) => t.id !== "recordings");
  const locks = Object.fromEntries(tabs.map((t) => [t.id, tabLock(t.id, meeting)])) as Record<
    TabId,
    string | null
  >;
  // A link straight to a locked tab (`?tab=minutes` while the meeting runs) opens the overview, as an unknown tab does.
  const tab: TabId = tabs.find((t) => t.id === params.get("tab") && !locks[t.id])?.id ?? "overview";
  const tabBar = useActiveTabInView(tab);
  const setTab = (id: TabId) =>
    setParams(
      (p) => {
        p.set("tab", id);
        return p;
      },
      { replace: true, state: { ...(location.state as object | null), [TAB_SWITCH]: true } },
    );
  const notesShown = showsNotes(meeting);
  const notesOpen = notesShown && (params.has(NOTES_PARAM) || params.get("tab") === "notes");
  const setNotesOpen = (open: boolean) =>
    setParams(
      (p) => {
        if (open) p.set(NOTES_PARAM, "1");
        else {
          p.delete(NOTES_PARAM);
          if (p.get("tab") === "notes") p.delete("tab");
        }
        return p;
      },
      { replace: true, state: { ...(location.state as object | null), [TAB_SWITCH]: true } },
    );
  // ADR-0040: how the meeting is recorded follows from how it is held. Whoever joins from afar is captured per mic, in
  // the call room; the page only reads that record. A room is recorded by the Secretary, from a card that lives with
  // the page rather than the Bản ghi tab, so that moving between tabs never stops it (AI-eCabinet's floating card).
  // ADR-0041: the room mic streams each take as it records, and everyone sees that the room is being recorded.
  const speech = useSpeech(meeting.id, { micOn: false, enabled: onRoster });
  const perMic = meeting.mode !== "InPerson";
  const running = meeting.status === "InProgress";
  const roomRecordings = useRoomRecordings(meeting.id, meeting.mode !== "Online" && onRoster);
  // ADR-0072: the mic is held above the routes, so going to the call room in this tab and back keeps it on.
  const room = useHeldRoomMic(meeting.id, running, roomRecordings.reload);
  const call = useCallRoom(meeting);
  const callFailed = useCallFailed(meeting.id);
  // ADR-0040: an in-person meeting's room is recorded by the Secretary here. A hybrid one's switch is the Secretary's
  // mic in the call room, which the people online hear (ADR-0072): here the card only shows a mic still on, a take
  // kept on this laptop, or one open elsewhere — unless the call room cannot be used (no LiveKit, unreachable, or the
  // join failed here), when the card is the switch again, as for an in-person meeting.
  const callUnusable = call.usable === false || callFailed;
  const recordsRoom =
    (meeting.mode === "InPerson" || (meeting.mode === "Hybrid" && callUnusable)) &&
    running &&
    meeting.myMeetingRole === "Secretary";
  // A take, or one this laptop kept from a closed tab, stays on screen until it is saved, even past the meeting's end.
  // ADR-0085: not a hybrid meeting's take fed by this browser's call room, which shows its mic itself (and in its
  // picture-in-picture window while the Secretary is here).
  const showsRecorder =
    room !== null &&
    showsRoomMicCard({
      mode: meeting.mode,
      switchHere: recordsRoom,
      phase: room.phase,
      unfinished: room.unfinished !== null,
      openTake: meeting.myMeetingRole === "Secretary" && roomRecordings.open !== null,
      otherTab: room.otherTab,
      callUnusable,
    });
  // A take opening or closing: whether the call room's tab of this browser feeds it, so the card says so.
  const openTake = roomRecordings.open?.id;
  const recheckRoom = room?.recheck;
  useEffect(() => {
    void recheckRoom?.();
  }, [recheckRoom, openTake]);
  const history = useMeetingHistory(meeting.id);
  // UC-14 opens as a dialog on this page (`?edit=1`), keeping the back link's target.
  const editLink = useEditMeetingLink();

  const isOrganizer = meeting.createdById === user?.id && can("MeetingCreator");
  const isApprover =
    meeting.assignedApproverId === user?.id &&
    meeting.createdById !== user?.id &&
    can("MeetingApprover");
  const role: WorkflowRole | null =
    isOrganizer && (meeting.status === "Draft" || REVIEW_STATUSES.some((s) => s === meeting.status))
      ? "organizer"
      : isApprover && REVIEW_STATUSES.some((s) => s === meeting.status)
        ? "approver"
        : null;
  // Only the organizer may list approvers; they need it, while the meeting is under review, to name
  // the approver and to see when the one they picked can no longer decide.
  const approvers = useMeetingApprovers(role === "organizer");

  // Hidden, not disabled, when it does not apply: a greyed-out button for something the user can
  // never do here is noise. The backend re-checks ownership and status on save regardless.
  const canEdit = isOrganizer && EDITABLE_STATUSES.includes(meeting.status);
  // UC-14 AF-1: after publishing, the organizer may still move the time, place and link.
  const canReschedule = isOrganizer && RESCHEDULABLE_STATUSES.includes(meeting.status);
  const roomOpen = call.open;
  // SCRUM-69: the Chair starts a published meeting and ends a running one.
  const canRun = lifecycleAction(meeting) !== null;
  // UC-22: the organizer calls it off any time before it starts.
  const canCancel = isOrganizer && CANCELLABLE_STATUSES.includes(meeting.status);
  const [cancelling, setCancelling] = useState(false);

  /** Display names the page already knows: whoever acted in the history, and the approver list. */
  const names = useMemo(() => {
    const map = new Map<string, string>();
    for (const approver of approvers.list ?? []) map.set(approver.id, approver.fullName);
    for (const item of history.items) if (item.actorId) map.set(item.actorId, item.actorName);
    return map;
  }, [approvers.list, history.items]);
  const nameOf = useCallback(
    (id: string) => (id === user?.id ? "bạn" : (names.get(id) ?? null)),
    [names, user?.id],
  );

  // A roster change can move the Chair, the caller's role or whether they are asked to answer.
  useMeetingEvents(meeting.id, () => void reload());
  useRoomMicStartedToast(meeting.id, meeting.myMeetingRole === "Secretary");

  const { reload: reloadHistory, append: appendHistory } = history;

  // Someone else approving, cancelling, starting, ending, editing or rescheduling the meeting arrives on the hub; a
  // notification about it is a second signal. Either way, re-read the header and the history. A reader who lost
  // access is told too: the re-read answers 404 and the page shows NotFound.
  const reloadAll = useCallback(() => {
    void reload();
    void reloadHistory();
  }, [reload, reloadHistory]);
  useMeetingEvents(meeting.id, reloadAll, MEETING_CHANGED);
  const { lastArrival } = useNotifications();
  const seenArrival = useRef(lastArrival);
  useEffect(() => {
    if (!lastArrival || lastArrival === seenArrival.current) return;
    seenArrival.current = lastArrival;
    if (lastArrival.meetingId?.toLowerCase() === meeting.id.toLowerCase()) reloadAll();
  }, [lastArrival, meeting.id, reloadAll]);
  const onOutcome = useCallback(
    (outcome: WorkflowOutcome) => {
      switch (outcome.kind) {
        case "done":
          toast.show(outcome.response.message);
          replace(outcome.response.meeting);
          appendHistory(outcome.response.history);
          return;
        case "conflict":
        case "forbidden":
          // The action no longer applies: say why, then show what is true now.
          toast.show(outcome.message, "error");
          if (outcome.kind === "forbidden") void reloadSession();
          void reload();
          void reloadHistory();
          return;
        case "gone":
          void reload();
          return;
        case "accessLost":
          handleAccessLost(outcome.error);
      }
    },
    [toast, replace, appendHistory, reloadSession, reload, reloadHistory, handleAccessLost],
  );

  // Opening a notification about this same meeting navigates to the URL already on screen, which
  // does not remount the page: re-read what the notification says has changed. A different meeting
  // in the URL remounts this component anyway, so leave that one to the new mount.
  const { key: locationKey } = location;
  const tabSwitch = (location.state as Record<string, unknown> | null)?.[TAB_SWITCH] === true;
  const { meetingId } = useParams();
  const shownKey = useRef(locationKey);
  useEffect(() => {
    if (shownKey.current === locationKey || meetingId?.toLowerCase() !== meeting.id.toLowerCase())
      return;
    shownKey.current = locationKey;
    if (tabSwitch) return;
    void reload();
    void reloadHistory();
  }, [locationKey, tabSwitch, meetingId, meeting.id, reload, reloadHistory]);

  // The history is read separately; it can be the first to learn the meeting is gone.
  const historyFailure = history.failure;
  useEffect(() => {
    if (isApiError(historyFailure, 404)) void reload();
    else if (isApiError(historyFailure, 403)) handleAccessLost(historyFailure);
  }, [historyFailure, reload, handleAccessLost]);

  return (
    <>
      <BackLink to={back.to}>{back.label}</BackLink>

      <div className="record-head">
        <div className="record-head-main">
          <div className="record-title">
            <h1>{meeting.title}</h1>
            <StatusBadge status={meeting.status} />
            {/* Every level, Thường included, as a chip beside the title: the overview needs no Mức độ field. */}
            <SensitivityBadge sensitivity={meeting.sensitivity} chip />
            <RsvpChip response={meeting.myResponse} />
            {roomRecordings.open && (
              <button
                type="button"
                className="room-recording"
                onClick={() => setTab("recordings")}
                data-tooltip={`Mic phòng đang ghi · ${roomRecordings.open.createdByName}`}
              >
                <Icon name="mic" size={13} />
                Đang ghi âm
              </button>
            )}
          </div>
          <p className="record-facts">
            <span>
              <Icon name="clock" size={16} />
              {formatSchedule(meeting.plannedStartTime, meeting.plannedEndTime)}
            </span>
            <span>
              <Icon name={meeting.mode === "InPerson" ? "mapPin" : "video"} size={16} />
              {placeLabel(meeting)}
            </span>
          </p>
        </div>
        {(canEdit || canReschedule || roomOpen || canRun || canCancel) && (
          <div className="page-header-actions">
            {roomOpen && (
              // The meeting is running: green like its "Đang diễn ra" state, and it pings — the call to go in.
              <RoomLink
                className="btn btn-live btn-lg btn-cta btn-ping"
                to={routes.meetingRoom(meeting.id)}
              >
                <Icon name="video" size={18} />
                Vào phòng họp
              </RoomLink>
            )}
            {canRun && <MeetingLifecycleActions meeting={meeting} onOutcome={onOutcome} />}
            {(canEdit || canReschedule) && (
              <Link className="btn btn-outline btn-lg" to={editLink.to} state={editLink.state}>
                <Icon name={canEdit ? "pencil" : "calendar"} size={16} />
                {canEdit ? "Chỉnh sửa" : "Dời lịch"}
              </Link>
            )}
            {canCancel && (
              <button
                type="button"
                className="btn btn-danger btn-lg"
                onClick={() => setCancelling(true)}
              >
                <Icon name="calendarX" size={16} />
                Huỷ cuộc họp
              </button>
            )}
          </div>
        )}
      </div>

      {cancelling && (
        <CancelMeetingDialog
          meeting={meeting}
          onDone={(outcome) => {
            setCancelling(false);
            onOutcome(outcome);
          }}
          onClose={() => setCancelling(false)}
        />
      )}

      {meeting.cancellation && <CancellationBar meeting={meeting} userId={user?.id} />}

      {role && (
        <MeetingWorkflowBar
          meeting={meeting}
          role={role}
          history={history.items}
          approvers={role === "organizer" ? approvers : null}
          nameOf={nameOf}
          onOutcome={onOutcome}
        />
      )}

      {/* Asked only before the meeting starts: once it is running, attendance (check-in) answers the
          question, and the Secretary running it should not be asked whether they attend. */}
      {meeting.canRespond && meeting.status !== "InProgress" && (
        <section
          className="workflow-bar workflow-blue workflow-bar-compact"
          aria-labelledby="rsvp-title"
        >
          <span className="workflow-icon" aria-hidden="true">
            <Icon name="calendar" size={18} />
          </span>
          <div className="workflow-body">
            <h2 id="rsvp-title">Bạn có tham dự cuộc họp này?</h2>
          </div>
          <div className="workflow-actions">
            <RsvpButtons
              meetingId={meeting.id}
              labelledBy="rsvp-title"
              onAnswered={() => void reload()}
            />
          </div>
        </section>
      )}

      <div className="tabs" role="tablist" aria-label="Chi tiết cuộc họp" ref={tabBar}>
        {tabs.map((t) => (
          // A locked tab stays in the bar, dimmed with a lock; hovering, focusing or tapping it says when it opens.
          <BlockedButton
            key={t.id}
            role="tab"
            aria-selected={tab === t.id}
            className={tab === t.id ? "tab tab-active" : locks[t.id] ? "tab tab-locked" : "tab"}
            blocked={locks[t.id]}
            onClick={() => setTab(t.id)}
          >
            {locks[t.id] && <Icon name="lock" size={14} />}
            {t.label}
          </BlockedButton>
        ))}
      </div>

      <div className="detail-grid">
        <section>
          {tab === "overview" ? (
            <Overview
              meeting={meeting}
              approver={
                isOrganizer || isApprover
                  ? approverLabel(meeting, user?.id, nameOf, approvers)
                  : null
              }
            />
          ) : tab === "attendees" ? (
            <div className="recordings-tab">
              <ParticipantsPanel
                meetingId={meeting.id}
                meetingStatus={meeting.status}
                sensitivity={meeting.sensitivity}
                onChanged={() => void reload()}
              />
            </div>
          ) : tab === "agenda" ? (
            <AgendaPanel meetingId={meeting.id} variant="page" meeting={meeting} />
          ) : tab === "documents" ? (
            <DocumentsPanel meeting={meeting} variant="page" onMeetingStale={() => void reload()} />
          ) : tab === "votes" ? (
            <VotingPanel meetingId={meeting.id} variant="page" meeting={meeting} />
          ) : tab === "recordings" ? (
            <div className="recordings-tab">
              <SpeechPanel
                speech={speech}
                perMic={perMic}
                userId={user?.id}
                startedAt={meeting.actualStartedAt}
              />
              <RecordingsPanel
                meetingId={meeting.id}
                existingOnly={meeting.mode === "Online"}
                micInCall={meeting.mode === "Hybrid" && !callUnusable}
              />
            </div>
          ) : (
            <MinutesPanel meeting={meeting} />
          )}
        </section>

        {params.has(EDIT_PARAM) && (canEdit || canReschedule) && (
          <EditMeetingDialog
            meeting={meeting}
            onSaved={replace}
            onStale={() => {
              void reload();
              void reloadHistory();
            }}
          />
        )}

        {showsRecorder && room && (
          <RecorderCard
            title={meeting.title}
            room={room}
            list={roomRecordings.list}
            open={roomRecordings.open}
            onChanged={roomRecordings.reload}
          />
        )}

        <div className="detail-side">
          <MeetingHistory
            history={history}
            onRetry={() => void history.reload()}
            onLoadMore={() => void history.loadMore()}
            nameOf={nameOf}
          />
          {notesShown && (
            <section className="card notes-entry" aria-labelledby="meeting-notes-title">
              <h2 className="card-title" id="meeting-notes-title">
                Ghi chú
              </h2>
              <button
                type="button"
                className="btn btn-outline btn-sm"
                onClick={() => setNotesOpen(true)}
              >
                <Icon name="notes" size={16} />
                {meeting.myMeetingRole === "Secretary" ? "Mở ghi chú" : "Xem ghi chú"}
              </button>
            </section>
          )}
        </div>
      </div>

      {notesOpen && (
        <Dialog title="Ghi chú" size="lg" onClose={() => setNotesOpen(false)}>
          <NotesPanel meetingId={meeting.id} variant="dialog" />
        </Dialog>
      )}
    </>
  );
}

/** Who called the meeting off, when and why (UC-22), in place of the workflow bar it no longer has. */
function CancellationBar({ meeting, userId }: { meeting: Meeting; userId: string | undefined }) {
  const cancellation = meeting.cancellation!;
  const when = formatDateTime(cancellation.cancelledAt);
  const bySystem = cancellation.cancelledById === null;
  return (
    <section className="workflow-bar workflow-slate" aria-labelledby="cancelled-title">
      <span className="workflow-icon" aria-hidden="true">
        <Icon name="calendarX" size={18} />
      </span>
      <div className="workflow-body">
        <h2 id="cancelled-title">{bySystem ? "Cuộc họp đã tự huỷ" : "Cuộc họp đã huỷ"}</h2>
        <p>
          {bySystem
            ? `Hệ thống huỷ lúc ${when}.`
            : `${cancellation.cancelledById === userId ? "Bạn" : cancellation.cancelledByName} huỷ lúc ${when}.`}
        </p>
        <blockquote className="workflow-reason">{cancellation.reason}</blockquote>
      </div>
    </section>
  );
}

/**
 * The "Người duyệt" value, for the organizer and the approver only. A draft has none yet: it is
 * picked when the meeting is sent for approval.
 */
function approverLabel(
  meeting: Meeting,
  userId: string | undefined,
  nameOf: (id: string) => string | null,
  approvers: { list: MeetingApprover[] | null; error: string | null },
): { text: string; muted: boolean } {
  const id = meeting.assignedApproverId;
  if (!id)
    return { text: meeting.status === "Draft" ? "Chọn khi gửi duyệt" : "Chưa chọn", muted: true };
  if (id === userId) return { text: "Bạn", muted: false };
  const name = nameOf(id);
  // Missing from the organizer's list of eligible approvers: deactivated or no longer an approver.
  const lost = approvers.list !== null && !approvers.list.some((a) => a.id === id);
  if (name) return { text: lost ? `${name} (không còn quyền duyệt)` : name, muted: false };
  if (approvers.list) return { text: "Không còn quyền duyệt", muted: true };
  return { text: approvers.error ? "Không tải được tên" : "Đang tải…", muted: true };
}

interface FactRow {
  label: string;
  value: ReactNode;
}

const empty = (text = "Chưa có") => <em className="value-empty">{text}</em>;

/** "Chủ Nhật, 25/10/2026, 19:01–20:31" wraps between its parts, never inside the time range. */
function Unbroken({ text }: { text: string }) {
  const parts = text.split(", ");
  if (parts.length === 1) return text;
  return parts.map((part, i) => (
    <span key={i} className="nowrap">
      {part}
      {i < parts.length - 1 && ","}
    </span>
  ));
}

/**
 * The record as one grid of "label value" pairs: when and where on the left, who on the right, the
 * n-th fact of each side on the same row so the two sides line up; the description last, under
 * both. Plain text only — the state and the level already stand beside the title. On a narrow
 * screen the right side follows the left in one column.
 */
function Overview({
  meeting,
  approver,
}: {
  meeting: Meeting;
  approver: { text: string; muted: boolean } | null;
}) {
  const where: FactRow[] = [
    {
      label: "Thời gian",
      value: <Unbroken text={formatSchedule(meeting.plannedStartTime, meeting.plannedEndTime)} />,
    },
    { label: "Hình thức", value: MEETING_MODE_LABEL[meeting.mode] },
    ...(meeting.mode !== "Online"
      ? [
          {
            label: meeting.mode === "Hybrid" ? "Phòng họp" : "Địa điểm",
            value: meeting.location || empty(),
          },
        ]
      : []),
    ...(meeting.mode !== "InPerson"
      ? [{ label: "Link họp", value: meeting.onlineLink ?? "Phòng họp trực tuyến TrustCabinet" }]
      : []),
  ];
  const who: FactRow[] = [
    { label: "Chủ toạ", value: meeting.chair?.fullName ?? empty() },
    {
      label: "Thư ký",
      value:
        meeting.secretaries.length > 0
          ? meeting.secretaries.map((s) => s.fullName).join(", ")
          : empty(),
    },
    ...(approver
      ? [{ label: "Người duyệt", value: approver.muted ? empty(approver.text) : approver.text }]
      : []),
  ];
  const rows = Math.max(where.length, who.length);

  return (
    <dl className="card record-overview">
      {where.map((f, i) => (
        <div key={f.label} className="record-fact record-fact-left" style={{ gridRow: i + 1 }}>
          <dt>{f.label}</dt>
          <dd>{f.value}</dd>
        </div>
      ))}
      {who.map((f, i) => (
        <div key={f.label} className="record-fact record-fact-right" style={{ gridRow: i + 1 }}>
          <dt>{f.label}</dt>
          <dd>{f.value}</dd>
        </div>
      ))}
      <div className="record-fact record-fact-wide" style={{ gridRow: rows + 1 }}>
        <dt>Mô tả</dt>
        <dd>
          {meeting.description ? (
            <p className="value-text">{meeting.description}</p>
          ) : (
            empty("Chưa có mô tả")
          )}
        </dd>
      </div>
    </dl>
  );
}

/** Shaped like the loaded page — header, tabs, the overview card — so nothing jumps when it arrives. */
function DetailSkeleton() {
  return (
    <div className="detail-skeleton" aria-busy="true" aria-label="Đang tải thông tin cuộc họp">
      <div className="record-head">
        <div className="record-head-main">
          <span className="skeleton detail-skeleton-title" />
          <span className="skeleton detail-skeleton-facts" />
        </div>
      </div>
      <div className="tabs" aria-hidden="true">
        {[96, 72, 112, 72].map((w, i) => (
          <span key={i} className="detail-skeleton-tab">
            <span className="skeleton" style={{ width: w }} />
          </span>
        ))}
      </div>
      <div className="detail-grid">
        {/* In a section, as the loaded tab is, so the card re-flows by the same width. */}
        <section>
          <div className="card record-overview">
            {Array.from({ length: 6 }, (_, i) => (
              <div
                key={i}
                className={`record-fact detail-skeleton-fact record-fact-${i % 2 ? "right" : "left"}`}
                style={{ gridRow: (i >> 1) + 1 }}
              >
                <span className="skeleton" />
                <span className="skeleton" />
              </div>
            ))}
          </div>
        </section>
        <div className="card detail-skeleton-aside">
          <span className="skeleton" />
          <span className="skeleton" />
          <span className="skeleton" />
        </div>
      </div>
    </div>
  );
}

/**
 * Whether to offer "join the call room" (SCRUM-41). Only an online or hybrid meeting in progress
 * has a room, so nothing is asked otherwise; and the backend answers 404 to someone who is not
 * invited (e.g. the organizer who is not a participant), which simply hides the button.
 * `usable` (ADR-0072): the room can be joined — LiveKit is configured and the server reached it — or null until known.
 */
function useCallRoom(meeting: Meeting) {
  const [state, setState] = useState<{ open: boolean; usable: boolean | null }>({
    open: false,
    usable: null,
  });
  const eligible = meeting.mode !== "InPerson" && meeting.status === "InProgress";

  useEffect(() => {
    if (!eligible) return;
    let cancelled = false;
    getMeetingCall(meeting.id)
      .then(
        (call) =>
          !cancelled &&
          setState({
            open: call.status === "Open",
            usable: call.status === "Open" && call.available && call.participantCount !== null,
          }),
      )
      .catch(() => !cancelled && setState({ open: false, usable: false }));
    return () => {
      cancelled = true;
    };
  }, [eligible, meeting.id]);

  return eligible ? state : { open: false, usable: null };
}

import { useToast } from "../../components/toastContext";
import { useMeetingEvents } from "../meetings/useMeetingEvents";

/**
 * Tells the people of an in-person or hybrid meeting, once, that the Secretary has turned the room mic on and the
 * meeting is being recorded (Lộc, 01/12/2026). The server says so only for the meeting's first take; the key in
 * sessionStorage keeps a second open page or a reconnect from saying it again. The Secretary, who pressed the switch,
 * is not told. Joining the page or reconnecting is not a take starting, so it does not say it then.
 */
export function useRoomMicStartedToast(meetingId: string, isSecretary: boolean) {
  const toast = useToast();
  useMeetingEvents(meetingId, () => {
    if (isSecretary) return;
    const key = `room-mic-started:${meetingId.toLowerCase()}`;
    try {
      if (sessionStorage.getItem(key)) return;
      sessionStorage.setItem(key, "1");
    } catch {
      // Storage refused (private window): telling twice is better than not at all.
    }
    toast.show("Thư ký đã bật micro thu âm. Cuộc họp đang được ghi âm.");
  }, ["roomMicStarted"], { onGap: false });
}

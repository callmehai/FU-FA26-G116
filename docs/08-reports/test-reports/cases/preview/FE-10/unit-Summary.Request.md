# Summary.Request — Unit (FE-10, TRANS)

Description: Requesting an AI summary draft: meeting status, existing draft and queueing.

Precondition: Meeting with a transcript.

## SummaryService.RequestAsync

Layer: Application · `backend/TrustCabinet.Application/Summaries/SummaryService.cs:113`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | 1. Meeting is Ended; actor is its current chair.<br>2. The AI server is configured for the meeting sensitivity; no draft exists yet. | meetingId: an Ended meeting; actorId: its current chair. | Return: Success with the fresh state (MSG384 "Đã gửi yêu cầu. Dự thảo sẽ tự hiện khi AI viết xong."); a Queued draft row is stored with the requester and time.<br>Exception: N/A<br>Log Message: Saved: Queued draft row with requester and request time. | Normal | UC-58 · BR-126, BR-127 · MSG384 |
| UTC002 | Meeting is Ended; actor takes part but is neither chair nor secretary. | meetingId: an Ended meeting; actorId: an ordinary member. | Return: Failure Forbidden (MSG385 "Chỉ Chủ toạ hoặc Thư ký được tạo, sửa và duyệt dự thảo."); nothing is queued.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · BR-126, BR-127 · MSG385 |
| UTC003 | Meeting is still Draft; actor is its current chair. | meetingId: a Draft meeting; actorId: its current chair. | Return: Failure WrongMeetingStatus (MSG386 "Chỉ tạo dự thảo khi cuộc họp đã kết thúc."); nothing is queued.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · BR-126, BR-127 · MSG386 |
| UTC004 | 1. Meeting is Ended; actor is its current chair.<br>2. A draft is already Queued. | meetingId: a meeting with a Queued draft; actorId: its current chair. | Return: Failure Busy (MSG387 "AI đang viết dự thảo, vui lòng chờ."); the waiting draft is untouched.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · MSG387 |
| UTC005 | 1. Meeting is Ended; actor is its current chair.<br>2. No AI server is configured. | meetingId: an Ended meeting; actorId: its current chair. | Return: Failure AiUnavailable (MSG394 "Máy AI chưa sẵn sàng. Liên hệ quản trị hệ thống."); nothing is queued, as the request would only fail later.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · BR-129 · MSG394 |
| UTC006 | Ended meeting with transcript lines; actor is the current Secretary; no draft is being written. | meetingId: that meeting; actorId: the Secretary. | Return: Success; the draft is queued.<br>Exception: N/A<br>Log Message: Audit row "summary.requested" (actor the Secretary, details role, summaryId, regenerated = false) saved in the same transaction as the queueing; a refused request writes none. | Normal | UC-58 · BR-010 · ADR-0109 |

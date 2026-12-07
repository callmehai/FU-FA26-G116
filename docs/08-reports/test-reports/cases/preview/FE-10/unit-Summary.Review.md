# Summary.Review — Unit (FE-10, TRANS)

Description: Editing and reviewing a summary draft.

Precondition: Summary draft exists.

## SummaryService.ReviewAsync

Layer: Application · `backend/TrustCabinet.Application/Summaries/SummaryService.cs:159`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | A Ready draft exists; actor is the current secretary. | meetingId: a meeting with a Ready draft; actorId: its current secretary; confirmed: true. | Return: Success with the fresh state (MSG391 "Đã duyệt dự thảo."); the draft is marked reviewed with reviewer and time, and other readers may see it from now on.<br>Exception: N/A<br>Log Message: Saved: reviewer and review time on the draft; audit row "summary.reviewed" naming the reviewer, saved with the mark. | Normal | UC-61 · BR-126, BR-127 · MSG391 |
| UTC002 | No draft exists yet; actor is the current secretary. | meetingId: a meeting without a draft; actorId: its current secretary; confirmed: true. | Return: Failure NotDrafted (MSG390); nothing is marked.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-61 · MSG390 |
| UTC003 | A Ready draft exists; actor takes part but is neither chair nor secretary. | meetingId: a meeting with a Ready draft; actorId: an ordinary member; confirmed: true. | Return: Failure Forbidden (MSG385); nothing is marked.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-61 · BR-126, BR-127 · MSG385 |
| UTC004 | A Ready draft exists, not yet reviewed; actor is the current secretary. | meetingId: a meeting with a Ready draft; actorId: its current secretary; confirmed: false. | Return: Failure NotConfirmed (MSG486); nothing is marked.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-61 · MSG486 |

# Summary.GetInputForAudit — Unit (FE-10, TRANS)

Description: AI draft minutes: what the AI was given, read from a "Tạo dự thảo AI" audit entry.

Precondition: Audit entries of AI draft requests.

## SummaryService.GetInputForAuditAsync

Layer: Application · `backend/TrustCabinet.Application/Summaries/SummaryService.cs:79`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | A "summary.requested" entry for a Thường meeting whose draft from that request is Ready with its stored input. | entryId: that entry. | Return: State "ready" with the meeting, the input (rules, facts, every call with step, prompt and answer), the model and the generation time.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-58 · BR-010 · ADR-0109 |
| UTC002 | The same entry while its draft is Queued. | entryId: that entry. | Return: State "pending" with no input.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-58 · ADR-0109 |
| UTC003 | The request failed (draft Failed). | entryId: that entry. | Return: State "failed" with no input.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · ADR-0109 |
| UTC004 | A later request rewrote the meeting's one draft. | entryId: the earlier entry. | Return: State "replaced" with no input.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-58 · ADR-0109 |
| UTC005 | A "summary.requested" entry of a Mật meeting with a Ready draft. | entryId: that entry. | Return: State "secret" with no input: nothing of a Mật meeting reaches the log.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · BR-081 · ADR-0109 |
| UTC006 | An audit entry of another action ("minutes.issued"). | entryId: that entry. | Return: Failure NotFound (404): only a request entry has an input.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-58 · ADR-0109 |

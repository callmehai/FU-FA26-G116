# VoiceIdRetention.EndUnconfirmed — Unit (FE-10, TRANS)

Description: Voice ID retention: an on-behalf consent unconfirmed after the period lapses.

Precondition: On-behalf consents of various ages.

## VoiceIdRetentionService.EndUnconfirmedAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdRetentionService.cs:65`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | An on-behalf consent recorded 30 days and 1 minute ago, unconfirmed, with 2 samples; ProxyConfirmationDays 30. | Run of the retention job. | Return: Returns 1; the consent is withdrawn and its samples and suggestions deleted.<br>Exception: N/A<br>Log Message: Audit row with reason "unconfirmed" (no actor); notification "Giọng mẫu thu hộ đã bị xoá" telling the person they did not confirm within 30 days. | Normal | UC-56b · BR-124 · ADR-0107, ADR-0110 |
| UTC002 | An on-behalf consent recorded 40 days ago that the person confirmed on day 5. | Run of the retention job. | Return: Returns 0; a confirmed on-behalf consent never lapses.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · ADR-0107 |
| UTC003 | An on-behalf consent recorded 29 days ago, unconfirmed. | Run of the retention job. | Return: Returns 0; the consent and samples stay until the period is over.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-56b · ADR-0107 |

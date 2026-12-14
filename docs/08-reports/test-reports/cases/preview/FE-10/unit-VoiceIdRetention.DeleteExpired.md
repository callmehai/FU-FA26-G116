# VoiceIdRetention.DeleteExpired — Unit (FE-10, TRANS)

Description: Voice ID retention: samples older than the retention period are deleted.

Precondition: Samples of various ages.

## VoiceIdRetentionService.DeleteExpiredAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdRetentionService.cs:91`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | A person with consent and 3 samples: two recorded 6 months and 1 day ago (one own, one proxy), one recorded last week; SampleRetentionMonths 6. | Run of the retention job. | Return: Returns 2; the two old samples are deleted; the recent one and the consent stay.<br>Exception: N/A<br>Log Message: Two audit rows "voice.sample_deleted" with reason "expired", recordedAt, retentionMonths 6 and scope "self" / "proxy"; one notification "Giọng mẫu Voice ID đã hết hạn". | Normal | UC-56b · BR-124 · ADR-0107 |
| UTC002 | A sample recorded exactly 6 months before now. | Run of the retention job. | Return: Returns 1: a sample is deleted on the day its 6 months end.<br>Exception: N/A<br>Log Message: Audit row with reason "expired". | Boundary | UC-56b · ADR-0107 |
| UTC003 | Samples all younger than 6 months. | Run of the retention job. | Return: Returns 0; nothing is deleted and nobody is told.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · ADR-0107 |

# VoiceIdRetention.WarnExpiring — Unit (FE-10, TRANS)

Description: Voice ID retention: the person is warned once before samples expire.

Precondition: Samples close to expiry.

## VoiceIdRetentionService.WarnExpiringAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdRetentionService.cs:125`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | A sample that expires in 13 days, never warned; ExpiryWarningDays 14. | Run of the retention job. | Return: Returns 1; the sample is marked warned.<br>Exception: N/A<br>Log Message: Notification "Giọng mẫu Voice ID sắp hết hạn": "1 giọng mẫu của bạn sẽ bị xoá từ ngày <dd/MM/yyyy> vì mỗi giọng mẫu chỉ lưu 6 tháng…". | Normal | UC-56b · ADR-0107 |
| UTC002 | The same sample, already warned by the previous run. | Run of the retention job again. | Return: Returns 0; the person is not told twice.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · ADR-0107 |
| UTC003 | A sample that expires in 15 days. | Run of the retention job. | Return: Returns 0: not earlier than 14 days before.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-56b · ADR-0107 |

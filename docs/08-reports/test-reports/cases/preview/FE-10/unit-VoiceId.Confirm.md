# VoiceId.Confirm — Unit (FE-10, TRANS)

Description: Voice ID: the person confirms the consent a collector recorded for them.

Precondition: User with an on-behalf consent waiting.

## VoiceIdService.ConfirmAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdService.cs:134`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | The person has an on-behalf consent recorded by collector Nguyễn Thu (GrantedById set, not confirmed, not withdrawn) 10 days ago, with 2 proxy samples. Its notice is 1.6. | actorId: the person; noticeVersion: "1.7". | Return: Success with the profile (MSG489 "Đã xác nhận đồng ý Voice ID. Giọng mẫu của bạn được dùng để nhận ra bạn."); ConfirmedAt = now; the consent is now on notice 1.7; both samples stay.<br>Exception: N/A<br>Log Message: Audit row "voice.consent_confirmed" by the person with grantedById = the collector, from 1.6 to 1.7 and the purpose. | Normal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG489 |
| UTC002 | The person has an on-behalf consent recorded by collector Nguyễn Thu (GrantedById set, not confirmed, not withdrawn) 10 days ago, with 2 proxy samples. | actorId: the person; noticeVersion: "1.6". | Return: Failure Invalid (400 MSG313) with the field error "Nội dung thông báo đã thay đổi. Hãy tải lại trang và đọc lại trước khi đồng ý."; nothing changes.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG313 |
| UTC003 | The person granted Voice ID themself. | actorId: the person; noticeVersion: "1.7". | Return: Failure NothingToConfirm (409 MSG491 "Không có đồng ý Voice ID nào đang chờ bạn xác nhận.").<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG491 |
| UTC004 | An on-behalf consent recorded 31 days ago, not yet ended. | actorId: the person; noticeVersion: "1.7". | Return: Failure NothingToConfirm (409 MSG491): the period is over.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-56b · BR-116, BR-124 · ADR-0107 · MSG491 |

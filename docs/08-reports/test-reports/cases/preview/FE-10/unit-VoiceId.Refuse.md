# VoiceId.Refuse — Unit (FE-10, TRANS)

Description: Voice ID: the person refuses the consent a collector recorded for them.

Precondition: User with an on-behalf consent waiting.

## VoiceIdService.RefuseAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdService.cs:157`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | The person has an on-behalf consent recorded by collector Nguyễn Thu (GrantedById set, not confirmed, not withdrawn) 10 days ago, with 2 proxy samples. | actorId: the person. | Return: Success with the profile showing no consent (MSG490 "Đã từ chối Voice ID và xoá toàn bộ giọng mẫu người khác thu hộ bạn."); every sample and machine speaker suggestion of the person is gone.<br>Exception: N/A<br>Log Message: One transaction under the consent lock: consent withdrawn, samples and suggestions deleted, audit row with reason "refused". | Normal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG490 |
| UTC002 | The person granted Voice ID themself, with samples. | actorId: the person. | Return: Failure NothingToConfirm (409 MSG491); the own consent and its samples stay: an own consent is never refused this way.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG491 |
| UTC003 | 1. The person has an on-behalf consent recorded by collector Nguyễn Thu (GrantedById set, not confirmed, not withdrawn) 10 days ago, with 2 proxy samples.<br>2. The database fails while erasing. | actorId: the person. | Return: Failure SaveFailed (503 MSG315); the transaction is rolled back, so the consent and samples stay.<br>Exception: PersistenceException caught.<br>Log Message: Error log "Failed to refuse the Voice ID consent of {UserId}". | Abnormal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG315 |

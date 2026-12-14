# VoiceId.GetConfirmation — Unit (FE-10, TRANS)

Description: Voice ID: what an on-behalf consent waiting for the person shows them.

Precondition: User with and without an on-behalf consent waiting.

## VoiceIdService.GetConfirmationAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdService.cs:108`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | The person has an on-behalf consent recorded by collector Nguyễn Thu (GrantedById set, not confirmed, not withdrawn) 10 days ago, with 2 proxy samples. | actorId: the person. | Return: Pending = true; grantedAt = 10 days ago; confirmBy = grantedAt + 30 days; sampleCount 2; collectedBy ["Nguyễn Thu"]; the current notice 1.7, its purpose, controller, retention 6 months and period 30 days.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · BR-116, BR-124 · ADR-0107 |
| UTC002 | The person granted Voice ID themself (no GrantedById). | actorId: the person. | Return: Pending = false with no date and no collector; the notice fields are still filled.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · BR-116, BR-124 · ADR-0107 |
| UTC003 | An on-behalf consent recorded 31 days ago, not yet ended by the retention job. | actorId: the person. | Return: Pending = false: once the period is over the consent only waits to lapse.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-56b · BR-116, BR-124 · ADR-0107 |

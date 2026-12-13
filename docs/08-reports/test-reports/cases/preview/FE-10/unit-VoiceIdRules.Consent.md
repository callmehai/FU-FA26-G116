# VoiceIdRules.Consent — Unit (FE-10, TRANS)

Description: Voice ID rules: waiting on-behalf consent, use for matching, confirmation deadline and sample expiry.

Precondition: None: pure functions.

## VoiceIdRules.AwaitsConfirmation

Layer: Domain · `backend/TrustCabinet.Domain/VoiceId/VoiceIdRuleTypes.cs:51`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | Consent with GrantedById set, ConfirmedAt and WithdrawnAt empty. | consent: that consent. | Return: Return true.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · BR-116, BR-124 · ADR-0107 |
| UTC002 | Consent the person gave themself (no GrantedById), or an on-behalf one already confirmed. | consent: each. | Return: Return false for both.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · BR-116, BR-124 · ADR-0107 |

## VoiceIdRules.UsableForMatching

Layer: Domain · `backend/TrustCabinet.Domain/VoiceId/VoiceIdRuleTypes.cs:59`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC003 | An on-behalf consent waiting for confirmation, not withdrawn. | consent: that consent. | Return: Return true: ADR-0110 uses its samples straight away.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · ADR-0110 |
| UTC004 | A withdrawn consent. | consent: that consent. | Return: Return false.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · ADR-0110 |

## VoiceIdRules.ConfirmBy

Layer: Domain · `backend/TrustCabinet.Domain/VoiceId/VoiceIdRuleTypes.cs:62`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC005 | Consent granted 2026-12-12T03:00:00Z. | consent: that consent; confirmationDays: 30. | Return: Return 2027-01-11T03:00:00Z.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · BR-116, BR-124 · ADR-0107 |

## VoiceIdRules.ExpiresAt

Layer: Domain · `backend/TrustCabinet.Domain/VoiceId/VoiceIdRuleTypes.cs:67`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC006 | Sample recorded 2026-06-12T03:00:00Z. | sample: that sample; retentionMonths: 6. | Return: Return 2026-12-12T03:00:00Z.<br>Exception: N/A<br>Log Message: N/A | Normal | UC-56b · ADR-0107 |

## VoiceIdRules.ExpiresAt

Layer: Domain · `backend/TrustCabinet.Domain/VoiceId/VoiceIdRuleTypes.cs:67`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC007 | None. | recordedAt: 2026-08-31T03:00:00Z; retentionMonths: 6. | Return: Return 2027-02-28T03:00:00Z: a month without the 31st ends on its last day.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-56b · ADR-0107 |

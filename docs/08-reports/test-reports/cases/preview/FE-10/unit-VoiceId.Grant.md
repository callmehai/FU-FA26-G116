# VoiceId.Grant — Unit (FE-10, TRANS)

Description: Voice ID consent: grant and withdraw, with erasure on withdrawal.

Precondition: User with and without consent.

## VoiceIdService.GrantAsync

Layer: Application · `backend/TrustCabinet.Application/VoiceId/VoiceIdService.cs:37`

| ID | Pre-conditions | Inputs | Expected | Type | Note |
|---|---|---|---|---|---|
| UTC001 | User has no active consent. | actorId: a user without consent; noticeVersion: the current notice "1.7". | Return: Success with the voice profile showing the new consent (MSG305 "Đã bật nhận diện giọng nói cho tài khoản của bạn.").<br>Exception: N/A<br>Log Message: Saved: consent row with the current notice 1.7 and its purpose; audit row records the grant. | Normal | UC-56b · BR-116 · BR-116, BR-124 · MSG305 |
| UTC002 | User consented to notice "1.2" and keeps voice samples. | actorId: a user consented to "1.2"; noticeVersion: the current notice "1.7". | Return: Success (MSG305); the consent is renewed in place to the current notice 1.7 and the samples stay.<br>Exception: N/A<br>Log Message: Saved: consent notice renewed; audit row records the renewal with the old and new versions. | Normal | UC-56b · BR-116, BR-124 · MSG305 |
| UTC003 | Current notice is "1.7". | actorId: a user; noticeVersion: "1.2". | Return: Failure Invalid (MSG313); errors[noticeVersion] = ["Nội dung thông báo đã thay đổi. Hãy tải lại trang và đọc lại trước khi đồng ý."]; nothing is stored.<br>Exception: N/A<br>Log Message: N/A | Abnormal | UC-56b · BR-116, BR-124 · MSG313 |
| UTC004 | User sends no notice version. | actorId: a user; noticeVersion: blank. | Return: Failure Invalid (MSG313); consent is to the words the person actually read, so a missing version is refused.<br>Exception: N/A<br>Log Message: N/A | Boundary | UC-56b · BR-116, BR-124 · MSG313 |
| UTC005 | The person has an on-behalf consent recorded by collector Nguyễn Thu (GrantedById set, not confirmed, not withdrawn) 10 days ago, with 2 proxy samples. | actorId: the person; noticeVersion: "1.7". | Return: Success with the profile (MSG305); the waiting on-behalf consent is confirmed instead of a second consent being made.<br>Exception: N/A<br>Log Message: Audit row "voice.consent_confirmed" naming the collector. | Normal | UC-56b · BR-116, BR-124 · ADR-0107 · MSG305 |

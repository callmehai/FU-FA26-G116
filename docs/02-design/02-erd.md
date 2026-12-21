# Mô hình dữ liệu (ERD)

**Hiện thực Backend SCRUM-26 (20/10/2026):** thêm `AttendanceVersion` (`bigint NOT NULL DEFAULT 0`) vào `MeetingParticipant` và `MeetingGuestInvitation`; chỉ tăng khi attendance đổi, không tăng theo response/role. Tái sử dụng Attendance/AttendanceRecordedById/AttendanceRecordedAt và AuditLog. Giữ nguyên dữ liệu legacy, không thêm bảng/index/trigger. Đây là thuộc tính kỹ thuật của schema hiện thực; không thay đổi số thực thể hay các hình mô hình mục tiêu. [ADR-0025](../05-decisions/0025-version-rieng-cho-diem-danh.md), [contract và migration](../03-api/10-diem-danh.md).

**Hiện thực Backend SCRUM-20 / SCRUM-97 theo PO 20/10/2026:** MeetingParticipant có AssignmentStatus/RemovedAt/RemovedById/InitialInvitationDeliveryKey; Meeting có ParticipantsRevision. Hai bảng mới: MeetingGuestInvitation, MeetingInvitationDispatch. Không có bảng quyền bổ sung; quyền roster theo current Chair/Secretary active. Unique current assignment/Guest email/Chair; ứng dụng giữ đúng một Chair, migration backfill creator khi thiếu. Guest credential/profile/session production thuộc SCRUM-59. Chi tiết: [API §6](../03-api/09-thanh-phan-tham-du.md#6-migration-và-delivery), [ADR-0021](../05-decisions/0021-vong-doi-thanh-phan-va-y-dinh-gui-thu.md). Hình mục tiêu bên dưới chưa phải snapshot schema hiện thực.

**Hiện thực Backend SCRUM-116 / UC-04 (30/10/2026):** hai bảng kỹ thuật `guest_verification_challenges` (mã OTP, chỉ lưu HMAC, số lần sai, thời điểm tiêu thụ) và `guest_sessions` (phiên Khách đã xác minh email, hạn 12 giờ, `revoked_at` khi đăng xuất), cùng khoá ngoại tới `meeting_guest_invitations` và xoá theo lời mời; `meeting_guest_invitations` thêm `self_declared_display_name`, `self_declared_job_title` (UC-04, tách khỏi `invited_name`/`email`). Không tạo `users` hay `meeting_participants` cho Khách. Từ 03/11/2026 `GuestSession` là **thực thể của mô hình đích** (một lời mời có nhiều phiên, mỗi thiết bị một phiên), còn `guest_verification_challenges` vẫn là bảng kỹ thuật không vẽ trong ERD. Chi tiết: [API UC-04 §6](../03-api/16-truy-cap-khach-uc04.md#6-lưu-trữ).

Tài liệu này mô tả **mô hình dữ liệu khái niệm/logic mục tiêu** của TrustCabinet để làm nguồn cho Report 3, không phải bản trích xuất schema hiện tại. Mô hình đích có đúng **36 thực thể nghiệp vụ/dữ liệu** (thêm `Folder` ngày 13/10/2026, ADR-0018; `GuestSession` và `TranscriptSpeaker` ngày 03/11/2026; `SpeechClip`, `VoiceConsent` và `VoiceSample` ngày 03/11/2026 — `SpeechClip` có từ SCRUM-109 mà tài liệu này bỏ sót, hai bảng Voice ID theo ADR-0027; `CalendarShare` SCRUM-142; `AiProviderSetting` của SCRUM-36 đã bỏ ngày 27/11/2026 theo [ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)). Bốn bảng nối (`MeetingDocumentAgendaItem`, `VoteEligibleVoter`, `VoteDocument`, `DocumentReadConfirmation`) không tính vào 36. Report 3 §I.3.2 hiện vẫn liệt kê 35 thực thể — thiếu `CalendarShare`, chờ note BA Final Review của SCRUM-36/SCRUM-142 đưa vào; hai bảng này đã triển khai nên hình ở [13-erd/](../13-erd/README.md) vẽ đủ 36. Hệ thống được triển khai bằng EF Core code-first và PostgreSQL; thay đổi ERD không tự thay đổi entity, cấu hình, schema hay migration.

**ERD thực thể–quan hệ:** [file drawio chỉnh sửa được](../13-erd/chen/trustcabinet-erd-chen.drawio) và
[ảnh toàn bộ mô hình](../13-erd/chen/trustcabinet-erd-chen.drawio.png). Một ảnh chứa toàn bộ
35 thực thể hình chữ nhật và 59 quan hệ hình thoi; action trong hình thoi dùng tiếng Anh.
Bản dạng bảng ở [13-erd/muc-tieu](../13-erd/muc-tieu/README.md) vẽ lại theo code ngày 15/11/2026
(sinh từ EF model snapshot bằng `scripts/draw_erd.py`): 42 bảng lúc đó — 37 thực thể (kể cả `AiProviderSetting`, nay đã bỏ), bốn bảng nối
`MeetingDocumentAgendaItem`, `VoteEligibleVoter`, `VoteDocument`, `DocumentReadConfirmation`, và bảng
kỹ thuật `GuestVerificationChallenge`.
Bội số thể hiện bằng đầu nối crow’s foot, không ghi số trên đường nối. Sơ đồ bỏ thuộc tính
để tập trung vào thực thể và quan hệ, bố trí quanh Meeting và User theo DB design hiện có.
[Bản dạng bảng](../13-erd/muc-tieu/README.md) được giữ để đối chiếu các thuộc tính và thiết kế dữ liệu.

**Mã hoá lúc lưu (SCRUM-292, [ADR-0105](../05-decisions/0105-ma-hoa-du-lieu-luc-luu.md)):** tám cột lưu dạng `enc:v1:<base64>`
(AES-256-GCM, dữ liệu liên kết là tên cột): `meeting_summaries.content`, `meeting_summaries.ai_input` (dữ liệu AI đã dùng để viết dự thảo, thêm ngày 12/12/2026, [ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)), `meeting_minutes.content`, `meeting_minutes.rejection_reason`,
`voting_sessions.conclusion`, `voting_sessions.conclusion_note`, `voting_options.ballot_count` (đổi `int` → `text`) và
`vote_choices.voting_option` (thay `voting_option_id`, bỏ khoá ngoại và hai index). Giá trị chưa có tiền tố là dữ liệu cũ, vẫn đọc được.
Thuộc tính trong ERD giữ kiểu nghiệp vụ; cột vật lý là `text`. `DatabaseModelTests` liệt kê đúng tám cột này.

Hiện thực: EF Core 10 code-first, PostgreSQL qua Npgsql
([ADR-0003](../05-decisions/0003-chon-postgresql-thay-cho-sql-server.md)). Entity ở
[backend/TrustCabinet.Domain/Entities/](../../backend/TrustCabinet.Domain/Entities/), cấu hình bảng
ở [backend/TrustCabinet.Infrastructure/Configurations/](../../backend/TrustCabinet.Infrastructure/Configurations/).
Cách chạy: [03-co-so-du-lieu.md](03-co-so-du-lieu.md).

Thứ tự nguồn sự thật khi có khác biệt: **Requirement/Use Case/Business Rules mới nhất → ADR đã chốt và còn phù hợp → code hiện tại để xác định trạng thái triển khai**. Vì vậy code có thể cần migration hoặc tái cấu trúc để đạt mô hình đích. Xung đột giữa mô hình đích và ADR được nêu ở cuối tài liệu; phạm vi này không sửa ADR.

Vòng đời Meeting là `Draft → WaitingApproval → Approved | Rejected → Published → InProgress → Ended`; Meeting bị từ chối có thể được gửi duyệt lại. Trạng thái biên bản nằm ở `MeetingMinutes.Status`. Một Meeting là một buổi họp và tự mang lịch dự kiến; không có MeetingSession ([ADR-0013](../05-decisions/0013-mot-cuoc-hop-la-mot-buoi-hop.md)). Biểu quyết chỉ diễn ra khi Meeting `InProgress` ([ADR-0014](../05-decisions/0014-bieu-quyet-chi-trong-cuoc-hop.md)).

## Trạng thái triển khai

Các trạng thái dưới đây nói về code/schema hiện tại. `NOT IMPLEMENTED` là entity của mô hình đích chưa tồn tại trong domain/schema; không được hiểu là bảng hiện có.

| Entity | Mục đích trong mô hình đích | Trạng thái code | Thay đổi cần thiết |
|---|---|---|---|
| User | Tài khoản nội bộ | IMPLEMENTED | Giữ. |
| Role | Vai trò RBAC cấp hệ thống | IMPLEMENTED | Giữ; độc lập với MeetingRole. |
| RoleCapability | Quyền năng gắn với Role | IMPLEMENTED | Giữ. |
| CalendarShare | Chủ lịch cho một người xem thấy bận/rảnh (SCRUM-142) | IMPLEMENTED | Migration `AddCalendarShares`; xem mục 10. |
| Meeting | Hồ sơ, lịch và vòng đời cuộc họp (một cuộc họp = một buổi họp) | IMPLEMENTED | Đã có `PlannedStartTime`, `PlannedEndTime`, `ActualStartedAt`, `ActualEndedAt`, `OnlineLink`; đã bỏ `Sessions`, `MinutesIssued`, `Archived` (migration `MeetingOwnsScheduleDropSessions`, ADR-0013). |
| MeetingStatusHistory | Bằng chứng chuyển trạng thái | NEED MIGRATION / RESTRUCTURE | Giữ append-only; đồng bộ vòng đời đích. |
| MeetingParticipant | Phân công người tham dự nội bộ | NEED MIGRATION / RESTRUCTURE | Bỏ Guest; hỗ trợ phân công Current/Removed và lưu lịch sử. |
| MeetingGuestInvitation | Lời mời khách ngoài theo cuộc họp | IMPLEMENTED (SCRUM-20, tên tự khai SCRUM-116) | Entity riêng; khách không phải User/người tham dự nội bộ. Không lưu token (link token suy ra bằng HMAC từ id lời mời), không có hạn riêng; "đã xác minh" là một dòng `GuestSession`. |
| AgendaItem | Mục nghị sự của cuộc họp | IMPLEMENTED (SCRUM-98) | MeetingId; Pending/InProgress/Done; presenter Internal/Guest; kết luận và author/time; bỏ duration, giữ tên lịch sử. |
| Notification | Thông báo của User | IMPLEMENTED | Giữ User bắt buộc, Meeting tùy chọn. |
| Document | Một dòng trong kho cá nhân, trỏ tới một StoredFile | IMPLEMENTED (SCRUM-107) | OwnerId, FolderId, StoredFileId, FileName (ADR-0018); không còn Category (PO bỏ "Phân loại" 22/10/2026). |
| StoredFile | File bất biến trong kho đối tượng; kho cá nhân và cuộc họp chỉ tham chiếu tới nó | IMPLEMENTED (SCRUM-107) | Thay `DocumentVersion`; có OriginalFileName, PageCount, UploadedAt, PurgedAt (ADR-0018). Byte nằm trên kho tệp S3 (SeaweedFS); job dọn file mồ côi ghi PurgedAt. |
| Folder | Thư mục trong kho cá nhân, lồng tối đa 5 cấp (như AI-eCabinet) | IMPLEMENTED (SCRUM-107, bảng) | `MeetingId` cho thư mục tự tạo khi tải thẳng vào cuộc họp, duy nhất theo (OwnerId, MeetingId) (ADR-0018). Giới hạn 5 cấp và thao tác thư mục thuộc UC-41 (SCRUM-58). |
| MeetingDocument | Một dòng tài liệu trong cuộc họp, trỏ tới một StoredFile | IMPLEMENTED (SCRUM-107) | Tham chiếu StoredFile (không chép byte), Document nguồn tuỳ chọn (SetNull), gỡ bằng RemovedAt; unique (MeetingId, StoredFileId) khi RemovedAt null (ADR-0018). |
| MeetingDocumentAgendaItem | Bảng nối tài liệu cuộc họp ↔ mục nghị sự (Entity 20a, bảng nối, không tính vào 36 thực thể) | IMPLEMENTED (SCRUM-107, bảng) | Theo ADR-0020: thay cột `AgendaItemId` đơn. Adapter Agenda đã hỗ trợ nhiều mục mỗi tài liệu trong SCRUM-98. |
| DocumentComment | Góp ý trong ngữ cảnh tài liệu đính kèm cuộc họp | IMPLEMENTED (SCRUM-107, bảng) | MeetingDocumentId; AuthorId nullable, GuestInvitationId (ADR-0016), check đúng một tác giả. Trả lời một cấp (UC-38) do SCRUM-23 kiểm. |
| SpeakingRequest | Yêu cầu/lượt phát biểu | IMPLEMENTED (SCRUM-27, có endpoint) | Người giơ tay là thành viên (`UserId`) hoặc Khách (`GuestInvitationId`), check đúng một trong hai. Mỗi người một yêu cầu đang mở (`Queued`/`Invited`/`Speaking`) và mỗi cuộc họp tối đa một yêu cầu `Invited`/`Speaking`, cả hai do unique index có điều kiện ép (BR-104–BR-106). Giữ `InvitedAt`, `StartedAt`, `EndedAt` cho biên bản (BR-104–BR-106). |
| MeetingNote | Ghi chú thư ký | IMPLEMENTED | Giữ. |
| VotingSession | Một lần biểu quyết trong cuộc họp | IMPLEMENTED (bảng); đổi theo mô hình đích ở SCRUM-96 | Mô hình đích bỏ `Kind`, `OpensAt`, `ClosesAt` và `AgendaItemId` — Vote thuộc Meeting, không gắn mục nghị sự (BR-086, BR-087, ADR-0014/0019); thêm `OpenedAt`, `EligibleRoles` (Chủ toạ chọn vai trò được bỏ phiếu, UC-63), `Conclusion` Passed/NotPassed/Deferred, `ConclusionNote`, `ConcludedById`, `ConcludedAt` (BR-099). Tối đa một Vote `Open` mỗi Meeting do unique index có điều kiện ép (BR-090). |
| VotingOption | Phương án | IMPLEMENTED | `BallotCount` là tally của mọi phiếu, kể cả phiếu kín (SCRUM-28). |
| VoteReceipt | Bằng chứng người bỏ phiếu đã bỏ phiếu | IMPLEMENTED (bảng); Guest thêm ở SCRUM-96 | Người bỏ phiếu là đúng một trong `VoterId` (User) và `GuestInvitationId` (Guest, ADR-0016); duy nhất theo (session, voter) và (session, guest). |
| VoteChoice | Ai chọn gì trong phiếu **công khai** | IMPLEMENTED; Guest thêm ở SCRUM-96 | Phiếu kín không ghi dòng nào (SCRUM-28, migration `SecretBallotsCountedOnOptions`). Đúng một trong `VoterId` và `GuestInvitationId`; không có `CastAt`. Xem “Biểu quyết ẩn danh”. |
| VoteEligibleVoter | Bảng nối Vote ↔ người được bỏ phiếu, chốt lúc mở (bảng nối, không tính vào 36 thực thể) | PLANNED (SCRUM-96) | Đúng một trong `UserId` và `GuestInvitationId`; duy nhất theo (session, user) và (session, guest). Sinh từ `EligibleRoles` và quyền truy cập Meeting lúc mở; điểm danh không ảnh hưởng (BR-091). |
| VoteDocument | Bảng nối Vote ↔ tài liệu cuộc họp (bảng nối, không tính vào 36 thực thể) | IMPLEMENTED (bảng: migration `VotesBelongToMeetingWithEligibleVotersAndDocuments`; endpoint: SCRUM-96) | Khoá (VotingSessionId, MeetingDocumentId). Gắn/gỡ chỉ khi Vote `Draft`, chốt khi mở (UC-68a, BR-094, BR-095); gỡ không xoá tài liệu khỏi cuộc họp (UC-68b). |
| DocumentReadConfirmation | Xác nhận đã đọc một tài liệu cuộc họp (UC-42); dùng chung mọi Vote gắn cùng tài liệu (bảng nối tài liệu ↔ người đọc, không tính vào 36 thực thể) | IMPLEMENTED (SCRUM-96, migration `DocumentReadConfirmations`) | Đúng một trong `UserId` và `GuestInvitationId`; duy nhất theo (MeetingDocumentId, user) và (MeetingDocumentId, guest). Không liên kết `VoteChoice` (UC-42, BR-096, BR-097). Client phải đã tới trang cuối rồi mới xác nhận (UC-42). |
| Recording | Bản ghi âm do Thư ký upload | NEED MIGRATION / RESTRUCTURE | Thêm `UploadedById`; `Source` (enum lưu chuỗi) có thêm `Combined` (bản tổng hợp họp kết hợp, ADR-0061, SCRUM-153; họp trực tuyến từ ADR-0069); giữ consent, mục đích, lưu giữ và xóa dữ liệu cá nhân. |
| Transcript | Transcript của Recording | IMPLEMENTED | Tối đa một cho mỗi Recording. |
| TranscriptSegment | Đoạn transcript | IMPLEMENTED | Giữ. `SpeakerAssignedById`/`SpeakerAssignedAt` (có thể null): Thư ký chuyển câu sang giọng khác, để chuyển chữ lại chuyển câu thêm lần nữa ([ADR-0077](../05-decisions/0077-giu-phan-sua-tay-khi-go-bang-lai.md)). `WordStartsMs` (`bigint[]`, có thể null): mốc bắt đầu của từng từ do worker đo, để bản gỡ băng tô theo từng từ khi phát; xoá khi Thư ký sửa chữ. `WordConfidence` (`integer[]`, có thể null): độ chắc của máy nhận dạng với từng từ (0–100, lấy token kém chắc nhất của từ), để FE tô vàng nhạt từ máy không chắc; cùng quy tắc null như `WordStartsMs` (họp thử 21/11/2026). |
| TranscriptSpeaker | Một giọng trong bản gỡ băng và người được gán tên (SCRUM-35) | IMPLEMENTED (migration `TranscriptSpeakerGuest`) | `TranscriptId`, `Label` (SPEAKER_00…), `SpeechMs`; máy gợi ý `SuggestedUserId` + `SuggestionScore`, và từ 03/11/2026 (ADR-0045) tự **điền** `AssignedUserId` khi điểm khớp đạt ngưỡng tự gán (mặc định 0,75) và người đó đã đồng ý thông báo 1.2; Thư ký gán hoặc đổi sang `AssignedUserId` **hoặc** `AssignedGuestId` (Khách còn lời mời). `AssignedById` rỗng nghĩa là máy điền, có người là Thư ký điền; cờ `autoAssigned` chỉ có trong phản hồi API, không lưu. Không lưu vector giọng. |
| MeetingMinutes | Phiên bản biên bản | IMPLEMENTED (migration `MinutesApproval`) | Trạng thái `Draft`/`WaitingApproval`/`Rejected`/`Issued`/`Superseded` theo luồng SCRUM-33 đã chốt: Thư ký gửi duyệt, Chủ tọa duyệt là ban hành, trả lại kèm lý do (`RejectionReason`, tối đa 2.000 ký tự); `SubmittedById`, `ReturnedById`, `ReturnedAt` ghi ai gửi, ai trả lại. Chủ tọa ban hành bất cứ lúc nào sau khi họp kết thúc, Thư ký gửi duyệt hay chưa (ADR-0106), nên không lưu người sửa sau cùng: cột `LastEditedById` thêm ở migration `MinutesLastEditor` (03/12/2026) đã bỏ ở migration `DropMinutesLastEditor` (12/12/2026). Không ghi đè bản đã ban hành: đính chính là revision mới trỏ `SupersedesId` về bản cũ, bản cũ thành `Superseded` khi bản mới ban hành. Không ký số theo PO 14/11/2026 (SCRUM-37 đóng); bảng `minutes_signatures` đã xoá (migration `DropMinutesSignature`). |
| MeetingSummary | Dự thảo AI hiện hành của cuộc họp (SCRUM-36, [ADR-0054](../05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md)) | IMPLEMENTED (migration `AiMeetingSummaryJob`) | Tối đa một mỗi Meeting. `Content` là JSON 3 mục I–III và khoảng giờ lời thoại của từng phần. `Status` Queued/Running/Ready/Failed là hàng chờ của máy AI (`RequestedById`, `RequestedAt`, `ErrorMessage`). Duyệt = `ReviewedById`/`ReviewedAt`: trước đó chỉ Chủ toạ, Thư ký thấy; sửa (`EditedById`, `EditedAt`) thì bỏ duyệt. Duyệt và công bố gộp làm một bước, khác dự kiến cũ (Draft/Approved/Published). `AiInput` (migration `AddSummaryAiInput`, [ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)) giữ nguyên văn dữ liệu AI đã dùng, thay cùng `Content`. |
| AiPrompt | Lời dặn AI của dự thảo biên bản mà quản trị đã sửa ([ADR-0115](../05-decisions/0115-quan-tri-sua-loi-dan-ai.md)) | IMPLEMENTED (migration `AddAiPrompts`) | `Key` duy nhất (`rules`, `part`, `merge`, `overview`), `Text` (tối đa 8.000 ký tự, service kiểm), `UpdatedById` (SetNull khi xoá tài khoản). Chỉ lời dặn đã sửa mới có dòng; khôi phục mặc định xoá dòng. Không liên kết cuộc họp; dự thảo đọc bộ lời dặn lúc bắt đầu viết. |
| EmailMessage | Bản ghi gửi email/outbox | IMPLEMENTED | Giữ khóa chống trùng và thông tin thử gửi lại; id thư phía Resend và kết quả giao thư từ webhook ([ADR-0031](../05-decisions/0031-gui-email-qua-resend.md)). |
| AuditLogEntry | Bằng chứng kiểm toán nghiệp vụ | IMPLEMENTED | Chỉ ghi thêm. |
| CallSession | Lượt gọi hoặc phòng trực tuyến | NEED MIGRATION / RESTRUCTURE | StartedById nullable; phòng gắn với Meeting. |
| CallParticipant | Một lượt kết nối của User hoặc khách | DONE (SCRUM-59) | UserId XOR GuestSessionId (`ck_call_participants_one_member`). Tối đa một lượt đang mở (`left_at IS NULL`) cho mỗi người trong một phiên: unique index `ux_call_participants_open_user_stint` / `ux_call_participants_open_guest_stint`. |
| GuestSession | Phiên Khách đã xác minh email; hạn 12 giờ, thu hồi khi Khách tự thoát hoặc lời mời bị thu hồi | IMPLEMENTED (SCRUM-116, bảng `guest_sessions`) | `InvitationId` → `MeetingGuestInvitation`; một lời mời có nhiều phiên (mỗi thiết bị một phiên); `ExpiresAt`, `RevokedAt`; xoá theo lời mời. Lượt vào/ra phòng họp trỏ tới phiên qua `CallParticipant.GuestSessionId`. |
| SpeechClip | Một câu nói thu từ chính micro của người dự họp, kèm âm thanh để nghe lại từng câu | IMPLEMENTED (SCRUM-109, bảng `speech_clips`; Khách từ SCRUM-129) | `MeetingId`; người nói là **đúng một** trong `SpeakerId` (thành viên) và `GuestInvitationId` (Khách — gắn với **lời mời**, không với phiên; ADR-0051), ràng buộc `ck_speech_clips_one_speaker`; `ClientClipId` chống gửi trùng khi mất mạng; `StartedAt`, `DurationMs`, `Text`, `EditedById/EditedAt` (Thư ký sửa chữ), `ExcludedAt/ExcludedById/ExclusionReason` (loại khỏi bản ghi, không xoá), `Segments` (jsonb, số đo tiếng lọt giữa các micro — ADR-0038, kèm `WordStartsMs` mốc từng từ và `WordConfidence` độ chắc từng từ), `AudioPath`/`AudioContentType`, `Peaks` (dạng sóng). Là dữ liệu cá nhân: xoá cùng hạn với bản ghi (`Recordings:RetentionDays`, ADR-0040). |
| VoiceConsent | Sự đồng ý Voice ID của một người, tách hẳn khỏi đồng ý ghi âm | IMPLEMENTED (SCRUM-35, bảng `voice_consents`, ADR-0027, ADR-0060) | `UserId` (mỗi người tối đa một dòng đang hiệu lực, cho cả mẫu tự thu lẫn mẫu thu hộ — ADR-0060), `GrantedAt`, `NoticeVersion` (bản câu thông báo đã đọc), `Purpose`, `WithdrawnAt` (một lần, **không hồi**), `GrantedById` (người thu hộ đã ghi nhận đồng ý thay, rỗng khi tự đồng ý — ADR-0104) + `ConfirmedAt` (chính chủ xác nhận; có `GrantedById` mà chưa có `ConfirmedAt` là đồng ý chờ xác nhận, mẫu chưa được dùng, quá 30 ngày thì kết thúc — [ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)); rút đồng ý là xoá mọi giọng mẫu và lần đồng ý lại tạo dòng mới. Giọng dùng để nhận người là **dữ liệu cá nhân nhạy cảm** theo Luật 91/2025/QH15. |
| VoiceSample | Một mẫu giọng đã mã hoá, dùng để gợi ý tên người nói | IMPLEMENTED (SCRUM-35, bảng `voice_samples`, ADR-0027) | `UserId`, `ConsentId`; `Ciphertext` (AES-256-GCM: nonce + ciphertext + tag, gắn người/mẫu/model), `EmbeddingModel` (`eres2net-base-200k@<sha12>`), `SpeechMs`, `AudioCiphertext` + `AudioContentType` (bản ghi gốc, cũng mã hoá, để chủ nhân nghe lại), `CollectedById` (người có quyền thu hộ đã thu mẫu này — ADR-0073, ADR-0075) + `MeetingId` (chỉ còn với mẫu thu hộ trong cuộc họp trước ADR-0075; hỏi BE có bỏ cột này không — note 58; cả hai rỗng với mẫu tự thu; mẫu thu ngoài cuộc họp chỉ có `CollectedById` — ADR-0071; check constraint: có `MeetingId` thì phải có `CollectedById`), `ExpiryWarnedAt` (đã báo sắp hết hạn; mỗi mẫu lưu tối đa 6 tháng kể từ `CreatedAt` — ADR-0107). Không lưu vector giọng ở bất kỳ bảng nào khác — `DatabaseModelTests` chặn. |

`MeetingSession` (bảng `meeting_sessions`) **đã bị bỏ** từ 09/10/2026 ([ADR-0013](../05-decisions/0013-mot-cuoc-hop-la-mot-buoi-hop.md)). Migration `MeetingOwnsScheduleDropSessions` chép lịch về `meetings` rồi drop bảng; migration cũ trên `main` giữ nguyên.

## Phạm vi mô hình đích

Các ERD bên dưới mô tả mô hình đích. Bảng trạng thái triển khai ở trên phân biệt mô hình đích với code hiện hành.

## Nhóm thực thể trong mô hình đích

| Nhóm | Thực thể |
|---|---|
| Truy cập | User, Role, RoleCapability |
| Cuộc họp, thành phần và nghị sự | Meeting, MeetingStatusHistory, MeetingParticipant, MeetingGuestInvitation, AgendaItem |
| Nền tảng và liên lạc | Notification, EmailMessage, AuditLogEntry |
| Kho tài liệu cá nhân | Folder, Document, StoredFile, MeetingDocument, DocumentComment |
| Hoạt động trong cuộc họp | SpeakingRequest, MeetingNote, VotingSession, VotingOption, VoteReceipt, VoteChoice |
| Bản ghi, biên bản và AI sau họp | Recording, Transcript, TranscriptSegment, TranscriptSpeaker, SpeechClip, VoiceConsent, VoiceSample, MeetingMinutes, MeetingSummary |
| Phòng họp trực tuyến | CallSession, CallParticipant, GuestSession |
| Chia sẻ lịch | CalendarShare |

Các nhóm trên gồm 36 thực thể; trạng thái triển khai được liệt kê riêng ở trên.

## 1. Truy cập, cuộc họp và thành phần tham dự

```mermaid
erDiagram
    Role ||--o{ User : "governing access for"
    Role ||--o{ RoleCapability : "granting capabilities through"
    User ||--o{ Meeting : "organizing"
    User o|--o{ Meeting : "approving"
    User ||--o{ MeetingParticipant : "participating in"
    User ||--o{ MeetingStatusHistory : "acting in"
    Meeting ||--o{ MeetingParticipant : "including internal participants"
    Meeting ||--o{ MeetingStatusHistory : "recording lifecycle changes in"

    User {
        uuid Id PK
        string FullName
        citext Email UK
        string PasswordHash
        uuid RoleId FK
        bool IsActive
    }
    Role {
        uuid Id PK
        citext Name UK "tối đa 64"
        string Description
        bool IsBuiltIn "3 vai trò mặc định, id cố định (ADR-0075)"
    }
    RoleCapability {
        uuid RoleId PK
        string Capability PK
    }
    Meeting {
        uuid Id PK
        string Title
        string Status "Draft|WaitingApproval|Rejected|Approved|Published|InProgress|Ended|Cancelled"
        string Sensitivity "Normal|Internal|Secret"
        string Mode "InPerson|Online|Hybrid"
        string Location
        string OnlineLink "nullable, tối đa 1.000 ký tự"
        timestamptz PlannedStartTime
        timestamptz PlannedEndTime "sau PlannedStartTime"
        timestamptz ActualStartedAt "nullable, ghi khi Start Meeting"
        timestamptz ActualEndedAt "nullable, ghi khi End Meeting"
        timestamptz CancelledAt "nullable, ghi khi huỷ (UC-22)"
        uuid CancelledById FK "nullable; null = hệ thống tự huỷ"
        string CancellationReason
        string CancelledFromStatus "nullable; Published thì người được mời vẫn đọc được"
        string Description
        uuid CreatedById FK
        uuid AssignedApproverId FK "nullable"
    }
    MeetingParticipant {
        uuid Id PK
        uuid MeetingId FK
        uuid UserId FK
        string MeetingRole "Chair|Secretary|Member"
        string InvitationResponse
        string Attendance "nullable; Present|Absent"
        timestamptz RespondedAt
        string AssignmentStatus "Current|Removed"
        timestamptz RemovedAt
    }
    MeetingStatusHistory {
        uuid Id PK
        uuid MeetingId FK
        string Action "Create|SubmitForApproval|Approve|Reject|ReturnToDraft|Publish|TransferOrganizer|Reschedule|LegacyTransition|Start|End|Cancel|AutoCancel|AutoEnd; enum lưu chuỗi (AutoEnd = hệ thống tự kết thúc, ADR-0062)"
        string FromStatus "null ở bản ghi tạo mới"
        string ToStatus
        uuid ActorId FK "nullable; null = hệ thống (tự huỷ/tự kết thúc cuộc họp quá hạn)"
        string Reason "bắt buộc khi từ chối hoặc huỷ"
        timestamptz OccurredAt
    }
    MeetingGuestInvitation {
        uuid Id PK
        uuid MeetingId FK
        string InvitedName
        string Email
        uuid InvitedById FK
        string SensitivityAtInvitation
        string Response
        timestamptz RespondedAt
        timestamptz RevokedAt "null khi còn hiệu lực"
        uuid RevokedById FK "nullable"
        string Attendance
        uuid AttendanceRecordedById FK "nullable"
        timestamptz AttendanceRecordedAt
        string SelfDeclaredDisplayName "nullable; khai một lần (UC-04)"
        string SelfDeclaredJobTitle "nullable"
        timestamptz CreatedAt
    }
```

`InvitationResponse` và `Attendance` là **hai câu hỏi khác nhau**: một là người ta trả lời thư mời thế nào,
hai là thực tế có mặt hay không. Nhận lời rồi không đến là chuyện bình thường; điểm danh trong biên bản và báo cáo dùng `Attendance`.
Không có quorum (ADR-0014), và phản hồi lời mời chỉ còn Accepted/Declined — không uỷ quyền phản hồi (BR-046).

Guest không có User account, system Role hoặc internal MeetingRole; quyền Guest theo Member, không có quyền cấp bổ sung (PO 20/10/2026), và chỉ trong meeting được mời. Email phải được xác minh trước khi thiết lập guest session: xác minh thành công tạo một dòng `GuestSession`, lời mời không lưu token hay thời điểm xác minh.

## 2. Nghị sự và tài liệu

```mermaid
erDiagram
    Meeting ||--o{ AgendaItem : "containing"
    User o|--o{ AgendaItem : "presenting"
    MeetingGuestInvitation o|--o{ AgendaItem : "presenting"
    User o|--o{ AgendaItem : "last conclusion author"
    User ||--o{ Document : "owning"
    User ||--o{ Folder : "owning"
    Folder o|--o{ Folder : "containing"
    Folder o|--o{ Document : "containing"
    Meeting o|--o{ Folder : "named after"
    Meeting ||--o{ MeetingDocument : "receiving"
    Document o|--o{ MeetingDocument : "sourcing"
    StoredFile ||--o{ Document : "storing"
    StoredFile ||--o{ MeetingDocument : "storing"
    MeetingDocument ||--o{ MeetingDocumentAgendaItem : "linked through"
    AgendaItem ||--o{ MeetingDocumentAgendaItem : "linking"
    MeetingDocument ||--o{ DocumentComment : "providing context for"
    DocumentComment ||--o{ DocumentComment : "replying to"

    AgendaItem {
        uuid Id PK
        uuid MeetingId FK
        int Position
        string Title
        string Description "nullable"
        uuid PresenterGuestInvitationId FK "nullable; không đồng thời PresenterId"
        string LegacyPresenterName "cột presenter_name; chỉ lịch sử"
        string Conclusion "nullable, tối đa 2000"
        uuid ConclusionUpdatedById FK "nullable"
        timestamptz ConclusionUpdatedAt "nullable"
        uuid PresenterId FK "null nếu người presenting là khách"
        string Status "Pending|InProgress|Done"
        timestamptz ActualStartedAt
        timestamptz ActualEndedAt
    }
    Folder {
        uuid Id PK
        uuid OwnerId FK
        uuid ParentId FK "nullable; null = gốc kho; tối đa 5 cấp"
        string Name "không trống, không bắt duy nhất"
        uuid MeetingId FK "nullable; thư mục tự tạo khi tải thẳng vào cuộc họp"
        timestamptz CreatedAt
    }
    Document {
        uuid Id PK
        uuid OwnerId FK
        uuid FolderId FK "nullable; null = gốc kho"
        uuid StoredFileId FK
        string FileName
    }
    StoredFile {
        uuid Id PK
        string StorageKey "khoá object trên kho tệp: stored-files/{Id}"
        string OriginalFileName "tên lúc tải lên; còn lại khi dòng kho và dòng cuộc họp đã mất"
        string ContentType "PDF|DOCX|XLSX, xác định theo nội dung thật"
        bigint ByteSize
        string ContentSha256
        int PageCount "nullable; chỉ PDF"
        uuid UploadedById FK
        timestamptz UploadedAt
        timestamptz PurgedAt "nullable; job dọn đã xoá object"
    }
    MeetingDocument {
        uuid Id PK
        uuid MeetingId FK
        uuid StoredFileId FK
        uuid DocumentId FK "nullable; dòng kho nguồn, null khi đã xoá khỏi kho"
        string FileName
        uuid AddedById FK
        timestamptz AddedAt
        timestamptz RemovedAt "nullable; UC-36c"
        uuid RemovedById FK "nullable"
    }
    MeetingDocumentAgendaItem {
        uuid MeetingDocumentId PK, FK
        uuid AgendaItemId PK, FK "cùng Meeting với MeetingDocument"
    }
    DocumentComment {
        uuid Id PK
        uuid MeetingDocumentId FK
        uuid ParentCommentId FK "null nếu là góp ý gốc"
        uuid AuthorId FK "nullable; đúng một trong AuthorId, GuestInvitationId"
        uuid GuestInvitationId FK "nullable; tác giả là Guest"
        int PageNumber "nullable"
        string Body
        bool IsResolved
    }
```

Tài liệu **không có phiên bản** ([ADR-0018](../05-decisions/0018-tai-lieu-khong-phien-ban-chi-giu-tham-chieu.md)). Mỗi lần tải lên tạo một `StoredFile` bất biến; dòng trong kho cá nhân (`Document`) và dòng trong cuộc họp (`MeetingDocument`) chỉ tham chiếu tới nó, gắn vào cuộc họp không chép byte. Muốn đổi nội dung thì tải file mới, gắn vào, gỡ file cũ. Xoá khỏi kho chỉ xoá dòng `Document`; cuộc họp vẫn đọc được vì giữ tham chiếu riêng. Job nền định kỳ xoá object của `StoredFile` không còn dòng `Document` nào và không còn `MeetingDocument` đang hiệu lực (`RemovedAt` null), rồi đánh dấu `PurgedAt`. Byte lưu trên kho tệp S3 tự host (SeaweedFS), một bucket private, mọi lượt tải lên và đọc đều đi qua backend ([deploy/README.md §9](../../deploy/README.md)); vì vậy ERD không cần cột bucket hay URL. Server không chuyển đổi file; trình duyệt dựng bản xem (PDF từng trang bằng pdf.js, DOCX liền một khối bằng `docx-preview`, XLSX thành bảng từng sheet bằng `jszip`, ADR-0102). Kho có thư mục như AI-eCabinet; tải thẳng từ máy vào cuộc họp thì dòng kho vào thư mục `<tên cuộc họp> - dd/mm/yyyy` của người tải (`Folder.MeetingId`). Comment trỏ vào MeetingDocument để giữ đúng meeting context.

> **Cụm tài liệu đã khớp target từ SCRUM-107** (migration `MeetingDocumentsOnStoredFiles`): kho cá nhân
> ([ADR-0006](../05-decisions/0006-kho-tai-lieu-ca-nhan-va-quyen-doc.md)), `MeetingDocument` gắn vào cuộc họp,
> liên kết mục nghị sự qua `MeetingDocumentAgendaItem`, `DocumentComment` trỏ `MeetingDocument`, và
> `StoredFile` thay `DocumentVersion` ([ADR-0018](../05-decisions/0018-tai-lieu-khong-phien-ban-chi-giu-tham-chieu.md)).

## 3. Biểu quyết và hoạt động trong cuộc họp

```mermaid
erDiagram
    Meeting ||--o{ SpeakingRequest : "receiving"
    User o|--o{ SpeakingRequest : "raising a hand in"
    MeetingGuestInvitation o|--o{ SpeakingRequest : "raising a hand as guest in"
    Meeting ||--o{ MeetingNote : "recording"
    Meeting ||--o{ VotingSession : "hosting"
    VotingSession ||--o{ VotingOption : "offering"
    VotingSession ||--o{ VoteEligibleVoter : "fixing"
    VotingSession ||--o{ VoteDocument : "attaching"
    MeetingDocument ||--o{ VoteDocument : "being attached as"
    VotingSession ||--o{ VoteReceipt : "receiving"
    VotingSession ||--o{ VoteChoice : "recording"
    VotingOption ||--o{ VoteChoice : "being selected in"

    SpeakingRequest {
        uuid Id PK
        uuid MeetingId FK
        uuid AgendaItemId FK "nullable"
        uuid UserId FK "nullable — Khách thì null"
        uuid GuestInvitationId FK "nullable — đúng một trong hai"
        timestamptz RequestedAt
        int QueuePosition "chủ toạ đổi được"
        string Status "Queued|Invited|Speaking|Finished|Cancelled"
        timestamptz InvitedAt
        timestamptz StartedAt
        timestamptz EndedAt
    }
    MeetingNote {
        uuid Id PK
        uuid MeetingId FK
        uuid AgendaItemId FK "nullable"
        uuid AuthorId FK
        string Body
    }
    VotingSession {
        uuid Id PK
        uuid MeetingId FK
        string Title
        bool IsAnonymous "true = Secret, false = Public"
        string EligibleRoles "text[] Chair|Secretary|Member|Guest, ít nhất một; mặc định cả bốn"
        string Status "Draft|Open|Closed"
        timestamptz OpenedAt "nullable"
        timestamptz ClosedAt "nullable"
        int EligibleCount "chốt lúc mở phiên"
        string Conclusion "Passed|NotPassed|Deferred; null tới khi Chair ghi; mã hoá (ADR-0105)"
        string ConclusionNote "nullable; mã hoá (ADR-0105)"
        uuid ConcludedById FK "nullable"
        timestamptz ConcludedAt "nullable"
    }
    VoteEligibleVoter {
        uuid Id PK
        uuid VotingSessionId FK
        uuid UserId FK "nullable; đúng một trong UserId và GuestInvitationId"
        uuid GuestInvitationId FK "nullable; Guest"
    }
    VoteDocument {
        uuid VotingSessionId PK, FK
        uuid MeetingDocumentId PK, FK
    }
    VotingOption {
        uuid Id PK
        uuid VotingSessionId FK
        int Position UK
        string Label
        int BallotCount "tally; phiếu kín chỉ ghi ở đây; cột text mã hoá (ADR-0105)"
    }
    VoteReceipt {
        uuid Id PK
        uuid VotingSessionId FK
        uuid VoterId FK "nullable; đúng một trong VoterId và GuestInvitationId"
        uuid GuestInvitationId FK "nullable; Guest"
        timestamptz CastAt "thời điểm bỏ phiếu, chỉ ở receipt"
    }
    VoteChoice {
        uuid Id PK
        uuid VotingSessionId FK
        string VotingOption "phương án đã chọn, mã hoá gắn với phiên và người chọn; không FK (ADR-0105)"
        uuid VoterId FK "nullable; đúng một trong VoterId và GuestInvitationId"
        uuid GuestInvitationId FK "nullable; Guest"
    }
    MeetingDocument ||--o{ DocumentReadConfirmation : "confirmed as read"
    User ||--o{ DocumentReadConfirmation : "confirming"
    MeetingGuestInvitation ||--o{ DocumentReadConfirmation : "confirming"
    DocumentReadConfirmation {
        uuid Id PK
        uuid MeetingDocumentId FK
        uuid UserId FK "nullable; đúng một trong UserId và GuestInvitationId"
        uuid GuestInvitationId FK "nullable; Guest"
        timestamptz ConfirmedAt
    }
```

### Biểu quyết ẩn danh — đọc kỹ chỗ này

**`VoteReceipt`** ghi ai đã bỏ phiếu. Phiếu kín **không ghi lựa chọn ở đâu cả**, chỉ tăng bộ đếm của phương án
(SCRUM-28, review PR #200, migration `SecretBallotsCountedOnOptions`):

- `VoteReceipt` có unique index `(VotingSessionId, VoterId)` và `(VotingSessionId, GuestInvitationId)` → một người một phiếu, kể cả Guest, do database ép,
  không phải do một câu `if` mà hai request đồng thời có thể cùng vượt qua.
- **Vì sao không ghi một dòng choice không tên:** dòng đó vẫn ghép được với receipt. Một câu `SELECT` thường (không `ORDER BY`) trả các dòng theo
  thứ tự ghi, khớp với `vote_receipts` sắp theo `CastAt`; ngoài ra còn cột hệ thống `xmin` (cùng transaction). Ẩn tên, bỏ thời điểm hay đổi Id sang
  ngẫu nhiên đều không chặn được.
- **Bộ đếm `VotingOption.BallotCount`:** mỗi phiếu khoá mọi phương án của phiên (`FOR UPDATE`), giải mã, cộng 1 cho phương án được chọn,
  rồi ghi lại **mọi** phương án trong cùng một giao dịch, mỗi dòng mã hoá lại với nonce mới và cùng độ dài, và không đổi `UpdatedAt`. Các dòng phương án
  vì thế cùng một `xmin`, cùng đổi bản mã, và không lộ dòng nào vừa tăng. Kiểm phiếu đọc bộ đếm
  ([ADR-0105](../05-decisions/0105-ma-hoa-du-lieu-luc-luu.md), SCRUM-292).
- **`VoteChoice` chỉ dành cho phiếu công khai**, mỗi dòng ghi người chọn; ràng buộc `ck_vote_choices_one_voter` chặn ở DB mọi choice không tên.
  Phương án đã chọn nằm trong cột `voting_option` mã hoá, dữ liệu liên kết là phiên + người chọn (ADR-0105): không còn khoá ngoại hay index
  tới `voting_options`; service kiểm phương án thuộc phiên trước khi ghi.
- **Còn hở:** người theo dõi DB liên tục trong lúc phiếu đang mở **và có khoá mã hoá** có thể so hai lần đọc để thấy bộ đếm nào vừa tăng khi một receipt mới xuất hiện.
  Một ảnh chụp DB tại một thời điểm thì không ghép được. Đừng mô tả phiếu kín là không thể truy ngược với người đang quan sát cơ sở dữ liệu.

**Hệ quả phải biết:** phiên ẩn danh thì **không đổi phiếu được**, vì không có gì xác định phải thay
dòng nào. Đặc tả hiện hành chốt phiếu đã ghi không sửa, không rút với mọi loại phiếu (BR-092, BR-093), nên
giới hạn này không còn là vấn đề; `SCRUM-28` cũ (đổi phiếu tới khi đóng phiên) không còn áp dụng.
Nếu sau này PO muốn cho đổi phiếu kín thì cần cơ chế token cấp cho từng người bỏ phiếu, một quyết định thiết kế
riêng chứ không phải thứ chắp thêm.

## 7. Bản ghi, transcript, biên bản và AI

```mermaid
erDiagram
    Meeting ||--o{ Recording : "recording"
    Recording ||--o| Transcript : "transcribing"
    Transcript ||--o{ TranscriptSegment : "containing"
    Transcript ||--o{ TranscriptSpeaker : "naming"
    Meeting ||--o{ SpeechClip : "recording sentences of"
    User o|--o{ SpeechClip : "speaking into"
    MeetingGuestInvitation o|--o{ SpeechClip : "speaking as guest into"
    User ||--o{ VoiceConsent : "granting"
    User o|--o{ VoiceConsent : "consenting on behalf"
    VoiceConsent ||--o{ VoiceSample : "covering"
    User ||--o{ VoiceSample : "owning"
    User o|--o{ VoiceSample : "collecting as Secretary"
    Meeting o|--o{ VoiceSample : "hosting proxy collection at"
    Meeting ||--o{ MeetingMinutes : "issuing"
    MeetingMinutes ||--o| MeetingMinutes : "superseding"
    Meeting ||--o| MeetingSummary : "generating"
    User o|--o{ AiPrompt : "rewording"
    User ||--o{ Recording : "uploading"

    Recording {
        uuid Id PK
        uuid MeetingId FK
        uuid UploadedById FK "Secretary"
        string Source "BrowserCapture|Upload|CallRoom|Combined"
        string Status "Pending|Available|Failed|Deleted"
        string StoragePath
        bigint DurationMs
        timestamptz ConsentObtainedAt "bắt buộc trước khi ghi"
        string ConsentPurpose
        timestamptz RetainUntil
        timestamptz DeletedAt
    }
    Transcript {
        uuid Id PK
        uuid RecordingId FK UK
        string Status "Pending|Processing|Completed|Failed"
        string Provider "ghi rõ nếu là dịch vụ ngoài"
        string Language
        int ProgressPercent "0–99 khi đang chạy, theo worker; 100 khi xong"
        timestamptz ProcessingStartedAt "lượt chạy bắt đầu; null khi chờ"
        string ErrorMessage
    }
    TranscriptSegment {
        uuid Id PK
        uuid TranscriptId FK
        int Position UK
        bigint StartMs
        bigint EndMs
        string Text
        bigint[] WordStartsMs "mốc bắt đầu từng từ, null khi chưa có hoặc đã sửa chữ"
        int[] WordConfidence "độ chắc từng từ 0–100, null như WordStartsMs"
        string SpeakerLabel "Người nói 1, 2, 3…; thư ký chuyển câu sang giọng khác"
        uuid EditedById FK
        uuid SpeakerAssignedById FK "nullable, thư ký chuyển câu sang giọng khác"
        timestamptz SpeakerAssignedAt "nullable"
    }
    TranscriptSpeaker {
        uuid Id PK
        uuid TranscriptId FK
        string Label "SPEAKER_00…"
        bigint SpeechMs
        uuid SuggestedUserId FK "nullable; máy gợi ý"
        double SuggestionScore "nullable"
        uuid AssignedUserId FK "nullable"
        uuid AssignedGuestId FK "nullable; Khách còn lời mời"
        uuid AssignedById FK "nullable"
        timestamptz AssignedAt "nullable"
    }
    SpeechClip {
        uuid Id PK
        uuid MeetingId FK
        uuid SpeakerId FK "nullable — thành viên nói"
        uuid GuestInvitationId FK "nullable — Khách nói (ADR-0051)"
        uuid ClientClipId "chống gửi trùng"
        timestamptz StartedAt
        bigint DurationMs
        string Text "tối đa 8.000"
        uuid EditedById FK "nullable"
        timestamptz EditedAt "nullable"
        string Segments "jsonb; số đo tiếng lọt"
        timestamptz ExcludedAt "nullable"
        uuid ExcludedById FK "nullable"
        string ExclusionReason "Leak|Other; nullable"
        string AudioPath "nullable"
        string AudioContentType "nullable"
        bytea Peaks "nullable; dạng sóng"
    }
    VoiceConsent {
        uuid Id PK
        uuid UserId FK
        timestamptz GrantedAt
        string NoticeVersion
        string Purpose
        timestamptz WithdrawnAt "nullable; đặt rồi không hồi"
        uuid GrantedById FK "nullable; người thu hộ ghi nhận thay (ADR-0104)"
        timestamptz ConfirmedAt "nullable; chính chủ xác nhận (ADR-0107)"
    }
    VoiceSample {
        uuid Id PK
        uuid UserId FK
        uuid ConsentId FK
        bytea Ciphertext "AES-256-GCM: nonce + ct + tag"
        string EmbeddingModel "eres2net-base-200k@sha12"
        bigint SpeechMs
        bytea AudioCiphertext "nullable; bản ghi gốc, mã hoá"
        string AudioContentType "nullable"
        uuid CollectedById FK "nullable; người có quyền Thu giọng mẫu hộ đã thu mẫu này (ADR-0073, ADR-0075)"
        uuid MeetingId FK "nullable; chỉ còn với mẫu thu hộ trong cuộc họp trước ADR-0075, rỗng với mọi mẫu mới (hỏi BE: có bỏ cột này không — note 58)"
        timestamptz ExpiryWarnedAt "nullable; đã báo sắp hết hạn 6 tháng (ADR-0107)"
    }
    MeetingMinutes {
        uuid Id PK
        uuid MeetingId FK
        int RevisionNumber UK
        uuid SupersedesId FK
        string Content "HTML đã lọc, tối đa 300000 ký tự (ADR-0055), service kiểm; cột text mã hoá (ADR-0105)"
        timestamptz BuiltFromDraftAt "nullable; dự thảo AI dùng lúc tạo (SCRUM-32)"
        string Status "Draft|WaitingApproval|Rejected|Issued|Superseded"
        uuid CreatedById FK
        uuid SubmittedById FK "nullable; Thư ký gửi duyệt (SCRUM-33)"
        timestamptz SubmittedAt "nullable"
        uuid ApprovedById FK "nullable; Chủ tọa duyệt là ban hành"
        timestamptz ApprovedAt "nullable"
        timestamptz IssuedAt "nullable"
        string RejectionReason "lý do trả lại, tối đa 2000 ký tự; mã hoá (ADR-0105)"
        uuid ReturnedById FK "nullable"
        timestamptz ReturnedAt "nullable"
    }
    MeetingSummary {
        uuid Id PK
        uuid MeetingId FK UK
        string Content "JSON: objectives, discussion, conclusions, sources; mã hoá (ADR-0105)"
        string AiInput "JSON: lời nhắc và câu trả lời từng lần gọi AI; mã hoá (ADR-0109)"
        string Model
        string Status "Queued|Running|Ready|Failed"
        string ErrorMessage
        uuid RequestedById FK
        timestamptz RequestedAt
        timestamptz GeneratedAt
        uuid ReviewedById FK "nullable"
        timestamptz ReviewedAt "nullable"
        uuid EditedById FK "nullable"
        timestamptz EditedAt "nullable"
    }
    AiPrompt {
        uuid Id PK
        string Key UK "rules|part|merge|overview (ADR-0115)"
        string Text "lời dặn quản trị đã sửa, tối đa 8000 ký tự"
        uuid UpdatedById FK "nullable; SetNull"
        timestamptz UpdatedAt
    }
```

`AiPrompt` chỉ có dòng cho lời dặn quản trị đã sửa; lời dặn còn lại dùng bản trong code ([ADR-0115](../05-decisions/0115-quan-tri-sua-loi-dan-ai.md)).

Mỗi giọng trong bản gỡ băng là một `TranscriptSpeaker`: máy chỉ **gợi ý** (`SuggestedUserId`, `SuggestionScore`)
người trên roster đã đồng ý Voice ID có giọng giống nhất; từ 03/11/2026 (ADR-0045) máy **điền tên** vào
`AssignedUserId` khi điểm khớp đạt ngưỡng tự gán (mặc định 0,75) và người đó đã đồng ý thông báo 1.2
(BR-116, BR-124). `AssignedById` rỗng nghĩa là **máy điền**, có người là **Thư ký điền**; Thư ký luôn đổi hoặc bỏ được,
và cờ `autoAssigned` chỉ có trong phản hồi API, không lưu. Giọng thứ hai của cùng một người gộp vào người
đó khi khớp giọng mẫu đạt ngưỡng giọng thứ hai (mặc định 0,7), hoặc khi giống giọng đầu tiên đã mang tên
người đó từ ngưỡng thừa hưởng (mặc định 0,8) — lúc đó nhận cùng tên và cùng điểm (ADR-0050).

`SpeechClip` là **từng câu** một người nói vào chính micro của mình trong cuộc họp trực tuyến/kết hợp, được gỡ
băng ngay khi họ ngừng nói và giữ kèm âm thanh để nghe lại từng câu (ADR-0039, ADR-0040). Người nói là **chủ
micro**, không ai gán tay: `SpeakerId` khi là thành viên, `GuestInvitationId` khi là Khách (SCRUM-129,
ADR-0051) — đúng một trong hai, do `ck_speech_clips_one_speaker` ép. Câu của Khách gắn với **lời mời**, nên
Khách xác minh lại bằng phiên mới vẫn là cùng người nói, và thu hồi lời mời không xoá câu đã nói. Câu là dữ
liệu cá nhân: chủ câu tự xoá được khi phiên còn, Chủ toạ/Thư ký loại câu khỏi bản ghi (không xoá) hoặc xoá, và
`RecordingRetentionWorker` xoá cùng hạn với bản ghi.

`VoiceConsent` và `VoiceSample` là phần Voice ID (ADR-0027): đồng ý là dòng riêng, do chính người đó cấp, ghi
lại bản câu thông báo và mục đích; mẫu giọng chỉ lưu **đã mã hoá** và chết cùng lần rút đồng ý. Không có bảng
nào khác được giữ vector giọng — `DatabaseModelTests` chặn, vì giọng dùng để nhận người là dữ liệu cá nhân
nhạy cảm theo Luật 91/2025/QH15.

## 8. Phòng họp trực tuyến

Phòng trực tuyến thuộc Meeting và chỉ mở khi Meeting `InProgress` với hình thức Online/Hybrid. CallSession là một lượt mở phòng, không phải một buổi họp; việc vào/ra phòng không làm thay đổi lifecycle cuộc họp.

```mermaid
erDiagram
    Meeting ||--o{ CallSession : "hosting"
    CallSession ||--o{ CallParticipant : "connecting through"
    User o|--o{ CallSession : "initiating"
    Recording o|--o{ CallSession : "recording"
    MeetingGuestInvitation ||--o{ GuestSession : "opening"
    GuestSession o|--o{ CallParticipant : "connecting as guest"
    User o|--o{ CallParticipant : "connecting as user"

    CallSession {
        uuid Id PK
        string Kind "Direct|MeetingRoom"
        uuid MeetingId FK "null nếu gọi 1-1"
        string Status "Ringing|Active|Ended|Missed"
        uuid StartedById FK "nullable"
        timestamptz StartedAt
        timestamptz EndedAt
        uuid RecordingId FK
    }
    CallParticipant {
        uuid Id PK
        uuid CallSessionId FK
        uuid UserId FK "nullable"
        uuid GuestSessionId FK "nullable"
        timestamptz JoinedAt
        timestamptz LeftAt
        bool Declined
    }
    GuestSession {
        uuid Id PK
        uuid InvitationId FK
        timestamptz ExpiresAt
        timestamptz RevokedAt "nullable"
    }
```

Chỉ lưu **sự kiện cuộc gọi**, không lưu media. Mỗi CallParticipant phải tham chiếu đúng một identity: User XOR GuestSession (SCRUM-59; phiên dẫn tới lời mời, nên vẫn biết lượt đó của Khách nào, và biết thiết bị/phiên nào khi một lời mời có nhiều phiên). Lượt của Khách xoá theo phiên. `CallSession.StartedById` rỗng khi Khách vào phòng đầu tiên. Rớt mạng vào lại sinh một dòng mới cho connection stint tiếp theo. Mỗi Meeting có tối đa một MeetingRoom CallSession Active.

Từ [ADR-0010](../05-decisions/0010-phong-hop-truc-tuyen-dung-livekit-sfu.md), âm thanh, hình và
signalling đi qua LiveKit (SFU), không phải trực tiếp giữa các trình duyệt, và backend không làm tín
hiệu. Phiên phòng họp được tạo từ webhook `participant_joined` của LiveKit, không phải lúc cấp token.
Index duy nhất có điều kiện `ux_call_sessions_active_meeting_room` (`meeting_id` khi
`status = 'Active'`) bảo đảm mỗi cuộc họp chỉ có một phiên đang mở, kể cả khi hai webhook tới cùng
lúc.

## 9. Nền tảng, thông báo và kiểm toán

`Notification` thuộc về đúng một User (`UserId`) và có thể trỏ tới một Meeting
(`meeting_id`). `read_at` null nghĩa là chưa đọc. `deduplication_key` nullable có unique index;
nhắc họp dùng `meeting-starting-soon:<meeting-id>:<user-id>`. Notification lời mời sẽ được tạo cho
tất cả participant trong luồng publish meeting của SCRUM-19, không phải khi thêm từng participant.
`pushed_at` null nghĩa là worker chưa push dòng đã commit qua SignalR; client mất kết nối vẫn
đọc lại từ DB qua API. Migration SCRUM-14 thêm bốn cột `deduplication_key`, `pushed_at`,
`target_type` và `target_id` mà không thay đổi quan hệ user/meeting có sẵn.

`email_messages.deduplication_key` cũng có unique index nhưng định danh một **sự kiện gửi cụ thể**,
không phải chỉ một cặp meeting/người nhận. Nhờ đó retry transaction của cùng lần công bố không tạo
thư trùng, còn các sự kiện đổi lịch hoặc gửi duyệt biên bản vẫn có thể gửi thư mới cho cùng
người nhận.

Notification lưu `target_type` và `target_id`; với thông báo họp, các giá trị là `Meeting` và ID
cuộc họp. Route UI không được lưu trong database: API dựng `actionUrl` từ hai trường target khi trả
response, nên thay đổi route không làm hỏng các notification đã có. `meeting_id` tiếp tục là khóa
ngoại để giữ quan hệ và bảo vệ tính toàn vẹn dữ liệu. Migration điền target và đánh dấu các dòng
cũ đã được xử lý realtime để worker không push lại hàng loạt ở lần chạy đầu. `isRead` được suy ra
từ `read_at`, không lưu thêm một cột bool.

```mermaid
erDiagram
    User ||--o{ Notification : "receiving"
    Meeting o|--o{ Notification : "providing context for"
    Meeting o|--o{ EmailMessage : "triggering"
    User o|--o{ AuditLogEntry : "acting in"

    Notification {
        uuid Id PK
        uuid UserId FK
        uuid MeetingId FK "nullable"
        string TargetType
        uuid TargetId
        timestamptz ReadAt "nullable"
    }
    EmailMessage {
        uuid Id PK
        uuid MeetingId FK "nullable"
        string DeduplicationKey
        string Status
        int RetryCount
        string ProviderMessageId "nullable"
        string DeliveryState "nullable"
        timestamptz DeliveryStateAt "nullable"
        string DeliveryDetail
        timestamptz CreatedAt
    }
    AuditLogEntry {
        uuid Id PK
        uuid ActorId FK "nullable"
        string Action
        string ObjectType
        uuid ObjectId
        string IpAddress
        json Details
        timestamptz OccurredAt
    }
}
```
## 10. Chia sẻ lịch (SCRUM-142)

`calendar_shares` — một chủ lịch cho một người xem thấy giờ bận/rảnh của mình (UC-80a → UC-80f, ADR-0058). Chỉ chứa ai, mốc và
khoảng ngày; giờ bận được tính lúc đọc từ `meetings` + `meeting_participants`, không lưu bản sao và không bao giờ lộ tên, địa điểm hay người
dự cuộc họp (BR-140, BR-141).

| Cột | Ý nghĩa |
|---|---|
| `owner_id`, `viewer_id` | chủ lịch, người xem; FK `users` `RESTRICT` (user chỉ bị vô hiệu hoá, không xoá) |
| `initiated_by` | `Viewer` (UC-80a, người xem xin) hoặc `Owner` (UC-80b, chủ lịch tự chia sẻ): quyết định ai trả lời, ai rút |
| `level` | `Level1` = họp Thường, `Level2` = Thường + Nội bộ; họp Mật không bao giờ chia sẻ (BR-140, BR-141) |
| `start_date`, `end_date` | `date` theo lịch Việt Nam, tính cả hai đầu, tối đa 365 ngày (UC-80a) |
| `status` | `Pending`, `Effective`, `Declined`, `Withdrawn`, `Ended`, `Stopped` — không có `Expired` (PO 09/11/2026) |
| `pending_level`, `pending_end_date`, `pending_requested_at` | thay đổi người xem đang xin (UC-80d); ba cột cùng có hoặc cùng null (check) |
| `decided_at`, `closed_at`, `closed_by_id` | lúc trả lời; lúc đóng và người đóng (null khi hệ thống đóng) |

```mermaid
erDiagram
    User ||--o{ CalendarShare : "owning"
    User ||--o{ CalendarShare : "viewing"

    CalendarShare {
        uuid Id PK
        uuid OwnerId FK
        uuid ViewerId FK
        string InitiatedBy
        string Level
        date StartDate
        date EndDate
        string Status
        string PendingLevel "nullable"
        date PendingEndDate "nullable"
        timestamptz PendingRequestedAt "nullable"
        uuid ClosedById FK "nullable"
    }
```

Ràng buộc và lý do:

- `ux_calendar_shares_open_pair`: unique `(owner_id, viewer_id)` **có lọc** `status IN ('Pending', 'Effective')` — mỗi cặp có chiều tối đa
  một chia sẻ mở (BR-142, BR-143); A xem lịch B không chặn B xin xem lịch A; lịch sử các chia sẻ đã đóng không chặn gì.
- `ck_calendar_shares_not_self` (`owner_id <> viewer_id`), `ck_calendar_shares_range` (`start_date <= end_date`),
  `ck_calendar_shares_pending_change`.
- Hết ngày kết thúc không ghi gì vào bảng (BR-142, BR-143): dòng vẫn `Pending`/`Effective` nhưng mọi lần đọc loại nó ra. Khi có chia sẻ mới cho
  cùng cặp, dòng cũ được đóng thành `Ended` (người đóng null, audit `calendar_share.closed_after_end_date`, không thông báo) để nhường
  chỗ trong unique index.
- `Stopped` được **lưu** ngay trong thao tác vô hiệu hoá / đổi vai trò / sửa ma trận quyền (BR-142, BR-143), không suy ra lúc đọc, và không có đường nào
  đưa `Stopped` về `Effective`.
- Thông báo của chia sẻ dùng `notifications` sẵn có với `target_type = 'CalendarShare'`, `meeting_id` null.
## Tổng hợp đầy đủ các quan hệ

| Thực thể nguồn | Số lượng liên kết | Thực thể đích | Quan hệ nghiệp vụ |
|---|---:|---|---|
| Role | 1 → 0..* | User | Quy định quyền truy cập |
| Role | 1 → 0..* | RoleCapability | Cấp quyền năng thông qua |
| User | 1 → 0..* | Meeting | Tổ chức |
| User | 0..1 → 0..* | Meeting | Phê duyệt; mỗi Meeting có tối đa một người duyệt được gán |
| Meeting | 1 → 0..* | MeetingStatusHistory | Ghi lại thay đổi vòng đời |
| User | 1 → 0..* | MeetingStatusHistory | Thực hiện hành động |
| Meeting | 1 → 0..* | MeetingParticipant | Bao gồm thành phần nội bộ |
| User | 1 → 0..* | MeetingParticipant | Tham gia |
| Meeting | 1 → 0..* | MeetingGuestInvitation | Mời khách |
| Meeting | 1 → 0..* | AgendaItem | Chứa |
| User | 0..* → 0..1 | AgendaItem | Trình bày |
| User | 1 → 0..* | Document | Sở hữu |
| User | 1 → 0..* | Folder | Sở hữu |
| Folder | 0..1 → 0..* | Folder | Chứa thư mục con |
| Folder | 0..1 → 0..* | Document | Chứa |
| Meeting | 0..1 → 0..* | Folder | Đặt tên cho thư mục tải thẳng vào cuộc họp |
| StoredFile | 1 → 0..* | Document | Lưu nội dung cho dòng kho |
| User | 1 → 0..* | StoredFile | Tải lên |
| Meeting | 1 → 0..* | MeetingDocument | Nhận tài liệu |
| Document | 0..1 → 0..* | MeetingDocument | Là nguồn (null khi đã xoá khỏi kho) |
| StoredFile | 1 → 0..* | MeetingDocument | Lưu nội dung cho tài liệu cuộc họp |
| MeetingDocument | 1 → 0..* | MeetingDocumentAgendaItem | Gắn với mục nghị sự (ADR-0020) |
| AgendaItem | 1 → 0..* | MeetingDocumentAgendaItem | Có tài liệu gắn |
| MeetingDocument | 1 → 0..* | DocumentComment | Cung cấp ngữ cảnh cho |
| DocumentComment | 0..1 → 0..* | DocumentComment | Trả lời |
| Meeting | 1 → 0..* | SpeakingRequest | Tiếp nhận |
| User | 0..1 → 0..* | SpeakingRequest | Giơ tay (thành viên) |
| MeetingGuestInvitation | 0..1 → 0..* | SpeakingRequest | Giơ tay (Khách, SCRUM-27) |
| Meeting | 1 → 0..* | MeetingNote | Ghi nhận |
| Meeting | 1 → 0..* | VotingSession | Tổ chức |
| VotingSession | 1 → 1..* | VotingOption | Đưa ra lựa chọn |
| VotingSession | 1 → 0..* | VoteEligibleVoter | Chốt người được bỏ phiếu |
| User | 1 → 0..* | VoteEligibleVoter | Được bỏ phiếu |
| VotingSession | 1 → 0..* | VoteDocument | Gắn tài liệu |
| MeetingDocument | 1 → 0..* | VoteDocument | Được gắn vào biểu quyết |
| MeetingDocument | 1 → 0..* | DocumentReadConfirmation | Được xác nhận đã đọc (UC-42) |
| User | 1 → 0..* | DocumentReadConfirmation | Xác nhận đã đọc |
| MeetingGuestInvitation | 1 → 0..* | DocumentReadConfirmation | Xác nhận đã đọc (Guest) |
| VotingSession | 1 → 0..* | VoteReceipt | Ghi nhận việc bỏ phiếu |
| VotingSession | 1 → 0..* | VoteChoice | Ghi nhận lựa chọn |
| VotingOption | 1 → 0..* | VoteChoice | Được chọn trong |
| User | 1 → 0..* | VoteReceipt | Bỏ phiếu |
| MeetingGuestInvitation | 1 → 0..* | VoteReceipt | Bỏ phiếu (Guest) |
| MeetingGuestInvitation | 1 → 0..* | VoteEligibleVoter | Được bỏ phiếu (Guest) |
| Meeting | 1 → 0..* | Recording | Ghi âm |
| User | 1 → 0..* | Recording | Tải lên (Secretary) |
| Recording | 1 → 0..1 | Transcript | Chuyển thành văn bản |
| Transcript | 1 → 0..* | TranscriptSegment | Chứa |
| Transcript | 1 → 0..* | TranscriptSpeaker | Mỗi giọng trong bản gỡ băng, gán tên người nói |
| Meeting | 1 → 0..* | SpeechClip | Ghi từng câu nói theo micro (SCRUM-109) |
| User | 0..1 → 0..* | SpeechClip | Nói vào micro của mình |
| MeetingGuestInvitation | 0..1 → 0..* | SpeechClip | Nói vào micro với tư cách Khách (SCRUM-129) |
| User | 1 → 0..* | VoiceConsent | Đồng ý Voice ID |
| VoiceConsent | 1 → 0..* | VoiceSample | Mẫu giọng nằm dưới lần đồng ý |
| User | 1 → 0..* | VoiceSample | Sở hữu mẫu giọng |
| User | 0..1 → 0..* | VoiceSample | Thu hộ mẫu giọng (người có quyền Thu giọng mẫu hộ; trước ADR-0075 cả Thư ký cuộc họp) |
| Meeting | 0..1 → 0..* | VoiceSample | Nơi thu hộ mẫu giọng (SCRUM-152) |
| Meeting | 1 → 0..* | MeetingMinutes | Ban hành |
| MeetingMinutes | 0..1 → 0..1 | MeetingMinutes | Thay thế phiên bản trước |
| Meeting | 1 → 0..1 | MeetingSummary | Tạo tóm tắt |
| User | 1 → 0..* | Notification | Nhận |
| Meeting | 0..1 → 0..* | Notification | Cung cấp ngữ cảnh cho |
| Meeting | 0..1 → 0..* | EmailMessage | Kích hoạt gửi |
| User | 0..1 → 0..* | AuditLogEntry | Thực hiện hành động |
| Meeting | 0..1 → 0..* | CallSession | Cung cấp phòng |
| CallSession | 1 → 0..* | CallParticipant | Kết nối qua |
| User | 0..1 → 0..* | CallParticipant | Kết nối với tư cách nội bộ |
| GuestSession | 0..1 → 0..* | CallParticipant | Kết nối với tư cách khách ngoài |
| MeetingGuestInvitation | 1 → 0..* | GuestSession | Mở phiên Khách đã xác minh email |

## Quy tắc nghiệp vụ và ràng buộc dữ liệu không thể hiện trên ERD

1. Lịch dự kiến thuộc Meeting: `PlannedStartTime` và `PlannedEndTime` bắt buộc, `PlannedEndTime > PlannedStartTime`; khi tạo, giờ bắt đầu phải ở tương lai (BR-013). Không có MeetingSession; một Meeting là một buổi họp (ADR-0013).
2. `ActualStartedAt`/`ActualEndedAt` do hệ thống ghi khi Start Meeting (Published → InProgress) và End Meeting (InProgress → Ended). Sau `Published` chỉ Organizer được dời `PlannedStartTime`, `PlannedEndTime`, `Location`, `OnlineLink`; mỗi lần dời phải thông báo người được mời (BR-015, UC-14).
3. Mỗi AgendaItem thuộc đúng một Meeting; chỉ sắp xếp lại trong Meeting đó; mỗi Meeting có tối đa một AgendaItem InProgress. Trạng thái đích: Pending → InProgress → Done. Kết thúc Meeting tự hoàn tất mục đang chạy trong cùng transaction (BR-026).
4. Mỗi participant nội bộ có đúng một MeetingRole: Chair, Secretary hoặc Member. MeetingRole độc lập với system Role.
5. Guest bên ngoài không có User account hay system Role; quyền Guest theo Member, không có quyền cấp bổ sung (PO 20/10/2026), và chỉ áp dụng trong Meeting được mời. Phải xác minh email trước khi thiết lập guest session.
6. Mỗi cặp (MeetingId, UserId) có tối đa một phân công Current. Khuyến nghị dùng unique index có điều kiện trên `(meeting_id, user_id)` khi trạng thái phân công là Current. Giữ bằng chứng Removed/lịch sử khi cần truy vết.
7. Mỗi cặp (MeetingId, Email) có tối đa một lời mời Guest còn hiệu lực. Không mời email Guest nếu email đó đã thuộc một participant nội bộ hiện hành trong cùng Meeting.
8. Để công bố hoặc bắt đầu Meeting, phải có đúng một Chair và ít nhất một Secretary đang được phân công hiện hành, đồng thời tài khoản của họ còn hoạt động (BR-021, BR-024).
9. Phản hồi lời mời chỉ là Accepted hoặc Declined; không có uỷ quyền phản hồi (BR-046). Điểm danh chỉ Present/Absent; chưa ghi nhận giữ null, không coi là Absent.
10. MeetingDocument tham chiếu một StoredFile bất biến; mỗi StoredFile có tối đa một MeetingDocument đang hiệu lực (`RemovedAt` null) trong mỗi Meeting. Một tài liệu gắn được nhiều mục nghị sự của cùng Meeting qua MeetingDocumentAgendaItem (UC-36b, BR-078). Không thêm, gỡ hay đổi liên kết được khi Meeting đã kết thúc (BR-070, BR-071, ADR-0020).
11. VoteReceipt duy nhất theo (VotingSessionId, VoterId). Phiếu kín không ghi VoteChoice, chỉ tăng VotingOption.BallotCount; VoteChoice (phiếu công khai) luôn ghi người chọn.
12. Mỗi Recording có tối đa một Transcript; mỗi Meeting có tối đa một MeetingSummary hiện hành.
13. MeetingStatusHistory và AuditLogEntry là bằng chứng chỉ ghi thêm; `TrustCabinetDbContext` từ chối sửa hoặc xoá dòng của cả hai (SCRUM-16, BR-012). Mỗi dòng MeetingStatusHistory mới kèm một dòng AuditLogEntry `meeting.<thao tác>` trong cùng lần lưu (BR-022, BR-023).
14. Phòng trực tuyến thuộc Meeting và chỉ mở khi Meeting `InProgress` với hình thức Online/Hybrid. Vào/rời phòng và điều khiển media không làm đổi vòng đời meeting; mỗi Meeting có tối đa một CallSession MeetingRoom đang Active.
15. Mỗi CallParticipant tham chiếu đúng một identity: User nội bộ hoặc MeetingGuestInvitation bên ngoài. Mỗi lần kết nối lại tạo một row mới cho lượt kết nối đó.
16. Hệ thống không tự ghi âm; Thư ký upload audio sau khi Meeting `Ended`. Trước khi lưu audio phải có consent và lưu mục đích, thời hạn lưu giữ cùng bằng chứng xóa. Guest phải được hiển thị thông báo ghi âm trước khi vào; lưu bằng chứng đã thông báo và thực hiện nghĩa vụ xóa dữ liệu của Guest.
17. Lời mời Guest giới hạn trong một Meeting, có hạn dùng, có thể thu hồi và dùng token được bảo vệ (chỉ lưu hash); kiểm tra hiệu lực ở mỗi request.
18. VotingSession thuộc Meeting, không gắn mục nghị sự (BR-086, BR-087). Chair hoặc Secretary chuẩn bị nháp khi Meeting `Approved`, `Published` hoặc `InProgress` ([ADR-0019](../05-decisions/0019-chuan-bi-bieu-quyet-truoc-khi-hop.md)); chỉ Chair mở (khi `InProgress`, tối đa một Vote `Open`, BR-090) và đóng; hệ thống đếm phiếu; Chair ghi `Conclusion` là Passed, NotPassed hoặc Deferred. Guest có quyền bỏ phiếu như Member theo quyết định PO 13/10/2026. Người được bỏ phiếu là người đang giữ các vai trò Chair chọn cho phiên (`EligibleRoles`), chốt lúc mở phiên thành các dòng `VoteEligibleVoter` (BR-091); danh sách chốt cho mọi người, kể cả Guest: người được mời hay thêm sau lúc mở không vào danh sách (PO 08/11/2026). Tài liệu biểu quyết là các dòng `VoteDocument`, chốt khi mở (BR-094, BR-095). Không có quorum, không có biểu quyết trước/sau họp, không có entity Resolution ([ADR-0014](../05-decisions/0014-bieu-quyet-chi-trong-cuoc-hop.md)).
18a. Trước khi bỏ phiếu, người đủ điều kiện phải xác nhận đã đọc mọi tài liệu còn gắn Vote (`DocumentReadConfirmation`, BR-094, BR-095, UC-42, UC-65, BR-096, BR-097). Xác nhận thuộc (người, MeetingDocument), dùng chung mọi Vote cùng tài liệu, không rút và không nối với lựa chọn phiếu kín. Gỡ tài liệu khỏi Meeting khi Vote còn Open thì tài liệu đó không còn tính vào điều kiện đọc (UC-65).
19. Meeting được kết thúc khi Vote còn Open; Ended ngừng nhận phiếu và Chair có thể đóng/kiểm phiếu cũ sau họp (BR-026, BR-090). Vote còn `Draft` lúc kết thúc bị hệ thống xoá trong cùng transaction, mỗi nháp một dòng `AuditLogEntry` `vote.draft_deleted_on_meeting_end` (PO 08/11/2026); huỷ cuộc họp cũng vậy, với `vote.draft_deleted_on_meeting_cancel` (ADR-0067); Vote Open/Closed giữ nguyên (BR-086, BR-087).
20. đã retired (PO 14/11/2026 bỏ ký số kể cả mô phỏng, SCRUM-37 đóng): không còn vòng ký, không niêm phong, không vô hiệu hoá chữ ký. Sửa sau ban hành thì tạo bản đính chính mới (UC-75), bản cũ thành `Superseded` khi bản mới ban hành.
21. Mỗi câu nói thu từ micro (`SpeechClip`) có **đúng một** người nói: `SpeakerId` (thành viên) hoặc `GuestInvitationId` (Khách), do `ck_speech_clips_one_speaker` ép; câu của Khách gắn với **lời mời**, không với phiên (ADR-0051). Câu là dữ liệu cá nhân: chủ câu tự xoá khi phiên còn, Chủ toạ/Thư ký loại khỏi bản ghi hoặc xoá, và hệ thống xoá cùng hạn với bản ghi (ADR-0040).
22. Voice ID: mỗi `VoiceSample` thuộc đúng một lần đồng ý (`VoiceConsent`) của đúng một người; rút đồng ý xoá mọi mẫu trong cùng transaction và không được hồi; mẫu chỉ lưu **đã mã hoá**, không bảng nào khác giữ vector giọng (ADR-0027). Mẫu tự thu có `CollectedById`/`MeetingId` null; mẫu thu hộ có `CollectedById`, và `MeetingId` chỉ với mẫu Thư ký thu trong cuộc họp trước ADR-0075 (SCRUM-152, ADR-0060, ADR-0071).

## Khác biệt với implementation hiện tại và ghi chú migration

| Code/schema hiện tại | Mô hình đích | Thay đổi cần thiết |
|---|---|---|
| AgendaItem hiện có MeetingId. | Giữ AgendaItem.MeetingId. | Không đổi khoá ngoại; chỉ đồng bộ trạng thái Pending/InProgress/Done. |
| MeetingRole hiện có Guest. | Chỉ còn Chair/Secretary/Member. | Dùng MeetingGuestInvitation cho khách bên ngoài. |
| Tính duy nhất participant áp dụng cho mọi row. | Chỉ duy nhất với phân công Current. | Thêm trạng thái/bằng chứng gỡ phân công và unique constraint có điều kiện. |
| ~~Document có MeetingId/AgendaItemId, DocumentVersion, DocumentComment trỏ Document.~~ | Kho cá nhân + MeetingDocument + StoredFile (ADR-0018). | **Đã làm** ở migration `MeetingDocumentsOnStoredFiles` (SCRUM-107): xoá ba bảng cũ (chỉ có fixture dev, không có byte) và tạo cụm mới. |
| CallParticipant.UserId hiện bắt buộc. | UserId XOR GuestInvitationId. | Cho phép hai cột identity null riêng rẽ và ràng buộc chỉ một cột có giá trị. |
| CallSession.StartedById hiện bắt buộc. | Có thể null với MeetingRoom. | Cho phép phòng tồn tại mà không cần starter nội bộ. |
| VotingSession có `Kind` (Live/Asynchronous), `OpensAt`, `ClosesAt`, `Conclusion` dạng chuỗi tự do. | Chỉ biểu quyết trong họp; `Conclusion` là Passed/NotPassed/Deferred (ADR-0014). | Xử lý ở SCRUM-96 (PR code riêng, migration tạo trên `main`): bỏ `kind`, `closes_at`, `agenda_item_id`; đổi `opens_at` → `opened_at`; thêm `eligible_roles`, `conclusion` (enum), `conclusion_note`, `concluded_by_id`, `concluded_at`, bảng `vote_eligible_voters`, `vote_documents`. |

### Xung đột yêu cầu cần đối chiếu

- **ADR-0010:** phần gắn CallSession với MeetingSession đã được [ADR-0013](../05-decisions/0013-mot-cuoc-hop-la-mot-buoi-hop.md) thay thế: phòng ở cấp Meeting, mở khi Meeting `InProgress`.
- **`CallSession.RecordingId`:** ERD vẫn giữ quan hệ phòng họp → bản ghi, mâu thuẫn với "hệ thống không tự ghi âm" (Recording.Source có `Upload`, `BrowserCapture`, `CallRoom` và từ SCRUM-153 thêm `Combined`). Giữ nguyên lần này; cần quyết định khi làm FE-08 / FE-09.
- **Guest:** quyết định PO 13/10/2026 tại ADR-0016 thay quyền chỉ nghe; ADR-0017 bỏ gate đóng Vote trước End Meeting. Comment của Guest (SCRUM-107) và phiếu của Guest (25/10/2026) định danh qua `GuestInvitationId`, không tạo User. Schema cho Guest display information chưa thiết kế trong đợt này.
- **Tài liệu vòng đời cuộc họp:** đã chỉnh sơ đồ — Rejected sửa rồi gửi duyệt lại sang WaitingApproval; bỏ `MinutesIssued`, `Archived`.
- **ADR-0006 / ADR-0018:** kho cá nhân, quyền sở hữu và ngữ cảnh comment qua MeetingDocument phù hợp với mô hình đích; phần phiên bản và ghim phiên bản của ADR-0006 đã được ADR-0018 thay bằng tham chiếu tới StoredFile. Câu hỏi chưa chốt về hạn mức kho và quyền truy cập của người đã rời tổ chức nằm ngoài phạm vi ERD này.
- **Report 3 §I.3.2 lệch ERD (23/10/2026, SCRUM-107):** ERD bỏ `Document.Category` (PO bỏ "Phân loại" ngày 22/10/2026, không UC nào dùng) và thêm `StoredFile.OriginalFileName` (ADR-0018 §7 nói `StoredFile` giữ tên file). Entity Descriptions của Report 3 vẫn còn `Category` và chưa có `OriginalFileName`; BA sửa DOCX rồi đồng bộ lại.

## Những quyết định cần biết

| Quyết định | Lý do |
|---|---|
| Khoá chính `uuid`, sinh bằng `Guid.CreateVersion7()` | Không đoán được từ bên ngoài, nhưng tăng dần theo thời gian nên chèn tuần tự không làm phân mảnh index |
| Tên bảng và cột **snake_case** | PostgreSQL hạ chữ thường identifier không đóng ngoặc kép |
| `users.email` kiểu **`citext`** | Không đổi kiểu thì unique index vẫn cho `Anh@x.vn` và `anh@x.vn` thành hai tài khoản |
| `users.password_hash` và `users.google_subject_id` đều **nullable**, kèm check constraint phải có ít nhất một | Hai phương thức đăng nhập (ADR-0004): tài khoản chỉ dùng Google không có mật khẩu, tài khoản chỉ dùng mật khẩu không có liên kết Google. Bắt buộc một trong hai thì phương thức kia không lưu được; cho phép cả hai null thì tạo ra dòng không ai đăng nhập được bao giờ |
| `users.google_subject_id` liên kết theo claim `sub`, **không** theo email | `sub` ổn định và duy nhất suốt đời tài khoản Google; email đổi được và trên domain workspace còn bị cấp lại cho người khác — match theo email là trao tài khoản người cũ cho người mới |
| Enum lưu dạng **chuỗi** | Đọc thẳng trong DB là hiểu; thêm trạng thái mới không đánh số lại dòng cũ |
| `Status`, `Sensitivity` **không có default** ở DB | Tầng ứng dụng phải nói rõ. Mặc định ngầm về giá trị dễ dãi nhất là cách một cuộc họp mật bị lộ |
| Mọi khoá ngoại trỏ tới `users` đều `Restrict` | Người dùng vô hiệu hoá chứ không xoá; bằng chứng kiểm toán phải giữ được quy kết trách nhiệm |
| `Meeting` → dữ liệu con là `Cascade` | Xoá một cuộc họp nháp thì dữ liệu con đi theo, không để lại rác |
| `agenda_items.Position` **không** unique | Kéo thả đổi thứ tự ghi nhiều dòng một lúc; unique index sẽ chặn trạng thái trung gian |
| `meeting_notes` unique có `AreNullsDistinct(false)` | PostgreSQL mặc định coi hai NULL là khác nhau, nên ghi chú cấp cuộc họp sẽ lọt nếu không khai báo |
| `audit_log.Details` kiểu `jsonb` | Hỏi được câu mà các cột không trả lời, không phải sửa schema |
| `MeetingStatusHistory` và `audit_log` chỉ ghi thêm | Đây là bằng chứng, không phải log kỹ thuật |

## Ranh giới đã chốt — đừng thêm bảng cho những thứ này

| Không có bảng cho | Vì sao |
|---|---|
| Nhiệm vụ / action item | Ngoài phạm vi. TrustCabinet dừng ở biên bản đã chốt — xem mục "Không làm" trong [README](../../README.md). Không có `tasks`, `assignments`, không có cột hạn hoàn thành ở đâu cả |
| Vector giọng ở bất kỳ đâu ngoài `voice_samples` | Từ 23/10/2026 Voice ID nằm trong phạm vi ([ADR-0027](../05-decisions/0027-voice-id-co-dong-y.md)): giọng mẫu chỉ lưu **đã mã hoá** trong `voice_samples`, dưới một `voice_consents` rút được. Vector các giọng trong bản ghi họp không lưu; `transcript_speakers` chỉ giữ gợi ý và tên Thư ký gán. Có test tự động chặn vector ở bảng khác. *Hai bảng đã vào mô hình đích (mục 7) từ 03/11/2026.* |
| Khoá mã hoá, sổ huỷ khoá | Không làm mã hoá phong bì |
| Tổ chức (`organizations`, `tenants`) | Hệ thống phục vụ **đúng một tổ chức**. Không có bảng tổ chức, không multi-tenant, không vùng lưu trú dữ liệu — xem [ADR-0004](../05-decisions/0004-mot-to-chuc-khong-co-don-vi.md) |
| Đơn vị / phòng ban (`org_units`) | Cũng theo ADR-0004: không có phân cấp cha–con, không gán người dùng vào đơn vị, không có "đơn vị chủ trì" cuộc họp. Mời họp là mời **từng người**. Có test tự động chặn việc thêm lại cột kiểu này |
| Hàng đợi job | ASR chạy nền bằng cơ chế đơn giản, không dựng job spine |
| Chữ ký biên bản (`minutes_signatures`) | PO 14/11/2026 bỏ ký số kể cả mô phỏng (SCRUM-37): Chủ toạ duyệt là ban hành. Bảng từng có sẵn từ đầu nhưng chưa bao giờ được ghi; migration `DropMinutesSignature` (PO 15/11/2026) xoá bảng và entity |

Về bản ghi âm: `recordings` có `ConsentObtainedAt`, `ConsentPurpose`, `RetainUntil`, `DeletedAt` —
bốn cột đó tồn tại để hệ thống **chứng minh được** đã xin đồng ý trước khi ghi, đã nêu mục đích, và
đã xoá khi tới hạn hoặc khi có yêu cầu. Nghĩa vụ theo Nghị định 13/2023/NĐ-CP, không phải thứ trang
trí. Ứng dụng phải từ chối ghi âm khi `ConsentObtainedAt` còn null, chứ không ghi trước rồi hỏi sau.

## Tham chiếu AI-eCabinet: lấy gì, bỏ gì

Hệ thống gốc có 34 bảng trên PostgreSQL. Phần lớn phần chênh lệch là hạ tầng ngoài phạm vi đồ án.

**Lấy ý tưởng:** tách lịch sử trạng thái thành bảng riêng chỉ ghi thêm; `sensitivity` là trục độc
lập với `status`; tách byte file (`StoredFile`) khỏi dòng kho và dòng cuộc họp — AI-eCabinet đã bỏ phiên bản (migration `0032`), TrustCabinet cũng vậy (ADR-0018); tách phiếu bầu khỏi người bầu để làm phiếu
kín; vai trò trong cuộc họp tách khỏi vai trò hệ thống.

**Bỏ hẳn:**

| Của hệ thống gốc | Vì sao không làm |
|---|---|
| `tenants` + Row-Level Security trên mọi bảng | TrustCabinet phục vụ một tổ chức |
| `residency_zone`, `key_domain`, `key_id` | Kéo theo yêu cầu lưu trú dữ liệu và mã hoá theo vùng |
| `persons` + `sessions` + Zitadel | Không dựng IdP riêng: đăng nhập bằng email/mật khẩu hoặc Google (`SCRUM-11`) |
| `relation_tuples`, `authz_epochs` (ReBAC) | RBAC phẳng đủ: vai trò là bảng `roles` quản trị viên tự thêm được ([ADR-0008](../05-decisions/0008-vai-tro-la-du-lieu.md)), quyền vẫn là enum |
| `encryption_keys`, `key_shred_ledger` | Không làm mã hoá phong bì |
| `job_outbox`, `job_stage`, `pipeline_job` | Không dựng job spine |
| `audit_log` chuỗi hash | `SCRUM-16` chỉ cần chỉ-ghi-thêm |
| `meeting_external_participants` | ~~Chưa nằm trong `SCRUM-20`~~ — **đã lật lại**: khách ngoài vào nghe bằng link mời, xem [ADR-0005](../05-decisions/0005-khach-ngoai-tham-du-bang-link-moi.md). Bảng chưa có, sẽ thêm khi làm story |

**Thêm so với hệ thống gốc:** `Meeting.Mode` và toàn bộ nhóm `call_sessions` / `call_participants`
— hệ thống gốc không tự làm phần gọi, TrustCabinet có gọi thoại/video trong ứng dụng nên đó là
điểm khác biệt chính của đồ án.

## Ràng buộc Agenda sau SCRUM-25

`AgendaItemStatus` chỉ gồm Pending, InProgress, Done. Migration AgendaExecutionInvariants kiểm tra dữ liệu cũ rồi thêm check constraint và unique partial index theo meeting_id khi status='InProgress'. Index (meeting_id, position) vẫn không unique; mọi writer khóa meeting trước khi đổi agenda. SCRUM-98 bỏ PlannedDurationMinutes; không tính/trả duration trong Agenda DTO, chỉ giữ ActualStartedAt/ActualEndedAt. Xem [contract Agenda](../03-api/08-chuong-trinh-nghi-su.md).

## Quyết định quyền bổ sung — PO 13/10/2026

Quyết định PO 20/10/2026 bỏ quyền bổ sung theo từng người. Quyền roster chỉ theo current role: Chair/Secretary active quản lý; mọi reader hợp lệ xem roster và phản hồi. Guest không có role nội bộ hoặc grants.

## SCRUM-98 — presenter và kết luận

Migration `SynchronizeAgendaWithPoRequirements` chỉ đổi Agenda. `LegacyPresenterName` map nguyên cột `presenter_name`; không suy ID từ tên/email. Guest presenter và conclusion author dùng FK Restrict. Check presenter không đồng thời hai ID; content/author/time conclusion cùng null hoặc cùng có giá trị. Assignment hợp lệ phải thuộc current roster (internal active; Guest chưa revoked); removal/revoke clear presenter cùng transaction. Không thay bảng nối tài liệu.

Có bất kỳ MeetingMinutes nào thì khóa sửa kết luận. Writer UC-70 phải dùng cùng meeting lock và tạo biên bản trong transaction đọc kết luận. Không có flag mới trên Meeting. Class diagram FE-05 vẫn còn biểu diễn tài liệu bằng liên kết đơn; BA Final Review đối chiếu bảng nối và contract này, không đổi nguồn diagram chỉ để đồng tên C#.

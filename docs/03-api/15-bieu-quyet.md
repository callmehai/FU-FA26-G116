# Biểu quyết — thiết kế contract cho BE (FE-11 / SCRUM-96)

Ngày 28/10/2026; cập nhật 30/10/2026. **Backend SCRUM-28 đã triển khai** UC-62a, UC-62b, UC-63–UC-67
(xem, nháp, mở, bỏ phiếu, đóng, kết luận) và sự kiện realtime ở [§7](#7-đã-triển-khai--scrum-28). **Backend SCRUM-96
đã triển khai** gắn / gỡ tài liệu (UC-68a, UC-68b), xác nhận đã đọc (UC-42) và chặn `MSG252` — xem
[§8](#8-đã-triển-khai--scrum-96).

Nguồn đã đối chiếu: UC-62a, UC-62b, UC-63–UC-67, UC-42, UC-68a, UC-68b; BR-026, BR-090, BR-092, BR-093, BR-055, BR-086, BR-087, BR-091, BR-088, BR-089, BR-094–BR-099;
ADR-0014/0016/0017/0019/0020; sequence
[voting-management](../06-sequencediagram/voting-management/README.md) và UC-42; class diagram
[FE-11](../07-classdiagram/feature-11-voting-management-class-diagram.drawio); schema
[ERD](../02-design/02-erd.md); danh mục [MSG205–236, MSG252–255, MSG265–270](00-danh-muc-ma-thong-bao.md).

## 1. Phạm vi và ranh giới

| Trong phạm vi | Ngoài phạm vi |
|---|---|
| CRUD nháp, mở/đóng, bỏ phiếu, ghi kết luận | Quorum, biểu quyết trước/sau họp, Resolution |
| Gắn/gỡ tài liệu Vote khi `Draft` (UC-68) | Nhóm “Biểu quyết” trên tab tài liệu cuộc họp (UI UC-35a AF-1) — cùng dữ liệu `VoteDocument` |
| Xác nhận đã đọc tài liệu Vote (UC-42) | Ghi âm / transcript / biên bản |
| Guest bỏ phiếu qua invitation (ADR-0016) | Capability hệ thống — quyền theo vai trò cuộc họp |

- Prefix: `/api/meetings/{meetingId}/votes`.
- Auth: JWT user active, hoặc Guest session đã xác minh (cùng adapter UC-04 như điểm danh/agenda).
- Ẩn tài nguyên: meeting/vote không được đọc → `404` cùng body (không `403` lộ tồn tại).
- Mutation khóa Meeting (như agenda); kiểm lại quyền/trạng thái trong transaction trước khi ghi.
- Tally: đọc từ bộ đếm `VotingOption.BallotCount`, tăng trong cùng transaction với receipt (SCRUM-28, review PR #200) — xem §7.
- Realtime: `voteChanged` trên `/hubs/meetings` sau commit (cùng nhóm JoinMeeting); FE GET lại — xem §7.

## 2. Quyền theo trạng thái

| Thao tác | Actor | Meeting | Vote |
|---|---|---|---|
| GET danh sách / chi tiết | Ai đọc được Meeting; Draft chỉ Chair/Secretary hiện hành (BR-086, BR-087) | Approved+ cho chuẩn bị; mọi trạng thái có quyền xem Meeting cho Open/Closed | — |
| Tạo / sửa / xoá nháp; gắn / gỡ tài liệu | Chair **hoặc** Secretary hiện hành | Approved, Published, InProgress (khi `End`, hệ thống xoá nháp còn lại — §7) | Draft |
| Mở phiếu | Chỉ Chair hiện hành | InProgress | Draft; không có Vote Open khác |
| Bỏ phiếu | Người trong `VoteEligibleVoter` + còn quyền Meeting | InProgress | Open |
| Đóng phiếu | Chỉ Chair hiện hành | InProgress hoặc Ended | Open |
| Ghi kết luận | Chỉ Chair hiện hành | InProgress hoặc Ended | Closed, chưa có conclusion |
| Xác nhận đã đọc (UC-42) | Người trong danh sách bỏ phiếu đã chốt của biểu quyết Open gắn tài liệu + còn quyền Meeting | InProgress | Open (tài liệu chỉ gắn nháp: Thành viên/Khách `404/MSG156` do nháp bị ẩn — BR-086, BR-087; Chủ toạ/Thư ký `409/MSG224` do nháp chưa có danh sách chốt) |

## 3. Endpoint

| Method | Path | UC | Thành công |
|---|---|---|---|
| GET | `/api/meetings/{meetingId}/votes` | UC-62a | 200 snapshot danh sách |
| GET | `/api/meetings/{meetingId}/votes/{voteId}` | UC-62b | 200 chi tiết theo trạng thái |
| POST | `/api/meetings/{meetingId}/votes` | UC-63 | 201/MSG210 |
| PUT | `/api/meetings/{meetingId}/votes/{voteId}` | UC-63 AF-1 | 200/MSG211 |
| DELETE | `/api/meetings/{meetingId}/votes/{voteId}` | UC-63 AF-2 | 200/MSG212 |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/open` | UC-64 | 200/MSG217 |
| POST | `/api/meetings/{meetingId}/votes` + `"openImmediately": true` | UC-63 AF-3 → UC-64 | 200/MSG217 (không tạo Draft nếu mở lỗi) |
| PUT | `/api/meetings/{meetingId}/votes/{voteId}` + `"openImmediately": true` | UC-63 AF-3 → UC-64 AF-1 | 200/MSG217 (mở lỗi thì nháp giữ nguyên, không lưu phần sửa) |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/ballots` | UC-65 | 200/MSG227 |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/close` | UC-66 | 200/MSG229 + tally |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/conclusion` | UC-67 | 200/MSG235 |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/documents` | UC-68a | 200/MSG265 |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/documents/from-library` | UC-68a AF | 200/MSG265 |
| POST | `/api/meetings/{meetingId}/votes/{voteId}/documents/upload` | UC-68a AF | 200/MSG265 (multipart) |
| DELETE | `/api/meetings/{meetingId}/votes/{voteId}/documents/{meetingDocumentId}` | UC-68b | 200/MSG268 |
| POST | `/api/meetings/{meetingId}/documents/{meetingDocumentId}/read-confirmation` | UC-42 | 200/MSG253 |

Ba nguồn gắn tài liệu tách endpoint giống SCRUM-112 (agenda), không gộp một body `source` đa hình
trừ khi BE và FE thống nhất lại trong cùng PR.

## 4. Body và snapshot

### Tạo / sửa nháp / mở ngay

```json
{
  "title": "Thông qua kế hoạch Q4",
  "description": "",
  "options": ["Đồng ý", "Không đồng ý", "Không ý kiến"],
  "isAnonymous": false,
  "eligibleRoles": ["Chair", "Secretary", "Member", "Guest"],
  "openImmediately": false
}
```

- `title` trim 1–300; `description` mặc định `""`, tối đa 4000.
- `options`: 2–20 chuỗi khác nhau sau trim, mỗi chuỗi 1–200; không nhận `id` từ client khi tạo. Quá 20 phương án →
  `400/MSG209`, `errors.options` (audit validation 22/12/2026); form ẩn nút "Thêm phương án" khi đủ 20.
- `isAnonymous` bắt buộc bool; `eligibleRoles` ≥ 1 giá trị trong `Chair|Secretary|Member|Guest`.
- PUT thay toàn bộ trường cấu hình; chỉ khi Vote còn `Draft`. PUT cũng nhận `openImmediately` (mở từ form sửa).
- `openImmediately: true`: chỉ Chair + Meeting `InProgress`; thành công → status `Open`, không
  để lại Draft lỗi; thất bại giữ form phía FE, DB không đổi nháp cũ (UC-63 AF-3).

### Bỏ phiếu

```json
{ "optionId": "<guid>" }
```

Một lựa chọn; không đổi/rút sau khi ghi (BR-092, BR-093). Body sai Content-Type (`415/MSG34`), quá 64 KiB (`413/MSG87`) hoặc
không đọc được (`400/MSG222`) bị từ chối **trước** mọi kiểm tra nghiệp vụ (không trong danh sách, đã đóng, đã bỏ phiếu, chưa
đọc tài liệu), sau bước không thấy cuộc họp / biểu quyết (`404`). Mọi phiếu ghi `VoteReceipt` có voter và tăng bộ đếm của phương án.
Phiếu công khai thêm một dòng `VoteChoice` ghi người chọn; phiếu kín **không ghi `VoteChoice`** (§7).

### Kết luận

```json
{ "conclusion": "Passed", "note": "" }
```

`conclusion` ∈ `Passed|NotPassed|Deferred` (đúng hoa thường); `note` tùy chọn, trim, tối đa 2000 — doc,
validation và cột `conclusion_note` cùng một số từ SCRUM-28. Ghi một lần, không sửa (BR-099). Hệ thống không
suy từ tally (BR-099).

### Gắn từ tài liệu cuộc họp / kho

```json
{ "meetingDocumentIds": ["…"] }
```

```json
{ "documentIds": ["…"] }
```

Upload: multipart, cùng giới hạn loại/dung lượng tài liệu cuộc họp (BR-069, UC-36a, UC-39, NFR, MSG288
nếu áp dụng cùng lần). Tất cả hoặc không (UC-36b). Gỡ Vote không gỡ MeetingDocument (UC-68b).

### Xác nhận đã đọc

```json
{ "lastPageReached": true }
```

Client chỉ gửi khi đã cuộn tới trang cuối trong viewer (UC-42). Body sai định dạng bị từ chối trước mọi kiểm tra nghiệp vụ
(§8 bước 2). Server kiểm tra đã-xác-nhận trước (khớp §8 bước 5): đã xác nhận rồi → `200/MSG253`, `alreadyConfirmed: true` kể cả khi lần này gửi
`lastPageReached: false`; chưa xác nhận mà `lastPageReached !== true` → `400/MSG254`. Xác nhận theo (actor, MeetingDocument); dùng chung mọi
Vote cùng tài liệu (UC-42); không rút; không liên kết với `VoteChoice` (BR-096, BR-097).

### Snapshot danh sách (GET)

```json
{
  "meetingId": "<guid>",
  "meetingStatus": "InProgress",
  "serverTime": "2026-10-28T10:00:00+00:00",
  "permissions": {
    "canManageDraft": true,
    "canOpen": true,
    "canClose": false,
    "canRecordConclusion": false
  },
  "votes": [{
    "id": "<guid>",
    "title": "…",
    "status": "Open",
    "isAnonymous": false,
    "eligibleRoles": ["Chair", "Secretary", "Member", "Guest"],
    "openedAt": "…",
    "closedAt": null,
    "eligibleCount": 12,
    "receiptCount": 3,
    "conclusion": null,
    "documentCount": 2,
    "actions": {
      "canEdit": false,
      "canDelete": false,
      "canAttachDocuments": false,
      "canOpen": false,
      "canCast": true,
      "canClose": true,
      "canRecordConclusion": false,
      "canViewResult": false
    }
  }]
}
```

- Lọc Draft khỏi danh sách nếu actor không phải Chair/Secretary hiện hành; đếm/`votes` chỉ phần
  nhìn thấy (BR-086, BR-087). Danh sách rỗng vẫn 200; FE có thể hiện MSG207.
- Chi tiết Open: turnout `receiptCount`/`eligibleCount`, **không** lộ lựa chọn cá nhân khi còn Open.
- Chi tiết Closed: tally theo option; phiếu công khai có thể kèm lựa chọn từng người / “chưa bỏ”;
  phiếu kín chỉ tổng.

## 5. Mã lỗi (trích)

| Tình huống | HTTP | MSG |
|---|---|---|
| Không truy cập Meeting/Vote / Draft bị ẩn | 404 | MSG205 |
| Không tải danh sách / chi tiết | 500/503 | MSG206 / MSG208 |
| Body cấu hình sai | 400 | MSG209 |
| Không còn quyền quản lý Draft | 409 | MSG213 |
| Lỗi lưu tạo/sửa/xoá nháp | 503 | MSG214–216 |
| Không được mở / đã có Open / không ai đủ điều kiện | 409 | MSG218–220 |
| Lỗi mở | 503 | MSG221 |
| Chưa chọn / option sai / không đủ điều kiện / hết nhận phiếu / đã bỏ | 400/409 | MSG222–226 |
| Chưa xác nhận đọc hết tài liệu Vote | 409 | MSG252 |
| Lỗi ghi phiếu | 503 | MSG228 |
| Không được đóng / lỗi đóng | 409/503 | MSG230–231 |
| Kết luận sai / đã ghi / không được ghi | 400/409 | MSG232–234 |
| Lỗi ghi kết luận | 503 | MSG236 |
| Gắn trùng / lỗi gắn / gỡ không còn / lỗi gỡ | 409/503/404/503 | MSG266 / MSG267 / MSG269 / MSG270 |
| Tài liệu cuộc họp không truy cập (UC-42) | 404 | MSG156 |
| Chưa tới trang cuối / lỗi xác nhận đọc | 400/503 | MSG254 / MSG255 |

Câu tiếng Việt khi triển khai lấy từ catalogue (cột thông báo chuẩn hiện là tiếng Anh dành sẵn —
BE/BA đổi sang tiếng Việt cùng PR code, không đổi mã).

## 6. Schema BE (SCRUM-96)

Đã có đủ: `VotingSession`, `VotingOption`, `VoteReceipt`, `VoteChoice`, `VoteEligibleVoter`, `VoteDocument` và
`DocumentReadConfirmation` (bảng `document_read_confirmations`, migration `DocumentReadConfirmations`, SCRUM-96) — xem
[ERD](../02-design/02-erd.md). `VotingSession.Title` tối đa 300 ký tự.

## 7. Đã triển khai — SCRUM-28

Code: `backend/TrustCabinet.Web/Endpoints/VoteEndpoints.cs`, `backend/TrustCabinet.Infrastructure/Votes/`,
`backend/TrustCabinet.Domain/Votes/`; test `tests/TrustCabinet.Web.Tests/Votes/`. HTTP của từng mã ở
[catalogue](00-danh-muc-ma-thong-bao.md#biểu-quyết--contract-backend-scrum-28).

### Khác hoặc chốt thêm so với các mục trên

- **Đường dẫn** theo §3 (`/api/meetings/{meetingId}/votes/{voteId}/…`), không phải `/api/votes/{id}/…` như mô tả
  ticket SCRUM-28.
- **Thứ tự kiểm tra khi bỏ phiếu** theo sequence UC-65: không đọc được → `404/MSG205`; không trong danh sách chốt →
  `409/MSG224`; không Open hoặc cuộc họp không InProgress → `409/MSG225`; đã bỏ → `409/MSG226`; rồi mới tới
  `400/MSG222` (thiếu `optionId`) và `400/MSG223`.
- **Guest đủ điều kiện** = lời mời chưa thu hồi lúc mở phiếu. "Email đã xác minh" là việc của UC-04, chưa có ở Backend;
  khi bỏ phiếu, Guest vẫn phải có phiên đã xác minh còn hiệu lực (adapter `IParticipantGuestAccess`). Xác minh sau lúc mở
  phiếu vẫn bỏ phiếu được (PO 30/10/2026).
- **Danh sách chốt lúc mở cho mọi người, kể cả Khách** (PO 08/11/2026, Jira SCRUM-28; thay quyết định PO 30/10/2026):
  mở phiếu rồi thì không ai mới vào danh sách nữa. Khách được mời trong lúc phiếu Open, cũng như người nội bộ được thêm
  sau lúc mở, không bỏ phiếu được ở phiếu đó (`409/MSG224`, `actions.canCast: false`), `eligibleCount` không đổi; họ có
  tên ở phiếu mở sau. Ngoại lệ "Khách mời sau vẫn vào danh sách" trước đây đã bỏ.
  Danh sách tính theo **người**, nhận ra bằng email (không phân biệt hoa thường), không theo lời mời (SCRUM-133): Khách đã
  có tên lúc mở, bị gỡ rồi được mời lại cùng email, nhận lời mời có ID mới. Nếu chưa bỏ phiếu thì chỗ của họ chuyển sang
  lời mời mới để vẫn bỏ được đúng một phiếu (đây không phải người mới); nếu đã bỏ phiếu thì lời mời mới không có chỗ
  (`409/MSG224`). Cả hai trường hợp `eligibleCount` giữ nguyên.
- **Nháp chưa mở bị xoá khi cuộc họp kết thúc** (PO 08/11/2026, Jira SCRUM-28): mở phiếu cần cuộc họp InProgress
  (BR-090), nên nháp còn lại lúc `End` không dùng được nữa. Cùng transaction với `POST /api/meetings/{id}/transitions`
  `End`, hệ thống xoá mọi Vote `Draft` của cuộc họp (kèm phương án và liên kết tài liệu, như xoá nháp tay; tài liệu cuộc
  họp vẫn giữ) và ghi **một dòng `audit_log` cho mỗi nháp**: `action = vote.draft_deleted_on_meeting_end`,
  `objectType = VotingSession`, `objectId` = id nháp, `actorId = null` (hệ thống làm), `details` gồm `meetingId`,
  `endedById` (Chủ toạ kết thúc họp), `title`, `description`, `isAnonymous`, `eligibleRoles`, `options`,
  `meetingDocumentIds`, `createdById`, `createdAt`. Vote Open và Closed không đổi (BR-086, BR-087). Kết thúc lỗi thì nháp còn
  nguyên và không có dòng nhật ký nào. Sau commit, mỗi nháp phát một `voteChanged` `DraftDeleted` cho Chair/Secretary.
- **Nháp bị xoá khi cuộc họp bị huỷ** ([ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md)): cuộc họp đã huỷ không bao giờ bắt đầu nên nháp cũng
  không mở được. Cùng transaction với `Cancel` của người tổ chức và với tự huỷ (BR-029), hệ thống xoá mọi Vote `Draft` như
  khi kết thúc, mỗi nháp một dòng audit `action = vote.draft_deleted_on_meeting_cancel`, `details` như trên nhưng có
  `cancelledById` (người huỷ; `null` khi hệ thống tự huỷ) thay cho `endedById`, `reason = "meeting_cancelled"`. Không phát
  `voteChanged`: trang cuộc họp nhận `MeetingChanged` và đọc lại. Job `DataRetentionWorker` xoá thêm nháp còn sót trong cuộc
  họp đã huỷ từ trước, cùng audit đó.
- **Guest chỉ xem biểu quyết khi cuộc họp Published hoặc InProgress**; cuộc họp kết thúc thì Guest nhận `404/MSG205`
  (PO 30/10/2026, cùng luật `GuestAccessRules.MeetingOpen` với mọi đường đọc của Khách). Người nội bộ vẫn xem được sau khi kết thúc.
- **Người dùng đủ điều kiện** = phân công hiện hành, tài khoản còn hoạt động, giữ vai trò đã chọn và đọc được cuộc họp.
  Điểm danh không liên quan (BR-091).
- **Phương án trùng** so sánh sau trim, không phân biệt hoa thường (`Đồng ý` và `đồng ý` là trùng).
- **Mở từ form** (`openImmediately: true`) dùng được ở cả POST (tạo) lẫn PUT (sửa nháp), trả `200/MSG217`, không phải `201`.
  Mở lỗi thì không lưu gì: POST không để lại nháp, PUT giữ nháp như trước khi sửa (UC-64 AF-1, EX-5). Thư ký gửi kèm cờ
  này nhận `409/MSG218`. Thành viên gọi POST nhận `409/MSG213` (nhánh EX-2 đi trước AF-3 trong sequence UC-63); gọi PUT
  thì nhận `404/MSG205`, vì nháp bị ẩn với Thành viên như ở mọi thao tác trên nháp có sẵn (BR-086, BR-087).
- **Thứ tự kiểm tra khi mở từ form** theo sequence UC-64: `MSG218` → `MSG219` → `MSG209` → `MSG220`.
- **Đóng phiếu** trả kèm `result` (cùng dạng `result` của chi tiết).
- **Tài khoản bị vô hiệu hoá** nhận `403` body rỗng, như điểm danh.

### Chi tiết (GET `/votes/{voteId}`)

Ngoài các trường của dòng danh sách: `description`, `options[] { id, position, label }`, `isEligible`, `hasVoted`
(cả hai theo người gọi), `result` (null khi chưa Closed):

```json
{
  "ballotCount": 2,
  "options": [{ "optionId": "<guid>", "label": "Đồng ý", "count": 1, "percentage": 50 }],
  "voters": [{ "id": "<userId | invitationId>", "kind": "Internal", "displayName": "…", "optionId": null }]
}
```

`percentage` làm tròn 2 chữ số, null khi chưa ai bỏ (BR-098). `voters` chỉ có ở phiếu công khai — `optionId: null`
là chưa bỏ (BR-096, BR-097); phiếu kín luôn `voters: null` (BR-096, BR-097). Dòng danh sách có thêm `hasVoted`.

### Realtime

Sự kiện `voteChanged` `{ eventId, meetingId, voteId, changeType, title, occurredAt }`, `changeType` ∈
`DraftCreated | DraftUpdated | DraftDeleted | Opened | BallotCast | Closed | ConclusionRecorded`.

- Ba sự kiện `Draft*` chỉ gửi Chair/Secretary hiện hành (BR-086, BR-087); còn lại gửi mọi người đang đọc được cuộc họp, kể cả
  Guest. `DraftDeleted` cũng phát khi cuộc họp kết thúc và hệ thống xoá nháp còn lại, mỗi nháp một sự kiện.
- `title` chỉ có ở `Opened`, cho thông báo nổi "Chủ toạ mở biểu quyết: {nội dung}". `BallotCast` không có gì về người
  bỏ phiếu.
- Thao tác bị từ chối hoặc lỗi không phát gì.

### Phiếu kín ở tầng dữ liệu

Phiếu kín **không ghi dòng nào vào `vote_choices`** (migration `SecretBallotsCountedOnOptions`). Lý do: review PR #200
cho thấy dù choice không có người, không có thời điểm và Id ngẫu nhiên, một câu `SELECT` thường (không `ORDER BY`)
vẫn trả các choice đúng theo thứ tự ghi, khớp từng dòng với `vote_receipts` sắp theo `cast_at`.

- Mỗi phiếu (kín hay công khai) tăng `voting_options.ballot_count` trong cùng transaction với receipt. Bộ đếm lưu mã hoá
  ([ADR-0105](../05-decisions/0105-ma-hoa-du-lieu-luc-luu.md), SCRUM-292): khoá mọi phương án của phiên (`FOR UPDATE`), giải mã, cộng 1
  cho phương án được chọn, rồi ghi lại **mọi** phương án với bản mã mới cùng độ dài và không đổi `updated_at`, nên `xmin`,
  timestamp và bản mã của các dòng phương án không cho biết dòng nào vừa tăng. Kiểm phiếu đọc bộ đếm này.
- `vote_choices` chỉ còn phiếu công khai, mỗi dòng ghi người chọn; phương án nằm trong cột `voting_option` mã hoá, gắn với phiên
  và người chọn, không có khoá ngoại. Ràng buộc `ck_vote_choices_one_voter`
  (`num_nonnulls(voter_id, guest_invitation_id) = 1`) chặn ở DB mọi choice không tên. `cast_at` đã bỏ khỏi
  `vote_choices`; thời điểm bỏ phiếu chỉ ở receipt.
- Test `A_secret_ballot_leaves_nothing_that_pairs_a_choice_with_its_voter` dựng lại phép thử của review (3 người, 3
  phương án khác nhau): không có choice nào, bộ đếm đúng, mọi dòng phương án cùng một `xmin` và `updated_at` không đổi.
- Còn lại: người theo dõi DB **liên tục** trong lúc phiếu mở **và có khoá mã hoá** có thể so hai lần đọc để thấy bộ đếm nào vừa tăng khi một
  receipt mới xuất hiện. Một ảnh chụp DB tại một thời điểm thì không ghép được. Xem
  [ERD](../02-design/02-erd.md#biểu-quyết-ẩn-danh--đọc-kỹ-chỗ-này).

### Khoá và đồng thời

Mọi thao tác ghi khoá `meetings` trước (bỏ phiếu: `FOR SHARE`, còn lại `FOR UPDATE`), rồi tài khoản người gọi
(`FOR SHARE`), rồi phiên biểu quyết. Hai lệnh mở cùng lúc: một `MSG217`, một `MSG219`. Hai phiếu cùng người cùng lúc:
một `MSG227`, một `MSG226` — unique index của `vote_receipts` giữ phiếu đầu.

## 8. Đã triển khai — SCRUM-96

Code: cùng chỗ với §7, thêm `DocumentReadConfirmation` (entity, cấu hình, migration `DocumentReadConfirmations`);
test `tests/TrustCabinet.Web.Tests/Votes/VoteDocumentEndpointTests.cs` và `VoteReadConfirmationTests.cs`.

### Gắn / gỡ tài liệu (UC-68a, UC-68b)

| Endpoint | Body | Thành công | Lỗi riêng |
|---|---|---|---|
| `POST …/votes/{voteId}/documents` | `{ "meetingDocumentIds": [...] }` | 200/MSG265, `documents: []` | 404/MSG170, 409/MSG266, 503/MSG267 |
| `POST …/votes/{voteId}/documents/from-library` | `{ "documentIds": [...] }` (tài liệu trong kho của người gọi) | 200/MSG265, `documents` = tài liệu cuộc họp vừa thêm; tệp đã có trong cuộc họp thì gắn tài liệu cuộc họp sẵn có, không thêm dòng mới | 400/MSG249, 409/MSG266 (đã gắn biểu quyết này), 503/MSG166 |
| `POST …/votes/{voteId}/documents/upload` | multipart `files`, như UC-36a AF-1 | 200/MSG265, `documents` = tài liệu cuộc họp vừa thêm | 400/MSG164, 400/MSG288, 409/MSG346, 503/MSG166 |
| `DELETE …/votes/{voteId}/documents/{meetingDocumentId}` | — | 200/MSG268, kèm `meetingDocumentId` | 404/MSG269, 503/MSG270 |

- Chung cho cả bốn: không thấy cuộc họp / biểu quyết, hoặc nháp mà người gọi không được thấy → `404/MSG205`; không phải
  Chủ toạ / Thư ký hiện hành, cuộc họp ngoài Approved/Published/InProgress, hoặc biểu quyết không còn Draft → `409/MSG213`
  (BR-086, BR-087, BR-094, BR-095). Upload kiểm hai điều này **trước** khi đọc body, nên bị từ chối thì không byte nào lên kho.
- Tất cả hoặc không (UC-36b): một tài liệu sai thì không gắn gì; trùng ID trong cùng body được gộp.
- Từ kho / tải lên: tài liệu được thêm vào cuộc họp rồi gắn vào biểu quyết trong cùng một lần lưu; tệp tải lên cũng vào
  thư mục tải lên trong kho của người tải (BR-072, BR-073). Lưu lỗi trả `MSG166` của UC-36a theo sequence UC-68a.
- Gỡ chỉ xoá liên kết; tài liệu ở lại cuộc họp với liên kết mục nghị sự, góp ý và xác nhận đọc (UC-68b). Tài liệu đã bị
  gỡ khỏi cuộc họp coi như không còn gắn → `404/MSG269`.
- Realtime: `voteChanged` với `changeType: "DocumentsChanged"`, chỉ gửi Chủ toạ / Thư ký (nháp, BR-086, BR-087); gắn từ kho hoặc
  tải lên còn phát `documentsChanged` của tab Tài liệu.

### Xác nhận đã đọc (UC-42)

`POST /api/meetings/{meetingId}/documents/{meetingDocumentId}/read-confirmation`, body `{ "lastPageReached": true }`;
Guest dùng được (phiên khách còn hiệu lực). Response có `Cache-Control: no-store`, như các endpoint biểu quyết.

> **Không phải chốt bảo mật (UC-42).** Server chỉ ghi nhận **lời xác nhận của người dùng**, không kiểm việc đọc: nó
> không biết người dùng đã mở, cuộn hay đọc tài liệu, và ai gửi thẳng `lastPageReached: true` cũng được ghi nhận. Việc
> cuộn tới trang cuối do viewer (UC-35b, FE) đảm bảo. Không có cách nào phía server chứng minh người dùng đọc thật (ghi lại
> lần mở tài liệu cũng chỉ chặn được người lười), nên PO chốt 30/10/2026 giữ như vậy, không thêm bảng hay migration.

```json
{ "code": "MSG253", "message": "…", "meetingId": "…", "meetingDocumentId": "…",
  "confirmedAt": "2026-10-30T09:00:00+00:00", "alreadyConfirmed": false }
```

- Thứ tự kiểm tra:
  1. không thấy cuộc họp, tài liệu đã gỡ / của cuộc họp khác, hoặc tài liệu không gắn biểu quyết nào mà người gọi được
     thấy → `404/MSG156`;
  2. body sai Content-Type → `415/MSG34`, quá 64 KiB → `413/MSG87`, không đọc được → `400/MSG254` (audit validation
     22/12/2026: trước đó các lỗi này đứng sau bước 5, nên body hỏng vẫn được `200` hay `409`);
  3. người gọi không có trong danh sách bỏ phiếu đã chốt của biểu quyết nào gắn tài liệu này → `409/MSG224` (kể cả Chủ
     toạ / Thư ký khi tài liệu chỉ gắn với nháp: nháp chưa có ai được bỏ phiếu);
  4. không biểu quyết nào trong số đó còn Open, hoặc cuộc họp không InProgress → `409/MSG225`;
  5. **đã xác nhận rồi → `200/MSG253`, `alreadyConfirmed: true`, giữ `confirmedAt` cũ** (AF-1, kể cả khi lần này gửi
     `lastPageReached: false`);
  6. `lastPageReached` khác `true` → `400/MSG254`; lưu lỗi → `503/MSG255`.

  Bước 3–4 dùng lại mã của UC-65 cho cùng tình huống, để chỉ người đang chờ bỏ phiếu mới tạo được bản ghi đã đọc
  (review PR #202). Chạy trong một transaction, chia sẻ khoá dòng `meetings` như khi bỏ phiếu. Hai lần bấm cùng lúc:
  unique index giữ lần đầu, lần sau nhận `alreadyConfirmed: true`.
- "Biểu quyết người gọi được thấy": Chủ toạ / Thư ký — mọi biểu quyết; người khác — chỉ biểu quyết Open / Closed. Tài liệu
  chỉ gắn với nháp trả `MSG156` cho Thành viên / Khách, để không lộ có nháp (BR-086, BR-087).
- Xác nhận thuộc (người, tài liệu cuộc họp), dùng cho mọi biểu quyết gắn cùng tài liệu, không rút (UC-42). Bảng
  `document_read_confirmations` không có cột nào trỏ tới biểu quyết, phương án hay phiếu (BR-096, BR-097).

### Bỏ phiếu khi biểu quyết có tài liệu (UC-65 EX-8)

- Sau `MSG224` / `MSG225` / `MSG226`, trước `MSG222` (thiếu `optionId`) / `MSG223` (sequence UC-65); body sai định dạng
  (`415/MSG34`, `413/MSG87`, `400/MSG222` khi không đọc được) bị từ chối trước cả `MSG224`: còn tài liệu của biểu quyết (chưa bị gỡ
  khỏi cuộc họp) mà người gọi chưa xác nhận → `409/MSG252`, body kèm `documents` là danh sách chưa đọc (cùng dạng
  `documents` của chi tiết). Tài liệu bị gỡ khỏi cuộc họp khi biểu quyết đang Open thì không còn tính (UC-65).
- Chi tiết (`GET …/votes/{voteId}`) có thêm `documents: [{ id, fileName, contentType, byteSize, pageCount,
  readConfirmedAt }]` — `id` là MeetingDocument ID, `readConfirmedAt` theo người gọi, `null` = chưa đọc. `documentCount`
  (danh sách và chi tiết) chỉ đếm tài liệu còn trong cuộc họp.
- `actions.canCast` chỉ tính trạng thái + vai trò, **không** tính việc đọc tài liệu. Hai lớp bảo vệ song
  song (PO chốt 16/11/2026, note 52): FE tự khoá nút "Gửi phiếu" khi còn `readConfirmedAt: null`; gọi thẳng
  mà chưa đọc hết tài liệu vẫn bị server chặn `409/MSG252` (thứ tự kiểm tra ở §8 và UC-65 EX-8).

### Tài liệu của biểu quyết ở tab Tài liệu

- Khách đã mở được `GET …/documents` và `…/content` từ SCRUM-123, nên đọc tới trang cuối rồi xác nhận như thành viên
  (lỗ hở ghi ở đây trước kia đã đóng).
- Từ 02/11/2026, `GET /api/meetings/{id}/documents` trả thêm `votes`: tài liệu theo từng biểu quyết người gọi xem được, kèm
  `readConfirmedAt` của chính người gọi — nhóm "Biểu quyết" của tab Tài liệu (UC-35a AF-1, SCRUM-21). Cùng luật thấy nháp
  (BR-086, BR-087) và cùng dữ liệu xác nhận (UC-42) với chi tiết biểu quyết; xem
  [11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#get-apimeetingsmeetingiddocuments--uc-32a).

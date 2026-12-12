# Nhật ký hệ thống — SCRUM-16 (UC-12)

**Trạng thái:** BE và FE đã triển khai 10/11/2026 · Đặc tả: [UC-12](../01-requirements/05-use-case-specifications.md),
BR-012, BR-009–BR-011, BR-022, BR-023, [đặc tả sơ bộ](../notes/NOTE-dac-ta-so-bo-scrum-16.md),
[sequence](../06-sequencediagram/role-management/UC12_ViewAuditLog.txt).

Quản trị xem lại các việc quan trọng đã được ghi: ai làm, việc gì, trên đối tượng nào, lúc nào, từ IP nào. Nhật ký **chỉ
đọc**: không endpoint nào sửa hay xoá một dòng, và `TrustCabinetDbContext` từ chối mọi lần lưu sửa/xoá `audit_log`
(BR-012). Xem nhật ký không tự ghi thêm dòng nào.

## Quyền

Cả ba endpoint nằm sau `RequireAdminUsers()` — dùng lại quyền *Quản trị người dùng*, không có quyền riêng (Q2):

| Trường hợp | Kết quả |
|---|---|
| Chưa đăng nhập | `401` |
| Vai trò không có `AdminUsers` (kể cả token còn claim nhưng database đã gỡ) | `403`, không mã |
| Route giao diện `/mgmt/admin/audit-log` thiếu quyền | FE hiện `404` như mọi route bị hạn chế |

## `GET /api/audit-log`

| Tham số | Kiểu | Ý nghĩa |
|---|---|---|
| `from`, `to` | ISO 8601 **có múi giờ** (`2026-11-10T08:00:00+07:00`; trong URL viết `%2B07:00` — dấu `+` không mã hoá thành khoảng trắng và bị `MSG469`) | Khoảng `occurredAt`, tính cả hai đầu. `from` không được sau `to` |
| `actor` | Guid tài khoản, `guest` hoặc `system` | Một tài khoản; mọi dòng của Khách; mọi dòng hệ thống tự ghi |
| `action` | mã sự kiện | Phải là một `code` của `/event-types` |
| `q` | 1–100 ký tự | Tìm không phân biệt hoa thường **và dấu** (`unaccent`: `hop thuong` khớp `Họp thường`, `d` khớp `đ`) trong mã đối tượng, **tên** đối tượng — đúng `objectName` (xem dưới; tên của đối tượng thuộc cuộc họp Mật không bao giờ khớp, mã thì vẫn khớp) — và các **giá trị** trong `details` (với dòng Mật: trừ các khoá tên đã bỏ) (không khớp tên trường hay `null`); `%`, `_`, `\` được tìm đúng ký tự đó. Không khớp tên người thực hiện |
| `page`, `pageSize` | số nguyên | Mặc định `1`, `20`; `pageSize` tối đa `100` |

Mọi tiêu chí phải cùng khớp. Thứ tự: `occurredAt` giảm dần, rồi `id` giảm dần. Trang vượt quá số trang trả
`items` rỗng.

**Lỗi**

| Mã | HTTP | Khi nào |
|---|---|---|
| `MSG469` | 400 | Thời điểm sai định dạng hoặc thiếu múi giờ, `from` sau `to`, `actor`/`action` không hợp lệ, `q` quá 100 ký tự, `page`/`pageSize` ngoài khoảng, tham số lạ, tham số gửi hai lần. `errors` theo tên tham số |
| `MSG470` | 500 | Không đọc được database |

Không có dòng nào khớp (AF-3) là `200` với `items: []`, `totalCount: 0`, `totalPages: 0` — màn hình tự hiện câu.

**Response `200`**

```json
{
  "items": [
    {
      "id": "0192f3a1-…",
      "occurredAt": "2026-11-10T03:12:45.123+00:00",
      "actor": { "kind": "user", "id": "0192…", "name": "Nguyễn Văn A", "email": "a@example.com" },
      "action": "user.updated",
      "actionLabel": "Sửa tài khoản",
      "objectType": "User",
      "objectId": "0192…",
      "objectName": "Trần Thị B",
      "objectSecret": false,
      "ipAddress": "203.0.113.7",
      "details": { "Email": "b@example.com", "IsActive": false }
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1284,
  "totalPages": 65
}
```

- `actor.kind`: `user`, `guest` hoặc `system` (UC-12). Với `guest`, `id` là mã **lời mời** và `name`/`email` là tên,
  email được mời (không phải tên Khách tự khai). Với `system`, `id`, `name`, `email` đều `null`.
- `objectId` có thể `null`: sự kiện không gắn với một đối tượng (đổi quyền của nhiều vai trò một lúc).
- `objectName` là tên đối tượng như người dùng biết nó (PO 19/11/2026, thay câu "không tra tiêu đề cuộc họp" cũ của
  UC-12): `User` họ tên · `Role` tên vai trò · `Meeting` tiêu đề · `MeetingDocument` tên tệp · `VotingSession` tiêu đề
  biểu quyết · `MeetingMinutes`, `Recording`, `SpeechClip`, `TranscriptSpeaker` tiêu đề cuộc họp chứa nó ·
  `VoiceConsent`, `VoiceSample` họ tên chủ giọng · `CalendarShare` "chủ lịch → người xem" · `GuestSession` tên được
  mời. Đọc dòng còn sống trước (đổi tên thì hiện tên mới); dòng đã xoá thì lấy tên ghi trong `details` (`name`, `title`,
  `fileName` — vai trò đã xoá, nháp biểu quyết bị xoá khi kết thúc họp); câu nói, lượt ghi đã xoá thì lấy tiêu đề cuộc
  họp theo `meetingId` trong `details`. Không biết tên thì `null` (`Report`). Chỉ đọc tên: xem
  nhật ký không mở được gì mà nó nêu tên. Tra theo lô cho cả trang (một truy vấn), không N+1.
- **Cuộc họp Mật không lộ tên** (Hải 20/11/2026): đối tượng là, hoặc thuộc về, một cuộc họp `Secret` — chính cuộc họp,
  tài liệu, biểu quyết, biên bản, bản ghi, câu nói, người nói, phiên Khách — có `objectName: null` và
  `objectSecret: true` với **mọi** người xem nhật ký; `details` của dòng đó bỏ các khoá có thể chứa tên (`name`, `title`,
  `fileName`, `description`, `options`, cả dạng PascalCase). Cuộc họp chứa đối tượng lấy từ dòng còn sống, không còn thì
  từ `meetingId`/`MeetingId` trong `details` (người nói: `recordingId`); dòng đã xoá mà `details` không cho biết cuộc họp
  thì không xác định được độ mật và không che (hiện các nơi ghi đều lưu `meetingId`). Các loại khác `objectSecret: false`.
- `details` là JSON nguyên như lúc ghi; tên trường khác nhau giữa các loại sự kiện (có loại PascalCase, có loại
  camelCase). Hiện dạng key–value chỉ đọc, đừng dựa vào một tên trường cố định.
- `ipAddress` là địa chỉ của request đã gây ra việc đó, rỗng khi không có request (job tự huỷ cuộc họp). Nháp biểu
  quyết bị xoá khi kết thúc họp mang IP của Chủ toạ đã bấm kết thúc, dù người thực hiện là hệ thống.
- `actionLabel` là tên tiếng Việt; mã chưa có tên thì là chính mã đó.

## `GET /api/audit-log/event-types`

Danh sách cho ô lọc loại sự kiện, theo nhóm: `[{ "code": "auth.signed_in", "label": "Đăng nhập", "group": "Đăng nhập" }, …]`.
Tên nằm ở backend (`AuditEventCatalog`); `AuditEventCatalogTests` hỏng khi một mã trong `AuditActions` chưa có tên.

## `GET /api/audit-log/{id}/ai-input`

Hồ sơ đầu vào AI của lần tạo dự thảo mà một dòng `summary.requested` ghi lại (Lộc 12/12/2026,
[ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)): lời nhắc hệ thống, từng lần gọi mô hình với lời nhắc và
câu trả lời nguyên văn, và bản đếm hồ sơ đã dùng. Nội dung nằm (mã hoá) trên dự thảo, không chép vào nhật ký; dòng nhật ký
chỉ trỏ tới nó. Màn nhật ký mở nó bằng nút biểu tượng trong bảng chi tiết của dòng *Tạo dự thảo AI*.

| Kết quả | Khi nào |
|---|---|
| `200` `SummaryInputState` | Dòng là `summary.requested` |
| `404`, không mã | Không có dòng này, hoặc dòng ghi việc khác |
| `500` `MSG470` | Không đọc được database |

```jsonc
// SummaryInputState
{
  "state": "ready",                // ready | pending | failed | replaced | secret | not-kept
  "meetingId": "…",
  "input": {                       // chỉ có khi state = ready, còn lại null
    "rules": "Bạn là thư ký cuộc họp…",   // lời nhắc hệ thống, mọi lần gọi đều mang
    "facts": {
      "title": "…", "agendaItems": 2, "agendaConclusions": 1, "lines": 184,
      "speakers": ["Hoàng Đức Lộc", "Người nói 1"], "from": "ISO", "to": "ISO",
      "documents": ["Kế hoạch.pdf"],      // chỉ tên tệp, AI không đọc nội dung tài liệu
      "votes": ["… Kết luận: Thông qua."], // hệ thống tự chép vào mục III, không gửi cho AI
      "handOutLines": 3                   // câu giao việc đưa riêng cho bước viết mục I và III
    },
    "calls": [                     // từng lần gọi AI theo thứ tự, nguyên văn, trước khi hệ thống dọn câu trả lời
      { "step": "Tóm tắt “Báo cáo tiến độ”", "prompt": "TÊN CUỘC HỌP: …", "answer": "…", "milliseconds": 41200 },
      { "step": "Viết mục I và III", "prompt": "…", "answer": "MỤC TIÊU:\n…", "milliseconds": 18800 }
    ]
  },
  "model": "qwen2.5:7b-instruct", "generatedAt": "ISO"   // chỉ có khi state = ready
}
```

| `state` | Nghĩa |
|---|---|
| `ready` | Dự thảo của lần tạo này đã viết xong; `input` là thứ AI đã được đưa |
| `pending` | AI đang viết dự thảo của lần tạo này |
| `failed` | Lần tạo này thất bại: không có dự thảo nên không giữ hồ sơ đầu vào |
| `replaced` | Một lần tạo sau đã thay dự thảo (mỗi cuộc họp một dự thảo), hồ sơ đầu vào cũng thay theo; mở dòng *Tạo dự thảo AI* mới hơn |
| `secret` | Cuộc họp Mật: nhật ký không hiện gì của lời nói trong cuộc họp Mật (Hải 20/11/2026) |
| `not-kept` | Dự thảo viết xong nhưng không có hồ sơ đầu vào đi kèm |

## Màn hình (FE)

`/mgmt/admin/audit-log`, mục *Nhật ký hệ thống* dưới Quản trị — `features/audit/AuditLogPage.tsx`. Theo màn 3.3 trừ
D3–D7 (không Xuất CSV; người thực hiện có thêm Khách, Hệ thống; không "5 lần liên tiếp"; cột Đối tượng là loại + tên
tên đối tượng, hoặc 8 ký tự **cuối** của mã khi không có tên — 8 ký tự đầu của Guid v7 là thời điểm tạo, mọi thứ tạo
trong cùng một phút trùng nhau, nên 19/11/2026 tám lần tự huỷ của tám cuộc họp khác nhau cùng hiện "#01a1bf25" như một;
đối tượng thuộc cuộc họp Mật hiện "Họp Mật · #<8 ký tự cuối>").

- Mọi tiêu chí nằm trên URL (`from`, `to` dạng `YYYY-MM-DD`, `actor`, `action`, `q`, `page`, `pageSize`); giá trị sai
  dạng bị bỏ qua. Khoảng ngày là trọn ngày theo giờ máy người xem, gửi lên dạng UTC. Ngày bắt đầu sau ngày kết thúc
  thì báo dưới ô và **không** áp dụng.
- Khoảng ngày chọn trên **một** lịch (`components/DateRangeField.tsx`): bấm lần đầu là ngày bắt đầu, lần hai là ngày
  kết thúc, dải màu chạy theo con trỏ ở giữa (cả về trước ngày bắt đầu); bấm một ngày trước ngày bắt đầu thì hai đầu
  đổi chỗ — ngày đó thành ngày bắt đầu, ngày bắt đầu cũ thành ngày kết thúc — và khoảng được ghi luôn. Chỉ chọn một
  ngày thì đó là ngày bắt đầu, không có ngày kết thúc. Mở riêng ô
  "Từ ngày" hoặc "Đến ngày" để sửa một đầu; vẫn gõ được dd/mm/yyyy; nút *Xoá* trong lịch bỏ cả hai.
- Ô "Tìm theo đối tượng…" (màn 3.3): `q` khớp tên ở cột Đối tượng (mọi loại có tên), mã đối tượng và giá trị
  trong `details`, không phân biệt dấu.
- Ô người thực hiện: Khách, Hệ thống, rồi mọi tài khoản từ `GET /api/users` (hai người trùng tên thì hiện email; mã
  tài khoản trên URL không có trong danh sách thì hiện "Tài khoản không rõ"). Ngày không có thật trên URL bị bỏ qua.
- `auth.sign_in_failed`: chip đỏ, dòng nền đỏ nhạt.
- Bấm một dòng mở ngăn bên phải, chỉ đọc: thời điểm tới giây, người thực hiện, mã sự kiện, mã đối tượng đầy đủ, IP, rồi `details` từng
  khoá như đã ghi. Dòng *Tạo dự thảo AI* (`summary.requested`, trừ cuộc họp Mật) có thêm nút biểu tượng cạnh tiêu đề ngăn,
  mở bảng *Hồ sơ đầu vào AI* (`features/audit/AiInputSheet.tsx`): hồ sơ đầu vào, lời nhắc hệ thống, từng lần gọi AI có nút
  sao chép (Lộc 12/12/2026).
- `MSG469` (link sửa tay) → "Bộ lọc trên đường dẫn không hợp lệ." và *Đặt lại bộ lọc*; `MSG470` → câu của backend và
  *Thử lại*; `403` giữa phiên → `useAccessLost`.

## Nhận diện Khách

Khách không có tài khoản, nên dòng của Khách có `actor_id = null` và mã lời mời nằm trong `details`, dưới khoá mà từng
chỗ ghi đã dùng: `guestInvitationId` (xem tài liệu Mật, Khách xác minh), `invitationId` (Khách vào phòng họp),
`GuestInvitationId` (Khách tự xoá câu nói), `guest.InvitationId` (Khách trả lời lời mời). `actor_id = null` mà không có
khoá nào là hệ thống. Chỗ ghi mới dùng `guestInvitationId`.

## Sự kiện mới được ghi trong SCRUM-16

| Mã | Luật | Người thực hiện / đối tượng | `details` |
|---|---|---|---|
| `auth.signed_in` | BR-009–BR-011 | Tài khoản / `User` | `method`: `password` hoặc `google` |
| `auth.sign_in_failed` | BR-009–BR-011 | Tài khoản bị thử / `User` | `method`, `reason`: `invalid_password` hoặc `account_deactivated` |
| `guest.verified` | BR-009–BR-011 | Khách / `GuestSession` | `meetingId`, `guestInvitationId` |
| `meeting.<thao tác>` | BR-022, BR-023 | Người chuyển trạng thái, hệ thống khi tự huỷ / `Meeting` | `historyId`, `fromStatus`, `toStatus`, `reason`, người duyệt / người tổ chức cũ và mới nếu có |
| `minutes.issued` | BR-009–BR-011 | Chủ toạ / `MeetingMinutes` | `meetingId`, `revisionNumber`, `supersedesId` (bản đính chính), `confirmed` (luôn `true`, từ 30/11/2026: Chủ toạ đã tích ô xác nhận) |
| `summary.requested` | Lộc 12/12/2026, [ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md) | Chủ toạ hoặc Thư ký / `Meeting` | `meetingId`, `summaryId`, `role` (`Chair`/`Secretary`), `regenerated` (`true` khi đã có dự thảo, tức là Tạo lại). `occurredAt` trùng `requestedAt` của dự thảo: đó là khoá để mở hồ sơ đầu vào AI của đúng lần tạo này. Ghi cùng giao dịch với việc đưa vào hàng chờ; yêu cầu bị từ chối thì không ghi. Tên trên màn: *Tạo dự thảo AI* |
| `summary.reviewed` | BR-009–BR-011, Lộc 30/11/2026 | Chủ toạ hoặc Thư ký / `Meeting` (mỗi cuộc họp một dự thảo) | `meetingId`, `summaryId`, `role` (`Chair`/`Secretary`), `model`, `generatedAt`, `editedAt`, `contentSha256` (băm của văn bản được duyệt, không chép nội dung vào nhật ký), `confirmed` (luôn `true`). Ghi cùng giao dịch với dấu đã duyệt. Tên trên màn: *Duyệt dự thảo AI* |
| `document.downloaded` | BR-010, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md) (SCRUM-282) | Thành viên nội bộ / `MeetingDocument` | `meetingId`, `fileName`, `sensitivity` (`Internal`); chỉ cuộc họp Nội bộ, ghi trước khi trả tệp |
| `recording.played` | BR-010, BR-011 (SCRUM-290) | Người nghe / `Recording` | `meetingId`, `fileName`, `sensitivity` (`Secret`); chỉ cuộc họp Mật, ghi lúc cấp link nghe, không ghi lại khi cùng người đã có dòng cho bản ghi đó trong thời hạn link (`Recordings:PlaybackUrlMinutes`; các yêu cầu đúng cùng lúc có thể ghi thừa dòng, không bao giờ thiếu); không ghi được thì không cấp link. Tên trên màn: *Nghe bản ghi cuộc họp Mật* |
| `minutes.downloaded` | BR-010, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md) (SCRUM-282) | Người tải / `MeetingMinutes` | `meetingId`, `sensitivity` (`Internal`), `format` (`docx` hoặc `pdf`); chỉ cuộc họp Nội bộ, ghi trước khi trả tệp |

Ghi từ trước SCRUM-16 và cũng hiện trong màn nhật ký (`AuditEventCatalog`):

| Mã | Tên trên màn | Người thực hiện / đối tượng | `details` |
|---|---|---|---|
| `call.guest_admitted` | Khách vào phòng họp | Khách / `GuestSession` (SCRUM-59, UC-43 bước 5) | `meetingId`, `invitationId`, `displayName`, `recordingNoticeAcknowledged` (luôn `true`); IP của request ở cột riêng |

Ghi bởi việc dọn dữ liệu định kỳ ([ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md)):

| Mã | Tên trên màn | Người thực hiện / đối tượng | `details` |
|---|---|---|---|
| `recording.orphan_files_deleted` | Hệ thống xoá tệp âm thanh không còn bản ghi | Hệ thống / `RecordingStorage`, không có `objectId` | `files`, `bytes`, `graceHours`, `cutoff`; một dòng cho mỗi lần chạy có xoá |
| `vote.draft_deleted_on_meeting_cancel` | Xoá biểu quyết nháp khi huỷ họp | Hệ thống / `VotingSession` | `meetingId`, `cancelledById` (`null` khi tự huỷ), `reason = "meeting_cancelled"` và nội dung nháp như `vote.draft_deleted_on_meeting_end` |
| `recording.erased` (đã có) | Xoá âm thanh bản ghi | Người xoá bản ghi nguồn, hoặc hệ thống / `Recording` tổng hợp | `reason` thêm hai giá trị: `source_erased`, `source_removed_after_window` |
| `notification.purged` | Hệ thống xoá thông báo cũ | Hệ thống / `Notification`, không có `objectId` | `rows`, `readCutoff` (đã đọc, tạo trước mốc này), `cutoff` (mọi thông báo tạo trước mốc này) |
| `guest.codes_purged` | Hệ thống xoá mã xác minh Khách hết hạn | Hệ thống / `GuestVerificationChallenge`, không có `objectId` | `rows`, `cutoff` (hết hạn trước mốc này) |
| `email.bodies_cleared` | Hệ thống xoá nội dung email cũ | Hệ thống / `EmailMessage`, không có `objectId` | `rows`, `cutoff` (tạo trước mốc này) |
| `speech_clip.expired_erased` | Hệ thống xoá câu nói quá hạn lưu | Hệ thống / `SpeechClip`, không có `objectId` | `rows`, `files` (tệp âm thanh), `retentionDays`, `cutoff`; job `RecordingRetentionWorker` (BR-110) |
| `document.orphan_files_purged` | Hệ thống xoá tệp tài liệu không còn dùng | Hệ thống / `StoredFile`, không có `objectId` | `files`, `bytes`, `cutoff`; job `OrphanFilePurgeWorker` (BR-077), dòng `stored_files` vẫn giữ |

**Mọi job dọn dữ liệu đều để lại dấu vết** (PO 19/11/2026): mỗi lần chạy, mỗi loại dữ liệu **một** dòng tóm tắt, chỉ khi
lần đó thật sự xoá được gì — lần chạy không xoá gì không ghi, để nhật ký không đầy dòng rỗng mỗi giờ. Người thực hiện là
Hệ thống (`actor_id = null`), số lượng và mốc thời gian nằm trong `details`. Trên ô lọc, các mã này cùng nhóm
**Hệ thống dọn dữ liệu**. Các job khác đã có dấu vết riêng: bản ghi hết hạn (`recording.erased`, `reason = "retention"`,
mỗi bản một dòng), tự huỷ / tự kết thúc cuộc họp (`meeting.auto_cancelled`, `meeting.auto_ended`), lưu lượt ghi bị bỏ
quên (`recording.take_saved`), xoá bản tổng hợp (`recording.erased`). Job đối soát phòng họp (`CallRoomJanitor`, 30 giây
một lần) và việc trộn lại bản tổng hợp không xoá dữ liệu nghiệp vụ nên không ghi.

`meeting.<thao tác>` là một trong `meeting.created`, `submitted_for_approval`, `approved`, `rejected`,
`returned_to_draft`, `published`, `organizer_transferred`, `rescheduled`, `started`, `ended`, `cancelled`,
`auto_cancelled`, `status_changed`. Dòng này do `TrustCabinetDbContext` tự thêm cho **mỗi** dòng
`meeting_status_history` mới, trong cùng lần lưu, nên mọi chỗ chuyển trạng thái (kể cả job tự huỷ) đều được ghi và một
lần chuyển lưu hỏng thì không còn dòng nào. Dữ liệu `meeting_status_history` cũ không được chuyển sang.

Không bao giờ ghi mật khẩu, Google ID token, refresh token hay mã OTP. Email không khớp tài khoản nào thì không ghi
(có thể là mật khẩu gõ nhầm vào ô email) — đổi lại nhánh "sai mật khẩu" chậm hơn nhánh "email lạ" vài mili giây vì có
thêm một lần ghi; đã chấp nhận ngày 10/11/2026.

## Chỗ lệch khỏi đặc tả — đã đưa vào Report 3 ngày 10/11/2026

BR-009–BR-011, BR-022, BR-023 trong Report 3 đã sửa theo hai dòng dưới (UC-13, UC-14 thêm vào *Applies to* của BR-022, BR-023), kèm một dòng
Change Log. Chú thích `AuditLogEntry.ActorId` trong code đã sửa theo D8.

| # | Đặc tả | Code | Lý do |
|---|---|---|---|
| D8 | `AuditLogEntry.ActorId`: "null cho lần đăng nhập thất bại" | `auth.sign_in_failed` ghi người thực hiện là tài khoản bị thử | Không có người thực hiện thì dòng hiện là "Hệ thống" (sai UC-12); lọc theo một tài khoản thấy được cả các lần bị thử sai |
| D9 | BR-022, BR-023: "mỗi lần đổi trạng thái" | Ghi cả dòng lịch sử không đổi trạng thái: tạo cuộc họp, đổi lịch, chuyển người tổ chức | Cùng nằm trong `meeting_status_history`; Quản trị không mở được cuộc họp để xem lịch sử đó |

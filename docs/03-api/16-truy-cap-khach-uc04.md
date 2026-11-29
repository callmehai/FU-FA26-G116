# UC-04 — Truy cập cuộc họp qua lời mời Khách (SCRUM-116)

Contract Backend cho Khách ngoài hệ thống: mở link mời → nhận OTP ở email được mời → xác minh → khai
hồ sơ tự khai → dùng token Khách gọi các API của đúng cuộc họp được mời. Không tạo dòng `users` hay
`meeting_participants`; Khách luôn gắn với một dòng `meeting_guest_invitations` (SCRUM-20).

Đặc tả nguồn: UC-04, [sequence](../06-sequencediagram/auth/UC04_AccessMeetingViaGuestInvitation.txt),
BR-052–BR-054, BR-044, BR-055, [ADR-0016](../05-decisions/0016-khach-tham-gia-nhu-thanh-vien.md).
Adapter tích hợp: [Agenda](08-agenda-contract-tich-hop-guest-uc04.md),
[Thành phần tham dự](09-thanh-phan-tham-du-guest-uc04.md).

## 1. Các điểm đã chốt (SCRUM-117, 30/10/2026)

| Điểm | Giá trị | Cấu hình (`GuestAccess:*`) |
|---|---|---|
| Hiệu lực mã OTP | 15 phút kể từ lúc tạo | `CodeLifetimeMinutes` = 15 |
| Nhập sai tối đa | 5 lần cho một mã; lần sai thứ 5 vô hiệu mã | `MaxFailedAttempts` = 5 |
| Gửi lại mã | cách lần gửi trước tối thiểu 1 phút | `ResendIntervalSeconds` = 60 |
| Số mã tối đa | 20 mã đã gửi được cho một lời mời trong 24 giờ bất kỳ (cửa sổ trượt, chốt 31/10/2026 khi review PR #203; BA bổ sung vào UC-04, BR-053, BR-054) | `MaxCodesPerDay` = 20 |
| Hiệu lực phiên Khách (BR-053, BR-054) | 12 giờ kể từ lúc xác minh; token hết hạn cùng lúc, không có refresh | `SessionLifetimeHours` = 12 |
| Khách sau khi cuộc họp kết thúc | mất mọi quyền đọc (Agenda, thành phần, tài liệu, realtime…) khi cuộc họp `Ended` — PO chốt 30/10/2026 (Jira SCRUM-116) | — |

Phiên Khách còn hiệu lực khi **tất cả** đúng: phiên chưa hết hạn, chưa bị thu hồi (đăng xuất); lời mời
chưa bị thu hồi; cuộc họp đang `Published` hoặc `InProgress`. Agenda, Thành phần tham dự và realtime
còn đòi Khách đã khai tên hiển thị (bước 5 của UC-04). Mỗi request đọc lại trạng thái từ database,
không tin quyền nằm trong JWT.

"Lời mời hết hạn" (EX-1) = cuộc họp không còn `Published`/`InProgress`: lời mời không có cột hạn riêng.

## 2. Link mời

Thư mời Khách (SCRUM-20) chứa link:

```
{Email:ApplicationBaseUrl}/guest/{invitationId}#token={linkToken}
```

- `linkToken` là HMAC-SHA256 của `invitationId` bằng khoá suy ra từ `Authentication:SigningKey`, mã
  hoá base64url. Không lưu trong database, không đổi khi dispatch retry; thu hồi lời mời là đủ để link
  chết (mời lại sinh `invitationId` mới).
- Đổi `Authentication:SigningKey` thì mọi link mời đã gửi đều chết (cùng mọi token Khách và nội bộ): Thư ký
  phải mời lại từng Khách. Xem [deploy/README.md](../../deploy/README.md).
- Token nằm sau `#` nên không tới server, log hay `Referer`. FE đọc fragment rồi gửi trong body.
- Đoán `invitationId` không đủ: mọi endpoint ẩn danh dưới đây đều đòi `linkToken` đúng.

## 3. Endpoint ẩn danh (chưa có token Khách)

Cả ba nhận body JSON `{ "token": "<linkToken>" }` (verify thêm `code`). `invitationId` sai, token sai,
lời mời bị thu hồi, cuộc họp không `Published`/`InProgress` đều trả cùng một câu `404/MSG371` (EX-1),
không cho biết lý do cụ thể.

### 3.1 `POST /api/guest-access/invitations/{invitationId}` — mở lời mời

Chỉ đọc. FE gọi khi mở link để hiện tên cuộc họp và email bị che (màn 1.3).

```json
200 {
  "invitationId": "…",
  "meeting": { "id": "…", "title": "…", "status": "Published", "plannedStartTime": "…", "plannedEndTime": "…" },
  "maskedEmail": "ng***@example.com"
}
```

| HTTP | Tình huống |
|---|---|
| 200 | Như trên |
| 404 `MSG371` | EX-1 |
| 503 `MSG374` | Không đọc được lời mời (lỗi database, EX-3) |

### 3.2 `POST /api/guest-access/invitations/{invitationId}/code` — gửi / gửi lại mã

Tạo mã 6 chữ số, gửi ngay tới **email được mời** (BR-053, BR-054), không qua hàng đợi email và không lưu mã
thô (chỉ lưu HMAC). Mã mới vô hiệu mã cũ. Hai request đồng thời được xếp hàng bằng khoá dòng lời mời,
nên chỉ một mã được tạo. Mỗi lời mời gửi được tối đa 20 mã trong 24 giờ bất kỳ; mã gửi lỗi đã bị xoá nên
không tính. Khoảng chờ 1 phút được xét trước giới hạn này.

| HTTP | Body |
|---|---|
| 200 | `{ "code": "MSG375", "message", "expiresInSeconds": 900, "resendAfterSeconds": 60 }` |
| 429 | `{ "code": "MSG373", "message", "retryAfterSeconds": n }` + header `Retry-After` — FE đếm ngược theo `retryAfterSeconds`, không tự tính |
| 429 | `{ "code": "MSG379", "message", "retryAfterSeconds": n }` + header `Retry-After` — đã gửi đủ 20 mã trong 24 giờ; `n` là số giây tới khi mã cũ nhất ra khỏi cửa sổ |
| 404 | `MSG371` |
| 503 | `MSG374` — không lưu được mã hoặc không gửi được email (EX-3). Mã chưa gửi được bị xoá, nên bấm gửi lại được ngay |

### 3.3 `POST /api/guest-access/invitations/{invitationId}/verify` — xác minh mã

Body `{ "token": "…", "code": "123456" }`. Chỉ mã mới nhất của lời mời được xét.

| HTTP | Tình huống |
|---|---|
| 200 | `{ "accessToken", "expiresAt", "meetingId", "profileCompleted": false }` — mã bị tiêu thụ, phiên mới được tạo |
| 400 `MSG126` | Mã sai, hết hạn, đã dùng, chưa từng gửi, hoặc không phải 6 chữ số (EX-2). Mã sai (đủ 6 chữ số) làm tăng số lần sai, trừ khi đó là mã vừa bị thay bằng mã mới (Khách nhập mã cũ trước khi thư mới tới): vẫn `MSG126` nhưng không tính là lần sai. Khi còn mã đang hiệu lực, body có thêm `remainingAttempts` (số lần còn được thử sau lần này; lần sai cuối cùng khoá mã bằng `MSG372`): `{ "code": "MSG126", "message", "remainingAttempts": 3 }`; mã hết hạn, đã dùng hoặc chưa từng gửi thì không có trường này |
| 400 `MSG372` | Mã đã bị khoá vì sai đủ 5 lần: lần sai thứ 5 và mọi lần nhập sau đó, kể cả mã đúng hay chuỗi không phải 6 chữ số. Phải gửi mã mới |
| 404 `MSG371` | EX-1, kể cả khi lời mời bị thu hồi giữa lúc gửi mã và xác minh |
| 503 `MSG374` | Không lưu được kết quả xác minh (EX-3); không có phiên nào được tạo |

Tiêu thụ mã chạy trong transaction có khoá dòng lời mời: hai request cùng mã đúng thì chỉ một nhận
token, request kia nhận `MSG126`. Cùng transaction đó ghi một dòng `audit_log` `guest.verified` (BR-009–BR-011,
`object_type = GuestSession`, `object_id` = phiên mới, `details`: `meetingId`, `guestInvitationId`, không có
`actor_id`), xem [nhật ký kiểm toán](21-nhat-ky-kiem-toan.md#nhận-diện-khách).

## 4. Endpoint của phiên Khách

Gửi `Authorization: Bearer <accessToken>`. Token nội bộ gọi các endpoint này nhận `403`; thiếu hoặc
hết hạn token nhận `401`.

### 4.1 `GET /api/guest-access/session` — phiên hiện tại (ALT-1)

FE còn token thì gọi endpoint này trước: `200` thì vào thẳng cuộc họp, không gửi mã mới.

```json
200 {
  "sessionId": "…", "expiresAt": "…",
  "meeting": { "id": "…", "title": "…", "status": "InProgress", "plannedStartTime": "…", "plannedEndTime": "…" },
  "email": "nguoi.duoc.moi@example.com", "invitedName": "Tên Thư ký đã nhập",
  "displayName": null, "jobTitle": null, "profileCompleted": false, "canDownload": true
}
```

`canDownload` là `false` khi cuộc họp Mật (tải về bị từ chối bằng `MSG159`) hoặc Nội bộ (`MSG485`, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md)): FE ẩn nút
"Tải về" thay vì để Khách bấm rồi mới bị từ chối. Độ mật không được gửi; server vẫn kiểm lại ở endpoint tải về.

`404/MSG378` khi phiên hết hạn, đã đăng xuất, lời mời bị thu hồi hoặc cuộc họp không còn
`Published`/`InProgress` — FE xoá token và hiện màn kết thúc / mở lại link.

### 4.2 `PUT /api/guest-access/session/profile` — hồ sơ tự khai (UC-04)

Body `{ "displayName": "…", "jobTitle": "…" }`. `displayName` bắt buộc, cắt khoảng trắng hai đầu, tối
đa 200 ký tự; `jobTitle` tuỳ chọn, tối đa 200 ký tự, rỗng thành `null`. Cả hai không được chứa ký tự điều
khiển hay định dạng (NUL, xuống dòng, U+202E…), cùng luật với tên tài liệu. Lưu vào
`meeting_guest_invitations.self_declared_display_name` / `self_declared_job_title`, **không** ghi đè
`invited_name` hay `email`. Tên chỉ khai **một lần** cho lời mời (dùng chung cho mọi phiên; PO 01/11/2026, SCRUM-116):
đã khai rồi thì gửi lại đúng giá trị cũ trả `200` như lần đầu (bấm lặp), còn khác đi thì `409/MSG381`.

| HTTP | Body |
|---|---|
| 200 | `{ "code": "MSG376", "message", "session": { …như 4.1 } }` |
| 400 | `{ "code": "MSG377", "message", "errors": { "displayName": [...], "jobTitle": [...] } }` |
| 404 | `MSG378` |
| 409 | `MSG381` — lời mời đã có tên tự khai; FE đọc lại phiên và vào thẳng cuộc họp |
| 503 | `MSG374` |

### 4.3 `DELETE /api/guest-access/session` — đăng xuất Khách

Thu hồi đúng phiên của token (`revoked_at`). `204`, gọi lặp vẫn `204`. Các phiên khác của cùng lời mời
không bị ảnh hưởng. Token đã thu hồi vẫn hợp lệ về chữ ký tới khi hết hạn nhưng mọi API đều từ chối.

## 5. Token Khách

JWT ký cùng khoá, issuer, audience với token nội bộ:

| Claim | Giá trị |
|---|---|
| `sub` | `guest:{sessionId}` — không parse được thành Guid nên mọi endpoint nội bộ (`RequireActiveUser`, `RequireCapability`, `/api/auth/me`, hub thông báo) đều từ chối |
| `guest_meeting`, `guest_invitation`, `guest_session` | ba Guid của `MeetingGuestSession` |
| `jti` | Guid v7 mới cho mỗi token |
| `exp` | đúng `expires_at` của phiên (≤ 12 giờ) |

Không có claim `cap`, `email`, `name`. `IMeetingGuestIdentityResolver` (Web) chỉ đọc các claim này
từ principal đã xác thực; principal có `sub` là Guid mà lại mang claim Khách bị coi là Khách lỗi (ba
Guid rỗng) và bị từ chối. Hub `/hubs/meetings` nhận token qua `access_token` như người nội bộ và đóng
kết nối khi token hết hạn.

Khách dùng token này cho: `GET /api/meetings/{id}/agenda`, các GET của thành phần tham dự
(`/participant-context`, `/participants`, `/invitation-response`), `PUT /invitation-response` (UC-31),
`GET /attendance`, hub `/hubs/meetings`, phòng họp trực tuyến `GET /call`, `POST /call/join` (SCRUM-59,
[contract](09-phong-hop-truc-tuyen.md#khách-scrum-59)), và micro của chính Khách trong phòng: gửi, đọc, nghe lại và
xoá câu của mình ở `…/speech-clips` (SCRUM-129, [contract](12-ban-ghi-cuoc-hop.md#khách-scrum-129-adr-0051)), `…/speaking-requests`
(xem hàng đợi; giơ/hạ tay, bắt đầu/kết thúc lượt của mình khi ở trong phòng, [contract](20-dang-ky-phat-bieu.md)) và góp ý tài liệu `…/documents/{id}/comments` (đọc và gửi,
[contract](11-tai-lieu-cuoc-hop.md#khách-góp-ý)). Tài liệu và biểu quyết của Khách: xem §9. Mọi endpoint khác trả `403` (endpoint cố định) hoặc `404`
(tài nguyên cụ thể) như người không có quyền.

## 6. Lưu trữ

| Bảng | Cột chính | Ghi chú |
|---|---|---|
| `guest_verification_challenges` | `invitation_id`, `code_hash`, `expires_at`, `failed_attempts`, `consumed_at` | HMAC-SHA256 của mã, không lưu mã thô. Xoá theo lời mời; mã tạo quá 24 giờ (đã hết hạn, ngoài cửa sổ giới hạn 20 mã) bị xoá ở lần gửi mã kế tiếp của lời mời đó, và job `DataRetentionWorker` xoá mọi mã hết hạn quá `Retention:GuestChallengeDays` ngày (mặc định 1) dù lời mời không gửi mã nữa ([ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md)). Phiên Khách giữ lại làm bằng chứng |
| `guest_sessions` | `invitation_id`, `expires_at`, `revoked_at` | Một dòng mỗi lần xác minh thành công; `id` là `SessionId` ổn định khi reconnect. Giữ lại sau khi hết hạn: đây là bằng chứng Khách đã xác minh email (không chứa dữ liệu cá nhân ngoài id và thời điểm) |
| `meeting_guest_invitations` | thêm `self_declared_display_name`, `self_declared_job_title` | Nullable; tách khỏi `invited_name`/`email` |
| `audit_log` | `action = guest.verified`, `object_type = GuestSession` | Một dòng mỗi lần xác minh thành công (§3.3, BR-009–BR-011); vào phòng họp ghi thêm `call.guest_admitted` ([phòng họp](09-phong-hop-truc-tuyen.md#khách-scrum-59)) |

Không ghi mã OTP, link token hay access token vào log, audit hay `email_messages`. Link mời nằm trong
`email_messages` của thư mời như mọi link khác (quyền đọc bảng giới hạn như outbox hiện có).

## 7. Mã thông báo

| Mã | HTTP | Tình huống | Thông báo |
|---|---|---|---|
| `MSG126` | 400 | EX-2: mã sai, hết hạn, đã dùng | Không xác minh được lời mời. Vui lòng kiểm tra mã và thử lại. |
| `MSG371` | 404 | EX-1: lời mời không tồn tại, sai token, bị thu hồi hoặc cuộc họp không còn mở | Lời mời không còn hiệu lực. Vui lòng liên hệ Thư ký cuộc họp. |
| `MSG372` | 400 | Mã bị khoá sau 5 lần sai | Bạn đã nhập sai quá số lần cho phép. Vui lòng gửi lại mã mới. |
| `MSG373` | 429 | Gửi lại mã trong vòng 1 phút | Vui lòng chờ trước khi gửi lại mã. |
| `MSG374` | 503 | EX-3: không lưu/đọc được dữ liệu hoặc không gửi được email | Không thể xác minh lúc này. Vui lòng thử lại sau. |
| `MSG375` | 200 | Đã gửi mã | Đã gửi mã xác minh tới email được mời. |
| `MSG376` | 200 | Lưu hồ sơ tự khai | Đã lưu thông tin hiển thị. |
| `MSG377` | 400 | Hồ sơ tự khai không hợp lệ | Thông tin hiển thị không hợp lệ. |
| `MSG378` | 404 | Phiên Khách không còn hiệu lực | Phiên truy cập đã kết thúc. Vui lòng mở lại liên kết trong email. |
| `MSG379` | 429 | Đã gửi đủ 20 mã cho lời mời trong 24 giờ | Bạn đã yêu cầu quá số mã cho phép trong 24 giờ. Vui lòng thử lại sau hoặc liên hệ Thư ký cuộc họp. |
| `MSG381` | 409 | Đổi tên tự khai sau khi đã khai | Tên hiển thị đã được khai cho lời mời này và không thể đổi. |

## 8. Màn hình FE (SCRUM-121, SCRUM-123)

- Link mời mở `/guest/{invitationId}#token=…` (màn 1.3), ngoài phiên nội bộ và sidebar (BR-052). FE đọc `token` trong
  fragment rồi xoá khỏi thanh địa chỉ. Mở màn là gửi mã (`…/code`); `429/MSG373` lúc mở trang nghĩa là đã có mã gửi
  chưa tới 1 phút (có thể đã dùng): FE nói cả hai khả năng và đếm ngược "Gửi lại mã" theo `retryAfterSeconds`.
- Token Khách và link token lưu trong `localStorage` (`trustcabinet.guest`, theo `invitationId`), tách khỏi phiên nội bộ.
  Còn phiên thì mở lại link vào thẳng cuộc họp (ALT-1). Khi trang Khách đang mở, mọi request và hub của tab dùng token
  Khách, không dùng phiên nội bộ dù trình duyệt đang đăng nhập.
- Sau xác minh: form tên hiển thị / chức vụ (bước 5), rồi trang cuộc họp `/guest/{invitationId}` với các tab Nội dung,
  Tài liệu, Biểu quyết, Thành phần tham dự và câu hỏi "Bạn có tham dự cuộc họp này?" (UC-31). Tài liệu mở ở
  `/guest/{invitationId}/documents/{meetingDocumentId}`, có bảng Góp ý như thành viên (từ 02/11/2026, xem
  [Khách góp ý](11-tai-lieu-cuoc-hop.md#khách-góp-ý)); tab Tài liệu có nhóm Biểu quyết với "Đã đọc"/"Chưa đọc" của
  chính Khách. Cuộc họp Mật hoặc Nội bộ (`canDownload = false`)
  không có nút "Tải về". Tab Thành phần tham dự không hiện email: BE trả `email = null` cho mọi dòng trừ dòng của
  chính Khách, và tìm kiếm của Khách không so email (PO 01/11/2026).
- Mã sai (`MSG126`): 6 ô được xoá, con trỏ về ô 1; khi `remainingAttempts` ≤ 2 (từ lần sai thứ 3) câu lỗi ghi thêm
  "Còn N lần thử.". Form tên ghi "Tên hiển thị sẽ không thể thay đổi sau bước này." (tên khai một lần, `MSG381`).
- "Thoát" gặp `401`/`404` (phiên đã hết) vẫn xoá token và về màn đã thoát. Các tab khác của cùng trình duyệt dùng chung
  `localStorage`: lần kiểm lại phiên kế tiếp thấy token đã bị xoá thì cũng hiện màn đã thoát, không tự gửi mã mới; token
  chỉ hết hạn (còn trong `localStorage`) thì về màn nhập mã kèm `MSG378`. Thoát ghi cờ `signedOut` vào
  `localStorage` (xác minh lần sau xoá cờ): chỉ khi có cờ tab kia mới hiện màn đã thoát; mất token mà không có cờ (tab
  khác vừa thấy cuộc họp kết thúc) thì mở lại lời mời, ra màn kết thúc hoặc màn nhập mã.
- Phòng họp trực tuyến của Khách (SCRUM-127): `/guest/{invitationId}/room`, xem
  [09-phong-hop-truc-tuyen.md](09-phong-hop-truc-tuyen.md#hợp-đồng-tích-hợp-fe).
- Trang kiểm lại `GET /session` mỗi 20 giây, khi tab được focus và sau mọi `404` của panel. `404` thì bỏ toàn bộ dữ liệu
  cuộc họp khỏi màn hình rồi mở lại lời mời: còn mở được thì xin mã mới (kèm `MSG378`), không thì hiện "Cuộc họp đã kết
  thúc hoặc lời mời đã bị thu hồi" (BE không cho biết lý do cụ thể, EX-1) và quên link token. Trình duyệt chưa từng có
  phiên mà mở link đã hết hiệu lực chỉ thấy "Không mở được lời mời".
- Kết quả kiểm thử: [16-truy-cap-khach-uc04-ket-qua-kiem-thu.md](16-truy-cap-khach-uc04-ket-qua-kiem-thu.md).

## 9. Ngoài phạm vi

- Thư ký thu hồi từng phiên riêng lẻ của Khách: chưa có màn hình; thu hồi lời mời đã cắt mọi phiên.
- Góp ý cho Khách: đã mở 02/11/2026 trên cùng phiên này ([contract tài liệu](11-tai-lieu-cuoc-hop.md#khách-góp-ý)).
  Phòng họp trực tuyến cho Khách: SCRUM-59
  ([contract phòng họp](09-phong-hop-truc-tuyen.md#khách-scrum-59)). Đọc và tải tài liệu cuộc họp
  đã mở cho Khách ở SCRUM-123 ([contract tài liệu](11-tai-lieu-cuoc-hop.md#khách-đọc-tài-liệu-scrum-123)); biểu quyết
  của Khách theo [contract biểu quyết](15-bieu-quyet.md).

# 03 · Xác thực — đăng nhập và đăng xuất

Hiện thực **UC-01, UC-02, UC-03 (SCRUM-11)**: đăng nhập bằng email + mật khẩu, đăng nhập bằng
Google, và đăng xuất. Chỉ hai phương thức đăng nhập này, không dựng IdP riêng — xem
[ADR-0004](../05-decisions/0004-mot-to-chuc-khong-co-don-vi.md).

Sequence diagram gốc chia bốn participant: `Login Page` → `:Auth Controller` →
`:Authentication Service` → `:User Repository` → `Database`. Code đi theo đúng bốn lớp đó:

| Participant trong diagram | Code |
|---|---|
| `:Auth Controller` | [`backend/TrustCabinet.Web/Endpoints/AuthEndpoints.cs`](../../backend/TrustCabinet.Web/Endpoints/AuthEndpoints.cs) |
| `:Authentication Service` | [`backend/TrustCabinet.Application/Authentication/AuthenticationService.cs`](../../backend/TrustCabinet.Application/Authentication/AuthenticationService.cs) |
| `:User Repository` | [`backend/TrustCabinet.Infrastructure/Authentication/UserRepository.cs`](../../backend/TrustCabinet.Infrastructure/Authentication/UserRepository.cs) |
| `:Google` (UC-02) | [`backend/TrustCabinet.Infrastructure/Authentication/GoogleTokenVerifier.cs`](../../backend/TrustCabinet.Infrastructure/Authentication/GoogleTokenVerifier.cs) |
| `Database` | bảng `users` và `role_capabilities` |

### Thay đổi database

Migration `AddGoogleSignIn` (bắt buộc cho UC-02, vì `password_hash` trước đó là `NOT NULL` nên tài
khoản chỉ đăng nhập bằng Google không lưu được):

- `users.password_hash` → **nullable**
- thêm `users.google_subject_id`, unique có filter `IS NOT NULL`
- check constraint `ck_users_has_a_way_to_sign_in`: `password_hash IS NOT NULL OR google_subject_id
  IS NOT NULL`

Check constraint đặt ở database chứ không chỉ trong application: migration, seed và console của DBA
đều ghi vào bảng này, nên một dòng không có cách nào đăng nhập là dòng không nên tồn tại. Unique có
filter để nhiều tài khoản chỉ dùng mật khẩu (`google_subject_id` null) vẫn hợp lệ, nhưng một Google
identity không thể liên kết vào hai tài khoản.

**`Down` cố tình từ chối chạy** khi còn tài khoản chỉ đăng nhập bằng Google. Rollback sẽ xoá cột
`google_subject_id` và đặt `password_hash = ''` (giá trị này thoả `NOT NULL`, nên rollback *thành
công* trong khi phá credential): kết quả là tài khoản không ai đăng nhập được nữa và liên kết Google
đã mất, không cứu lại được. Nên nó `RAISE EXCEPTION` kèm số tài khoản bị ảnh hưởng, buộc người
rollback tự quyết định trước — cấp mật khẩu cho họ, hoặc xoá hẳn dòng đó.

## Endpoint

| Method | Path | Quyền | Việc |
|---|---|---|---|
| POST | `/api/auth/login` | không cần | Đăng nhập bằng mật khẩu, cấp AT + RT |
| POST | `/api/auth/google` | không cần | Đăng nhập bằng Google, cấp AT + RT |
| POST | `/api/auth/refresh` | không cần (RT là thứ chứng minh) | Đổi RT cũ lấy cặp mới |
| POST | `/api/auth/logout` | không cần | Huỷ RT ở phía server |
| GET | `/api/auth/me` | Bearer AT | Thông tin người đang đăng nhập |

### Refresh token nằm trong cookie `tc_refresh_token`

`/login`, `/google` và `/refresh` khi thành công đều đặt RT vào cookie:

```
Set-Cookie: tc_refresh_token=8Kx2v…; max-age=604800; path=/api/auth; secure; samesite=strict; httponly
```

| Thuộc tính | Vì sao |
|---|---|
| `HttpOnly` | JavaScript không đọc được, nên lỗi XSS trên trang không lấy được RT |
| `Secure` | Chỉ gửi qua HTTPS. Trình duyệt coi `http://localhost` là ngữ cảnh an toàn nên dev vẫn chạy — nhưng HTTP ở địa chỉ khác (IP LAN khi chạy `vite --host`, staging không TLS) thì cookie bị bỏ: đăng nhập được, F5 là mất phiên |
| `SameSite=Strict` | Trang khác không gọi `/api/auth/refresh` bằng cookie của người dùng được |
| `Path=/api/auth` | Cookie chỉ đi kèm request tới `/api/auth/*`, không bám theo mọi request API |
| `Max-Age` | Bằng tuổi RT (`RefreshTokenDays`, mặc định 7 ngày = `604800` giây) |

Không dùng tiền tố `__Host-` vì tiền tố đó bắt buộc `Path=/`, tức gửi RT kèm mọi request.

RT **chỉ** nằm trong cookie: response body không có `refreshToken`, và `/refresh`, `/logout` chỉ đọc
cookie — gửi RT trong body bị bỏ qua. Không có đường lùi qua body là cố ý: RT mà JavaScript gửi
được là RT mà JavaScript giữ được, đúng thứ cookie `HttpOnly` sinh ra để ngăn. `/refresh` không có
cookie thì trả `401 MSG01`, y như RT hết hạn.

`MSG01` của `/refresh` mang câu **`Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.`** chứ không
phải "Email hoặc mật khẩu không đúng." — refresh không gửi email hay mật khẩu nào để mà sai. Mã
vẫn là `MSG01`, nên FE (khớp theo `code`) không phải sửa gì. Tài khoản bị vô hiệu hoá giữa phiên
thì `/refresh` trả `MSG02`, cùng mã với `/login` và `/google`.

Chuyển sang cookie theo comment của SCRUM-11, gộp cả ba bước (backend đặt cookie, FE bỏ
`localStorage`, backend bỏ RT khỏi body) vào một PR. Phiên đăng nhập từ trước PR này chỉ có RT
trong `localStorage`, không có cookie, nên người dùng phải đăng nhập lại **một lần**; FE tự xoá key
cũ.

## UC-01 · Đăng nhập bằng email và mật khẩu

Sequence diagram: [UC01_SignIn.png](../06-sequencediagram/auth/UC01_SignIn.png).

### `POST /api/auth/login`

```json
{ "email": "thuky@trustcabinet.local", "password": "…" }
```

`200 OK`, kèm `Set-Cookie: tc_refresh_token=…` (xem trên):

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs…",
  "accessTokenExpiresAt": "2026-09-21T10:15:00+00:00",
  "user": {
    "id": "01999f2e-…",
    "email": "thuky@trustcabinet.local",
    "fullName": "Nguyễn Thư Ký",
    "roleId": "01a0ce78-7203-7c7f-8326-7a0baebf4c22",
    "roleName": "Thư ký",
    "capabilities": ["MeetingCreator", "MeetingApprover"]
  }
}
```

Vai trò trả về bằng `roleId` + `roleName` (tên hiện tại trong bảng `roles`), không còn chuỗi enum
`"role": "Secretary"` — đổi từ `SCRUM-63`, xem [04-quan-ly-vai-tro.md](04-quan-ly-vai-tro.md). Shape
này dùng chung cho `/login`, `/google`, `/refresh` và `/me`.

Các nhánh lỗi đều trả `401` kèm mã thông báo trong [danh mục mã](00-danh-muc-ma-thong-bao.md). FE khớp theo `code`, không khớp theo
`message` — đổi chữ trong `message` không được làm FE vỡ. FE kiểm tra từng ô dưới mỗi ô nhập trước khi gọi API (email trống, sai định dạng email, mật khẩu trống — PR #399), focus ô sai đầu tiên; backend vẫn giữ `MSG01` chung chung cho mọi lỗi email/mật khẩu.

| `code` | Khi nào | `message` |
|---|---|---|
| `MSG01` | Email không tồn tại, **hoặc** sai mật khẩu, **hoặc** bỏ trống / chỉ gồm khoảng trắng, **hoặc** mật khẩu dài quá 128 ký tự | `Email hoặc mật khẩu không đúng.` |
| `MSG02` | Tài khoản đã bị vô hiệu hoá (`users.is_active = false`) | `Tài khoản không khả dụng. Vui lòng liên hệ quản trị viên.` |
| `MSG414` | **429**, vượt giới hạn số lần thử (SCRUM-132) — xem [Giới hạn số lần thử](#giới-hạn-số-lần-thử) | `Bạn đã thử quá nhiều lần. Vui lòng thử lại sau ít phút.` |

> **Mọi vai trò đều đăng nhập được (SCRUM-63, PO chốt 16/11/2026, note 52).** Nhánh "chưa được cấp quyền
> truy cập hệ thống" đã bỏ: vai trò không có capability nào là cấu hình hợp lệ, hoạt động y như `Member`.
> Mọi vai trò không có quyền đều đăng nhập được, token đơn giản không mang capability nào.

Vài điểm cố ý, đừng "sửa" lại:

- **`MSG01` gộp ba tình huống.** Tiêu chí nghiệm thu của SCRUM-11: lỗi chung chung, không tiết lộ
  email có tồn tại hay không. Tách ra thành "email không tồn tại" là làm hỏng yêu cầu này.
- **Kiểm mật khẩu trước, kiểm `is_active` sau.** Nếu trả `MSG02` trước khi so mật khẩu thì người
  không biết mật khẩu vẫn biết được địa chỉ đó là tài khoản thật.
- **Email không tồn tại vẫn phải băm một lần.** Băm mật khẩu chậm có chủ đích, nên bỏ qua bước này
  khi không tìm thấy user sẽ làm nhánh "không có tài khoản" trả lời nhanh hơn nhánh "sai mật
  khẩu" — chênh lệch thời gian đó đủ để dò ra email nào đã đăng ký. Xem `DummyHash`.
- **Vai trò không có capability nào vẫn đăng nhập được** — `Member`, hay một vai trò tự tạo chưa
  gán quyền. Dự họp, đọc tài liệu và biểu quyết không việc nào cần capability (xem
  `ReferenceData.RoleCapabilities`).

## UC-02 · Đăng nhập bằng Google

Sequence diagram: [UC02_SignInWithGoogle.png](../06-sequencediagram/auth/UC02_SignInWithGoogle.png).

Chia việc giữa FE và BE đúng như diagram: `LoginPage` mở Google và tự xử lý nhánh ngoài (Google
lỗi hoặc người dùng huỷ), **xong rồi** mới gọi `AuthController`. Nghĩa là nhánh ngoài không bao giờ
đến backend — không có ID token nào để gửi lên, nên `MSG03` của nhánh đó do FE tự hiển thị.

### `POST /api/auth/google`

```json
{ "idToken": "eyJhbGciOiJSUzI1NiIsImtpZCI6..." }
```

`200 OK` trả về **đúng shape** của `/api/auth/login` — client không cần biết phiên được tạo bằng
cách nào, chỉ cần biết đã có phiên.

> **Chú ý mã thông báo:** mã được đánh số chung toàn dự án, không đánh lại theo từng use case (xem
> [danh mục mã](00-danh-muc-ma-thong-bao.md)). Tài khoản bị vô hiệu hoá là `MSG02` ở cả UC-01 lẫn
> UC-02. `MSG04` ("Không xác minh được tài khoản Google") có trong đặc tả nhưng backend chưa trả riêng:
> verifier không phân biệt được trường hợp đó với token sai, nên cả hai đều là `MSG03`. Nhánh "không
> có quyền truy cập" đã bỏ từ `SCRUM-63`. Code vẫn có **hai** enum outcome riêng (`SignInOutcome` và
> `GoogleSignInOutcome`) vì hai luồng có các nhánh khác nhau, không phải vì mã khác nhau.

| `code` | Khi nào | `message` |
|---|---|---|
| `MSG03` | ID token không verify được: thiếu, sai định dạng, hết hạn, sai audience, sai chữ ký, hoặc email chưa verified | `Đăng nhập bằng Google không thành công.` |
| `MSG05` | Google xác thực OK nhưng **chưa có tài khoản nội bộ nào liên kết** với Google identity đó, và cũng không có tài khoản nào tự liên kết được (xem dưới) | `Tài khoản Google này chưa được cấp quyền truy cập hệ thống.` |
| `MSG02` | Tài khoản bị vô hiệu hoá: đã liên kết, **hoặc** chưa liên kết nhưng email trùng email Google đã xác minh | `Tài khoản không khả dụng. Vui lòng liên hệ quản trị viên.` |

### Liên kết theo `sub`, không theo email

Tài khoản nội bộ liên kết với Google qua cột `users.google_subject_id` — chính là claim `sub` của
ID token.

Đã liên kết rồi thì **chỉ** so theo `sub`, không theo email. `sub` được Google bảo đảm ổn định và
duy nhất suốt đời tài khoản, còn địa chỉ email thì đổi được, và trên domain workspace còn có thể bị
cấp lại cho người khác. Match theo email mỗi lần nghĩa là người được cấp lại địa chỉ đó sẽ vào được
tài khoản của người cũ.

### Tự liên kết ở lần đăng nhập đầu

Email chỉ được dùng **một lần** cho mỗi tài khoản: lần đăng nhập Google đầu tiên
([ADR-0009](../05-decisions/0009-tu-lien-ket-google-lan-dau-theo-email.md)). Không tìm thấy theo
`sub` thì tìm tài khoản thoả cả ba: `email` trùng email trong token (`citext`), email đó Google đã
xác minh, `google_subject_id IS NULL` và `is_active = true`. Có thì lưu `sub` vào đó (một câu
`UPDATE ... WHERE`), ghi audit `user.google_linked`, rồi đi tiếp như bình thường.

Tài khoản trùng email nhưng **đã bị vô hiệu hoá trước khi kịp liên kết** thì không liên kết, và trả
`MSG02` (không phải `MSG05`): tài khoản có tồn tại, bảo "chưa được cấp quyền" là sai. Người gọi đã
được Google xác minh là chủ email đó, nên cho họ biết tài khoản của mình bị khoá không lộ gì. Tài
khoản trùng email nhưng đã liên kết với `sub` **khác** thì vẫn `MSG05` — người gọi không phải chủ.

Nghĩa là: admin tạo tài khoản bằng Gmail của ai (`POST /api/users`) thì người đó bấm **Tiếp tục với
Google** là vào, không cần thao tác DB. Tài khoản đã liên kết thì không bao giờ bị liên kết lại.

### Không tự tạo tài khoản

Google identity chưa ai liên kết thì trả `MSG05`, **không** tạo tài khoản mới. Cấp tài khoản là
việc của quản trị viên; cho tự đăng ký ở đây nghĩa là bất kỳ ai có Gmail đều vào được hệ thống.

Liên kết một tài khoản mà email **khác** Gmail của người dùng (ví dụ tài khoản seed
`thuky@trustcabinet.local`) thì vẫn phải làm bằng SQL:

```sql
update users set google_subject_id = '<sub từ ID token>'
where email = 'thuky@trustcabinet.local';
```

Lấy `sub` bằng cách decode ID token (jwt.io hoặc log của FE). Tài khoản seed **chưa** liên kết sẵn:
một `sub` bịa thì Google không bao giờ cấp, nên seed một giá trị giả chỉ tạo ra dòng dữ liệu gây
hiểu nhầm.

### Verify ID token

Dùng `GoogleJsonWebSignature.ValidateAsync` của `Google.Apis.Auth`, không tự viết. Verify đúng
nghĩa là phải tải certificate đang hiệu lực của Google, theo kịp việc họ rotate khoá, rồi kiểm tra
chữ ký, issuer, audience và thời hạn. Thư viện làm hết và cache certificate; bản tự viết là chỗ dự
án kết thúc với việc chấp nhận token không có chữ ký vì chỉ decode phần payload.

Bốn điểm bắt buộc:

- **`Audience` phải set.** Thiếu nó thì token chỉ cần là *một* token Google hợp lệ bất kỳ: token
  cấp cho ứng dụng khác cũng qua, và ai chạy ứng dụng đó đều đăng nhập được vào đây với tư cách
  user của họ.
- **`EmailVerified` phải true.** Email chưa verify chỉ chứng minh có người gõ vào, không phải hệ
  thống đã xác nhận.
- **`Subject` phải có.** `ValidationSettings` không có tuỳ chọn đòi `sub`, và `Payload.Subject` là
  `string` nullable, nên token thiếu claim đó vẫn đi qua verify. Phải chặn ngay tại đây: xuống dưới,
  `WHERE google_subject_id = NULL` bị EF dịch thành `IS NULL` — **khớp** mọi tài khoản chưa liên
  kết Google, tức là cấp token cho dòng đầu tiên PostgreSQL trả về. `UserRepository` chặn lần hai.
- **Mọi lỗi token phải về một kết quả.** Chỉ catch `InvalidJwtException` là chưa đủ:
  `FormatException` (segment không phải base64url, ví dụ `"a.b.c"`) lọt ra thành HTTP 500 kèm stack
  trace cho caller chưa xác thực, và làm token sai định dạng phân biệt được với token không hợp lệ.

`HttpRequestException` khi không tải được certificate của Google thì **cố tình không** catch: đó là
sự cố phía ta, không phải token xấu, trả "đăng nhập thất bại" sẽ đẩy người dùng đi kiểm tra lại mật
khẩu vốn không có vấn đề gì. Hiện thành 500; đổi sang 503 là việc nên làm, đã ghi ở phần còn nợ.

### Phần chưa test được bằng unit test

`GoogleJsonWebSignature.ValidationSettings` chỉ cho set `Audience`, `HostedDomain`, `Clock`,
`ForceGoogleCertRefresh` và hai clock tolerance — **không có cách thay signing key**. Nghĩa là
không thể tạo token trong unit test mà đi qua được bước kiểm chữ ký, nên **kiểm tra `Audience` và
`Issuer` không có test nào phủ** — muốn phủ phải có integration test với token Google thật.

Vì vậy hai luật ở tầng payload (`EmailVerified`, `Subject`) được tách ra
`GoogleTokenVerifier.IdentityFrom` — `internal`, có `InternalsVisibleTo` cho project test — để
chúng được test trực tiếp thay vì nằm trong phần không test được.

### Bật/tắt

Mặc định **tắt**, nên app vẫn khởi động được trên máy chưa cấu hình Google — `/api/auth/google` trả
`404` và đăng nhập bằng mật khẩu không bị ảnh hưởng.

`404` chứ không phải `403` hay `501`: tính năng không được cung cấp thì nên trông như một URL không
tồn tại, cùng lý lẽ với `RequireCapability` render 404 thay vì 403.

```json
"Authentication": {
  "Google": {
    "Enabled": true,
    "ClientId": "<client id>.apps.googleusercontent.com"
  }
}
```

`ClientId` **không phải secret** — trình duyệt gửi nó cho Google công khai, nên để trong
`appsettings.json` được. Client *secret* thì luồng này không dùng đến: trình duyệt lấy ID token,
backend chỉ verify.

Bật `Enabled` mà thiếu `ClientId` thì app từ chối khởi động kèm hướng dẫn, chứ không chạy với
audience rỗng.

## UC-03 · Đăng xuất

Sequence diagram: [UC03_SignOut.png](../06-sequencediagram/auth/UC03_SignOut.png).

UC-03 chỉ có `User` và `Authenticated Page` — **không có participant backend nào**. Việc của nó là
xoá JWT ở trình duyệt, hiện hộp xác nhận trước khi xoá, và `MSG06` khi không xoá được. Toàn bộ là
việc của FE, làm cùng SCRUM-46.

Backend không có việc mới. `POST /api/auth/logout` đã có sẵn và bổ sung cho UC-03 phần diagram
không vẽ nhưng tiêu chí nghiệm thu SCRUM-11 yêu cầu: **huỷ phiên ở phía server**, để một client
giữ lại RT vẫn không dùng lại được. Từ khi RT nằm trong cookie `HttpOnly`, đây cũng là **cách duy
nhất** xoá được cookie — JavaScript không đụng tới nó. Vì vậy FE coi `/logout` không tới được server
là "không xoá được" — `MSG06` — và giữ nguyên phiên để người dùng thử lại; nếu cứ xoá phía
trình duyệt thì F5 sẽ đăng nhập lại ngay bằng cookie còn sót.

Logout chỉ huỷ RT của phiên đó — đăng xuất trên laptop không đăng xuất trên điện thoại. Huỷ mọi
thiết bị thì đã có `RevokeAllForUserAsync`, hiện chỉ dùng khi tài khoản bị vô hiệu hoá; chưa expose
thành endpoint vì chưa story nào yêu cầu.

### `POST /api/auth/refresh`

Không cần body: RT lấy từ cookie `tc_refresh_token`.

Trả về đúng shape của `login` và đặt cookie mới. RT **dùng một lần** (rotation): mỗi lần refresh sẽ
huỷ RT vừa dùng và cấp RT mới, nên RT bị đánh cắp sẽ hết tác dụng ngay khi client thật refresh lần
kế tiếp.

**Gửi lại một RT đã dùng rồi — sau quá 60 giây — thì mọi phiên của tài khoản đó bị huỷ**, không chỉ
trả `401`. Một RT xuất hiện hai lần nghĩa là có hai bên cùng giữ nó — kẻ trộm và người dùng thật,
không biết bên nào trước — nên không bên nào được giữ phiên. Xem
[phát hiện RT bị dùng lại](#phát-hiện-rt-bị-dùng-lại).

Refresh thất bại (`401`) thì **xoá luôn cookie**, cùng thuộc tính như `/logout`: RT bị từ chối là RT
chết hẳn, để lại thì trình duyệt gửi nó ở mọi lần tải trang.

Mỗi lần refresh đều đọc lại `users` và `role_capabilities`, nên vô hiệu hoá tài khoản hay đổi quyền
có hiệu lực ở lần refresh tiếp theo — không phải chờ hết 7 ngày. Khi gặp tài khoản đã bị vô hiệu
hoá, **toàn bộ** RT của người đó bị huỷ, không chỉ cái vừa gửi lên.

### `POST /api/auth/logout`

Không cần body: RT lấy từ cookie, như `/refresh`.

`204 No Content`, **luôn luôn** — kể cả khi RT đã hết hạn hoặc chưa từng tồn tại. Gọi hai lần không
phải lỗi; trả `400` ở lần thứ hai chỉ để lộ trạng thái token cho người gọi.

Cũng **luôn luôn** xoá cookie (`Set-Cookie: tc_refresh_token=; max-age=0; …`), kể cả khi RT không
còn hợp lệ: sau khi đăng xuất thì cookie đó không còn dùng vào việc gì.

Ghi log `Information`: `Sign-out: session of account {UserId} ended.`, hoặc `Sign-out with no live
refresh token` khi không có gì để huỷ. Chưa ghi `audit_log` — xem phần còn nợ.

**Race đã biết, cố ý không xử lý ở backend.** Hai `/refresh` song song cùng một RT: request thua nhận
`401` kèm lệnh xoá cookie, và nếu response đó về **sau** response `200` của request thắng thì cookie
mới cũng bị xoá — mất phiên ở trình duyệt đó. Không xoá cookie cho request thua thì lại để một RT đã
chết nằm lại sau mỗi refresh bị huỷ giữa chừng, và bị gửi lại tới khi thành "dùng lại". FE đã chặn
race này bằng single-flight + Web Lock; nó chỉ còn xảy ra khi mở cùng lúc hai origin (`:5173` và
`:5225`) trong một trình duyệt.

Logout chỉ huỷ RT của *phiên đó*. Đăng xuất trên laptop không đăng xuất trên điện thoại.

### `GET /api/auth/me`

Cần header `Authorization: Bearer <accessToken>`.

Đọc **từ database**, không đọc từ claim trong AT. Trước đây đọc từ claim cho rẻ, và đó là sai:
AT là ảnh chụp lúc đăng nhập, nên tài khoản vừa bị vô hiệu hoá — hoặc vai trò vừa bị gỡ quyền qua
màn hình SCRUM-60 — vẫn được báo là còn nguyên quyền cho tới khi AT hết hạn. Đây lại đúng là
endpoint mà giao diện dựa vào để render, nên câu trả lời cũ sẽ vẽ ra một màn hình quản trị đầy đủ
cho người mà mọi endpoint khác đều từ chối (SCRUM-12).

Trả `401` khi AT không có `sub` đọc được, khi tài khoản không còn tồn tại, hoặc khi tài khoản đã bị
vô hiệu hoá — không phải `403`: phiên đã chấm dứt, việc cần làm là đăng nhập lại.

## Access token và refresh token

Hai token, hai mục đích khác nhau:

| | Access token (AT) | Refresh token (RT) |
|---|---|---|
| Dạng | JWT có chữ ký HS256 | chuỗi ngẫu nhiên 256 bit, không mang thông tin |
| Sống bao lâu | 15 phút (cấu hình được) | 7 ngày (cấu hình được) |
| Lưu ở đâu | không lưu — tự chứng minh bằng chữ ký | Redis |
| Huỷ được không | **không**, cho tới khi hết hạn | có, ngay lập tức |

Đây là lý do AT ngắn: JWT không thu hồi được trước khi hết hạn, nên tài khoản vừa bị vô hiệu hoá
vẫn gọi API được **tối đa 15 phút**. Nới `AccessTokenMinutes` là nới đúng khoảng đó.

Ngược lại, RT chỉ có giá trị khi Redis còn giữ. Đó là thứ làm cho "đăng xuất huỷ phiên ở phía
server, không chỉ xoá ở trình duyệt" (tiêu chí nghiệm thu SCRUM-11) là sự thật chứ không phải lời
tuyên bố.

AT mang sẵn `capabilities` trong claim, nhưng claim **không phải** nguồn có thẩm quyền: nó chỉ là
lớp lọc đầu tiên, rẻ. Mọi endpoint nghiệp vụ đọc lại tài khoản từ database trước khi chạy, nên đổi
quyền có hiệu lực ngay ở request kế tiếp chứ không phải chờ lần refresh — xem
[`04-phan-quyen-phia-server.md`](04-phan-quyen-phia-server.md).

### Vì sao RT nằm ở Redis mà không phải một bảng

Mọi thứ RT cần đều là việc Redis làm sẵn: token tự hết hạn bằng TTL (không cần job dọn rác), mỗi
thao tác là một lần tra key, và `GETDEL` đọc–xoá trong **một** lệnh nguyên tử. Chỗ cuối cùng mới là
quan trọng: nếu tách thành `GET` rồi `DEL`, hai request refresh đồng thời cùng một RT bị đánh cắp sẽ
**cùng** đọc thấy hợp lệ trước khi cái nào kịp xoá.

Ba loại key, cả ba đều tự hết hạn:

```
rt:{sha256(token)}       → user id         "token này còn hợp lệ không, của ai?"
rt-used:{sha256(token)}  → user id         "token này đã bị dùng rồi chưa?" → phát hiện dùng lại
rt-user:{userId}         → set các hash    "người này đang có những phiên nào?" → để huỷ tất cả
```

### Phát hiện RT bị dùng lại

Rotation một mình chưa đủ: trước đây một lần replay chỉ bị *bỏ qua*. Kẻ trộm refresh trước thì giữ
được phiên, còn người dùng thật bị đẩy ra.

Giờ mỗi lần refresh thành công, RT vừa dùng để lại marker `rt-used:{hash}` → `"{userId}|{thời điểm
dùng}"`, TTL **bằng tuổi RT** (`RefreshTokenDays`), không phải thời gian còn lại của token — marker
phải sống ít nhất bằng RT được cấp ra ở chính lần refresh đó. Gặp lại một RT có marker:

| Gặp lại sau khi dùng | Xử lý |
|---|---|
| Trong **60 giây** (`ReuseGracePeriod`) | Chỉ trả `401`, giữ marker. Không coi là trộm |
| Quá 60 giây | `RevokeAllForUserAsync` — mọi phiên của tài khoản chết, kể cả phiên kẻ trộm vừa lấy được — ghi log `Warning`, rồi **xoá marker** |

**Đọc tài khoản trước, tiêu RT sau.** `RefreshAsync` hỏi chủ của RT bằng `PeekAsync` (không xoá),
đọc tài khoản và quyền từ Postgres, rồi mới `ConsumeAsync`. Postgres chập chờn → `500` thì RT vẫn
nguyên, lần thử lại chạy bình thường. Nếu tiêu RT trước thì trình duyệt sẽ cầm một RT đã dùng: thử lại
trong 60 giây bị `401` và mất phiên, sau 60 giây bị coi là trộm. RT không có chủ (lạ, hết hạn, đã
dùng) vẫn đi qua `ConsumeAsync` để được phán xử — phát hiện dùng lại nằm ở đó. Có request khác tiêu
mất RT giữa lúc peek và lúc consume thì request này thua, trả `401`.

**Vì sao có 60 giây ân hạn.** Tiêu RT và việc trình duyệt nhận RT mới vẫn không phải một bước. Refresh
bị huỷ giữa chừng (F5 khi đang refresh, chuyển trang), hoặc response đi lạc sau khi RT đã bị tiêu,
để lại trình duyệt cầm RT đã dùng, và nó gửi lại ở lần tải trang kế tiếp. Không có khoảng ân hạn thì
sự cố bình thường đó đăng xuất người dùng trên mọi thiết bị. Giới hạn đã biết: nếu lần thử lại đến
**sau** 60 giây thì vẫn bị coi là trộm. Lỗi Postgres không còn rơi vào trường hợp này (xem trên), chỉ
còn lỗi xảy ra sau khi đã tiêu RT: Redis lỗi lúc lưu RT mới, hoặc response không về tới trình duyệt.

**Vì sao xoá marker sau khi phát hiện.** Để một RT bị trộm chỉ kích hoạt huỷ-mọi-phiên **một lần**.
Giữ lại thì kẻ trộm cứ replay token cũ là đá người dùng ra, kể cả sau khi họ đăng nhập lại, suốt 7
ngày.

Đọc–xoá `rt:`, ghi / đọc / xoá `rt-used:` chạy trong **một Lua script**
(`RedisRefreshTokenStore.ConsumeScript`): tách thành nhiều lệnh thì giữa `GETDEL` và `SET`, một lần
replay sẽ không thấy key nào và bị coi là token lạ thay vì bị bắt. Script trả `nil` chứ không trả
`false`, vì dưới RESP3 `false` của Lua về thành boolean chứ không phải null.

Hệ quả cho FE: hai request refresh song song với cùng một RT thì request thua nhận `401` và cookie
bị xoá. Single-flight + Web Lock ngăn chuyện đó trong cùng một origin; đừng bỏ chúng. Web Lock và
`localStorage` tách theo origin còn cookie thì không tách theo port, nên mở cả `:5173` lẫn `:5225`
trong một trình duyệt là tự tạo ra cuộc đua đó — dev chỉ dùng `:5173`.

Logout (`RevokeAsync`) không ghi `rt-used`: RT bị huỷ bằng đăng xuất mà bị gửi lại chỉ nhận `401`.

Redis lưu **hash** của token, không lưu token. Dump Redis ra không được phép là một nắm session
dùng được ngay. Ở đây dùng SHA-256 trần, không salt, không stretching — khác với mật khẩu — vì đầu
vào đã là 256 bit ngẫu nhiên từ CSPRNG, không có gì để brute-force hay tra rainbow table.

Mất dữ liệu Redis chỉ có nghĩa là mọi người phải đăng nhập lại, nên container `redis` trong
`docker-compose.yml` cố ý **không** có volume.

## Giới hạn số lần thử

SCRUM-132. Không có giới hạn thì `/login` thử mật khẩu được vô hạn — mà repo public, ai cũng biết
email tài khoản demo. Dùng `Microsoft.AspNetCore.RateLimiting` có sẵn, cửa sổ cố định
(`Endpoints/AuthRateLimiting.cs`):

| Giới hạn | Áp cho | Mặc định |
|---|---|---|
| Theo IP (IPv6 gộp theo /64) | `POST /login`, `POST /google`, `POST /password-reset` — **chung một bộ đếm** | 60 lần/phút |
| Theo email | `POST /login` (email đã `Trim` và bỏ phân biệt hoa thường; dài quá 320 ký tự thì dùng chung một bộ đếm) | 5 lần/phút |

Vượt giới hạn: `429` + `MSG414` (body như các lỗi xác thực khác: `code`, `message`) và header
`Retry-After` tính bằng giây. FE chỉ cần hiển thị `message`, màn đăng nhập và đặt lại mật khẩu đã
làm vậy. Hết cửa sổ thì thử lại được bình thường.

- **Đếm cả lần đúng mật khẩu, và đếm trước khi so mật khẩu.** Quá giới hạn thì không so nữa, nên một
  lần đoán trúng cũng chỉ nhận `429`, không lộ là đã trúng.
- **Không giới hạn `/refresh`, `/logout`.** Mỗi lần tải trang FE gọi `/refresh`; chặn nó là đẩy
  người đang dùng ra màn đăng nhập. Refresh token đủ dài để không đoán được.
- **IP là `Connection.RemoteIpAddress`.** Trên server test, `ASPNETCORE_FORWARDEDHEADERS_ENABLED`
  lấy IP thật từ `X-Forwarded-For` của Caddy, và app không mở cổng ra ngoài nên không ai gửi thẳng
  header giả được ([deploy/docker-compose.yml](../../deploy/docker-compose.yml)).
- **60 chứ không phải 20 lần/phút/IP như ticket gợi ý.** Đây là hệ thống của một tổ chức: cả phòng họp
  thường chung một IP (NAT văn phòng, Wi-Fi hội trường) và đăng nhập cùng lúc khi bắt đầu họp — với 20, người
  thứ 21 trong phút đó nhận `429`. Chặn dò mật khẩu một tài khoản là việc của giới hạn theo email.
- **IPv6 tính theo /64.** Một máy IPv6 thường giữ cả dải /64 và tự chọn địa chỉ trong đó, nên tính từng địa chỉ
  thì đổi địa chỉ là lách được giới hạn.
- **Đánh đổi:** biết email của ai thì có thể làm người đó không đăng nhập được trong một phút. Chấp
  nhận, vì cửa sổ ngắn và ngược lại là để kẻ dò mật khẩu thử tiếp.
- **Không có endpoint "quên mật khẩu" ẩn danh.** Thư đặt lại mật khẩu chỉ gửi qua
  `POST /api/users/{id}/password-reset` (UC-07), cần quyền `AdminUsers` và có nhật ký kiểm toán, nên
  không ai lạ gửi thư liên tục được. Endpoint ẩn danh duy nhất của luồng này là
  `POST /api/auth/password-reset` (dùng token trong thư), đã nằm trong giới hạn theo IP.

Cấu hình trong `appsettings.json`, đổi được bằng biến môi trường (`RateLimiting__SignInPerEmail`…):

```json
"RateLimiting": { "WindowSeconds": 60, "AuthPerIp": 60, "SignInPerEmail": 5 }
```

`appsettings.Development.json` nâng cả hai lên 1000: bộ test Playwright và `sloplint` đăng nhập
bằng API ở mỗi test/trang, cùng một tài khoản seed, nên 5 lần/phút sẽ làm chúng hỏng giữa chừng.
Server test (`Staging`) dùng mặc định.

## Mật khẩu

Băm bằng `PasswordHasher<T>` của ASP.NET Core: PBKDF2-HMAC-SHA512, 210 000 vòng, salt 128 bit riêng
cho từng mật khẩu. Thuật toán và tham số nằm **trong** chuỗi hash, nên hash cũ vẫn verify được sau
khi default thay đổi — vì vậy bảng `users` không có cột salt riêng.

Không tự lắp bằng `SHA256` hay `HMACSHA256`: đó là cách một dự án kết thúc với SHA-256 không salt.

**Trần 128 ký tự.** Băm chậm có chủ đích, nên một mật khẩu dài tuỳ ý là cách rẻ để bắt server tính hàng giây
cho một request. Đặt mật khẩu (UC-06a, UC-07) quá 128 ký tự bị từ chối (`MSG09` / `MSG94`); đăng nhập với mật
khẩu quá 128 ký tự trả `MSG01` **mà không băm** — không mật khẩu nào như thế đặt được, và câu trả lời giống hệt
sai mật khẩu nên không lộ gì về tài khoản. Luật nằm ở
[`PasswordRules`](../../backend/TrustCabinet.Domain/Access/PasswordRules.cs).

Hash cùng một mật khẩu hai lần ra hai kết quả khác nhau (salt ngẫu nhiên). Nếu không có salt, hai
người đặt trùng mật khẩu sẽ có hash giống nhau và một lần lộ bảng `users` là lộ cả hai.

## Cấu hình

Cần **hai** thứ không nằm trong repo. Thiếu là app không khởi động được, cố ý:

```bash
# Khoá ký AT. Tối thiểu 32 ký tự — HMAC-SHA256 với khoá ngắn hơn output là khoá yếu, và
# thư viện JWT từ chối thẳng.
dotnet user-secrets set "Authentication:SigningKey" "$(openssl rand -base64 48)" \
  --project backend/TrustCabinet.Web

dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379" \
  --project backend/TrustCabinet.Web
```

`SigningKey` là credential đúng nghĩa: ai có nó đều ký được token cho **bất kỳ** tài khoản nào, với
role nào. Đối xử với nó như mật khẩu database — user-secrets ở máy cá nhân, environment variable khi
triển khai, không bao giờ vào `appsettings.json` vì file đó được commit.

Phần không phải secret nằm trong `appsettings.json`:

```json
"Authentication": {
  "Issuer": "TrustCabinet",
  "Audience": "TrustCabinet",
  "AccessTokenMinutes": 15,
  "RefreshTokenDays": 7
}
```

Redis chạy bằng `docker compose up -d` (đã thêm service `redis` cạnh `postgres`).

## Tài khoản demo

`DevelopmentDataSeeder` giờ băm mật khẩu thật, nên bốn tài khoản seed đăng nhập được. Mật khẩu chung:

```
TrustCabinet@2026
```

| Email | Role | Capabilities |
|---|---|---|
| `chutoa@trustcabinet.local` | Approver (Phê duyệt viên) | MeetingCreator, MeetingApprover |
| `thuky@trustcabinet.local` | Member (Thành viên) | MeetingCreator |
| `thanhvien@trustcabinet.local` | Member (Thành viên) | MeetingCreator |
| `quantri@trustcabinet.local` | Admin (Quản trị viên) | MeetingCreator, VoiceCollector, AdminUsers |

Từ [ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md) Chủ toạ và Thư ký chỉ là vai trò trong cuộc họp: hai tài
khoản `chutoa@`, `thuky@` vẫn làm Chủ toạ, Thư ký ở các cuộc họp mẫu. Trên DB tạo trước ADR-0075, migration chuyển `thuky@`
(vai trò hệ thống "Thư ký" cũ) sang Phê duyệt viên; DB mới tạo thì `thuky@` là Thành viên.

Chỉ chạy ở Development (xem `MigrateAndSeedDevelopmentAsync`). Công khai mật khẩu này không sao, vì
nó chỉ tồn tại trong một database toàn cuộc họp bịa.

## Còn nợ

- ~~Toàn bộ phần FE của cả ba use case~~ — **đã làm**: màn đăng nhập gọi `/login` và `/google`
  (nút Google dùng Google Identity Services), hộp xác nhận đăng xuất gọi `/logout` trước khi xoá
  token, `AuthProvider` khôi phục phiên bằng `/refresh` khi tải lại trang. Token nằm ở
  `frontend/src/features/auth/session.ts`: access token chỉ trong bộ nhớ, refresh token trong
  cookie `HttpOnly` (FE không thấy); refresh chạy single-flight, có Web Lock để hai tab không
  tranh nhau một RT dùng-một-lần. Google `client_id` đang lặp lại ở FE vì backend chưa có
  endpoint trả nó.
- ~~**Liên kết tài khoản Google.**~~ — **đã làm**: tự liên kết ở lần đăng nhập đầu theo email đã
  xác minh ([ADR-0009](../05-decisions/0009-tu-lien-ket-google-lan-dau-theo-email.md)). Còn thiếu:
  gỡ / đổi liên kết của một tài khoản đã liên kết — hiện vẫn bằng SQL, chưa có ticket.
- ~~**RT trả trong response body, FE lưu ở `localStorage`.**~~ — **đã làm**: RT chỉ còn trong cookie
  `HttpOnly`, xem [trên](#refresh-token-nằm-trong-cookie-tc_refresh_token).
- ~~**Chưa giới hạn số lần thử sai.**~~ — **đã làm** (SCRUM-132), xem
  [giới hạn số lần thử](#giới-hạn-số-lần-thử).
- ~~**Chưa phát hiện refresh token bị dùng lại.**~~ — **đã làm**, xem
  [phát hiện RT bị dùng lại](#phát-hiện-rt-bị-dùng-lại).
- **Timing oracle với hash sai định dạng.** `PasswordHasher.Verify` bắt `FormatException` rồi trả
  `false` ngay, không tốn công băm: hash thật ~34 ms, hash sai định dạng ~0,002 ms. Tài khoản có
  `password_hash` hỏng vì thế phân biệt được cả với tài khoản thường lẫn email không tồn tại. Sửa
  bằng cách băm với `DummyHash` trước khi trả `false`.
- **`Verify` chưa trả 503 khi không gọi được Google** (xem trên).
- **`Audience`/`Issuer` của Google chưa có test** (xem trên) — cần integration test với token thật.
- **Chưa ghi audit log.** Bảng `audit_log` đã có; đăng nhập thành công/thất bại là thứ đáng ghi.
- **Chưa rehash khi tham số băm đổi.** `PasswordHasher` coi `SuccessRehashNeeded` là thành công
  nhưng không băm lại — xem comment `ponytail:` trong file đó.

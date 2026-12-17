# Cẩm nang Nghiệp vụ, Code & Database TrustCabinet (FE-01 → FE-15)

> Tài liệu đọc nhanh cho thành viên nhóm / review / bảo vệ: mỗi cụm chức năng gồm **tóm tắt 1 câu**, **sơ đồ luồng**, **bảng UC & quyền**, **BR cốt lõi**, **bản đồ code BE/FE**, **sơ đồ bảng DB & ràng buộc** và **điểm dễ nhầm**.
> Nguồn đối chiếu chuẩn: [Đặc tả UC](../01-requirements/05-use-case-specifications.md) · [Business Rules](../01-requirements/06-business-rules.md) · [ERD](../02-design/02-erd.md) · [Clean Architecture](../02-design/11-quy-chuan-clean-architecture.md).

---

## Tổng quan kiến trúc & nơi tìm code

```mermaid
flowchart LR
    FE["Frontend (React 19 + TS)"] -->|"REST /api + SignalR /hubs"| WEB["Web (Endpoints + Hubs + Workers)"]
    WEB -->|"Gọi I*Service"| APP["Application (Use Cases + Ports)"]
    APP -->|"Dùng Rules & Entities"| DOM["Domain (Entities + Enums + *Rules/*Policy)"]
    INF["Infrastructure (EF Core + PostgreSQL + SeaweedFS + LiveKit + LLM)"] -.->|"Implement Ports"| APP
    INF --> DOM
```

| Tầng | Đường dẫn | Vai trò chính |
|---|---|---|
| **Frontend** | `frontend/src/features/<tên>/` | Màn hình, dialog, hook gọi `src/api/*.ts` (không gọi `fetch` trực tiếp) |
| **Web** | `backend/TrustCabinet.Web/Endpoints/` | Nhận HTTP, parse input, map kết quả `Service` ra HTTP status + `MSGnn`, không chứa nghiệp vụ |
| **Application** | `backend/TrustCabinet.Application/<Module>/` | Điều phối use case trong `IUnitOfWork`, kiểm quyền, ghi audit, phát event |
| **Domain** | `backend/TrustCabinet.Domain/<Module>/` | Entity, Enum, `*Rules`, `*Policy` thuần C# — không phụ thuộc thư viện ngoài |
| **Infrastructure** | `backend/TrustCabinet.Infrastructure/` | DbContext (41 bảng PostgreSQL), Repository, Query, Adapter (Redis, SeaweedFS, LiveKit, Email, Speech Worker, LLM) |

---

## Mục lục nhanh 15 cụm chức năng

| Cụm | Tên cụm chức năng | Phạm vi UC | Tóm tắt 1 dòng |
|---|---|---|---|
| [FE-01](#fe-01--authentication--account-security) | Authentication & Account Security | UC-01 → UC-04 | Đăng nhập nội bộ (Email/Google), đăng xuất, xác thực Guest OTP 12h |
| [FE-02](#fe-02--user--profile-management) | User & Profile Management | UC-05 → UC-08 | Quản lý tài khoản nội bộ, khoá/mở khoá, gán System Role, gửi link reset MK |
| [FE-03](#fe-03--role-based-access-control) | Role-Based Access Control | UC-09 → UC-12 | Ma trận Role–Capability, CRUD Custom Role, xem Audit Log chỉ đọc |
| [FE-04](#fe-04--meeting-management) | Meeting Management | UC-13 → UC-22 | Vòng đời cuộc họp: Nháp → Duyệt → Công bố → Họp → Kết thúc / Huỷ |
| [FE-05](#fe-05--agenda-management) | Agenda Management | UC-23a → UC-28 | Chương trình nghị sự, điều phối mục đang thảo luận, kết luận & ghi chú Thư ký |
| [FE-06](#fe-06--meeting-participant-management) | Meeting Participant Management | UC-29 → UC-34 | Thành phần tham dự & Guest, đổi vai/bàn giao Chủ toạ, RSVP, điểm danh |
| [FE-07](#fe-07--personal-document-library--meeting-document-management) | Personal Document Library & Meeting Docs | UC-35a → UC-42 | Kho tài liệu cá nhân 5 cấp, gắn tài liệu họp, góp ý PDF/DOCX, xác nhận đọc |
| [FE-08](#fe-08--online-meeting-room-management) | Online Meeting Room Management | UC-43 → UC-50 | Phòng họp LiveKit, tiền sảnh, tắt mic 1 chiều, chat tạm, PiP, hàng đợi phát biểu |
| [FE-09](#fe-09--meeting-recording) | Meeting Recording | UC-51a → UC-53 | Ghi mic phòng (InPerson/Hybrid), thu câu mic (SpeechClip), phát/tải MP3, giữ 180 ngày |
| [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) | Transcription, Voice ID & AI Summary | UC-54a → UC-61 | Gỡ băng nội bộ, Voice ID đồng thuận sinh trắc, dự thảo AI 3 mục (LLM local) |
| [FE-11](#fe-11--voting-management) | Voting Management | UC-62a → UC-68b | Biểu quyết công khai/kín, tài liệu bắt buộc đọc, kiểm phiếu & chốt kết luận |
| [FE-12](#fe-12--meeting-minutes--approval) | Meeting Minutes & Approval | UC-69 → UC-75 | Biên bản Mẫu 1.4 NĐ 30, gửi duyệt → ban hành ngay / trả lại / đính chính |
| [FE-13](#fe-13--email--in-app-notification) | Email & In-App Notification | UC-76 → UC-78 | Thông báo realtime SignalR, nhắc họp trước 15p, hàng đợi email `.ics` + webhook |
| [FE-14](#fe-14--reporting--statistics) | Reporting & Statistics | UC-79a → UC-79b | Thống kê tối đa 24 tháng, 6 bảng truy vấn động & xuất Excel `.xlsx` có audit |
| [FE-15](#fe-15--working-calendar--meeting-time-search) | Working Calendar & Meeting Time Search | UC-80a → UC-81c | Lịch cá nhân, chia sẻ rảnh/bận 2 mức độ, lịch tuần chung & tìm giờ họp |

- [Cập nhật Nghiệp vụ trọng tâm sau 01/12/2026 (Chuẩn bị Bảo vệ Hội đồng)](#cập-nhật-nghiệp-vụ-trọng-tâm-sau-01122026-chuẩn-bị-bảo-vệ-hội-đồng)
- [Tra cứu nhanh 41 bảng DB → Cụm chức năng](#tra-cứu-nhanh-41-bảng-db--cụm-chức-năng)

---

## Cập nhật Nghiệp vụ trọng tâm sau 01/12/2026 (Chuẩn bị Bảo vệ Hội đồng)

> **Mục tiêu đọc nhanh trước Hội đồng**: Phần này tóm tắt toàn bộ thay đổi từ **01/12 đến 16/12/2026** dưới góc nhìn **quy trình nghiệp vụ và lý do thiết kế**, bỏ qua chi tiết kỹ thuật rườm rà để bạn dễ đọc hiểu và trả lời phản biện.

### 1. Hỗ trợ bảng tính Excel (`.xlsx`), chặn `.xls` và tệp chứa macro
- **Bối cảnh**: Tiếp thu góp ý của Hội đồng ngày 03/12/2026, cuộc họp cơ quan thường xuyên cần bảng dự toán, bảng số liệu kế toán.
- **Quy định nghiệp vụ**: Kho tài liệu cá nhân và tài liệu cuộc họp nhận thêm định dạng bảng tính `.xlsx` (xem trực tiếp từng trang tính dạng bảng ngay trên trình duyệt, chỉ hiển thị giá trị đã lưu). Hệ thống **từ chối `.xls` cũ và các tệp chứa macro** (`.xlsm`, `.xlsb`, `.xltx`).
- **Ý để trả lời Hội đồng**: Kiểm tra cấu trúc thực chất bên trong tệp chứ không tin đuôi tệp; chặn `.xls` và macro để loại bỏ nguy cơ mã độc văn phòng và tránh phụ thuộc máy chủ chuyển đổi định dạng cũ khi xem trực tuyến.

### 2. Đóng dấu bảo mật (Watermark) tài liệu họp — Xem vs Tải, và cơ chế riêng cho Họp Mật
- **Bối cảnh**: Tiếp thu góp ý của Hội đồng ngày 03/12/2026 về việc chống phát tán tài liệu nội bộ ra ngoài sau khi tải về.
- **Quy định nghiệp vụ**:
  - **Khi xem trực tuyến**: Mọi tài liệu cuộc họp (PDF, Word, Excel) đều phủ lớp chữ chéo gồm **tên, email người đọc và thời gian xem** ngay trên trình xem.
  - **Khi tải về**: Bản tải về là **bản sao được đóng dấu watermark** lên từng trang (tệp gốc lưu trên hệ thống không bao giờ bị sửa đổi). Nếu tệp không thể đóng dấu khi tải, hệ thống báo lỗi không cho tải (`422/MSG487`) để không lọt bản sạch.
  - **Riêng cuộc họp Mật (`Secret`)**: Cuộc họp Mật vốn **cấm tải về dưới mọi hình thức**. Khi người tham dự mở xem trực tuyến, máy chủ trả về tệp gốc và **trình xem phủ lớp chữ watermark** lên mọi loại tệp để giữ tốc độ mở nhanh và ổn định; đồng thời **mọi lượt mở xem đều được ghi vào Nhật ký kiểm toán**, và nếu hệ thống đang bận sẽ tự thử lại (2 giây, 4 giây, 8 giây).
- **Ý để trả lời Hội đồng**: Phân tách rõ **tính toàn vẹn tài liệu gốc** (không đụng vào bản gốc) với **trách nhiệm truy xuất nguồn rò rỉ** (bản đến tay từng người đọc đều mang danh tính người đó). Với họp Mật, vì đã cấm tải về nên không cần tốn tài nguyên xử lý đóng dấu cứng trên máy chủ cho mỗi lượt lật trang.

### 3. Mã hoá dữ liệu lúc lưu (Encryption at Rest)
- **Bối cảnh**: Đáp ứng yêu cầu an toàn thông tin đối với dữ liệu cuộc họp nhạy cảm, kể cả trong kịch bản ổ đĩa lưu trữ tệp hoặc cơ sở dữ liệu bị lộ.
- **Quy định nghiệp vụ**:
  - **Tài liệu và bản ghi âm**: Tệp đính kèm và tệp âm thanh được mã hoá ngay khi lưu; riêng tệp âm thanh dùng chế độ mã hoá cho phép **tua nhanh hoặc phát lại mượt mà từ bất kỳ đoạn nào** mà không cần giải mã toàn bộ cả file dài. Nghe lại bản ghi cuộc họp Mật cũng ghi dấu vào Nhật ký kiểm toán.
  - **Nội dung cuộc họp trong cơ sở dữ liệu**: Các cột nội dung nhạy cảm (biên bản, dự thảo AI, hồ sơ đầu vào AI, lựa chọn phiếu bầu công khai...) được mã hoá bằng khoá riêng của hệ thống.
  - **Bỏ phiếu kín vẫn bất khả xâm phạm**: Lá phiếu kín vẫn tuyệt đối **không lưu ai chọn phương án nào** (chỉ lưu biên nhận đã bầu và cộng bộ đếm); chỉ lá phiếu công khai mới lưu lựa chọn và được mã hoá.
  - **Bản gỡ băng không mã hoá**: Giữ nguyên dạng văn bản để hệ thống tìm kiếm và đối chiếu nhanh khi biên tập, đồng thời không chứa dấu vân giọng sinh trắc học.
- **Ý để trả lời Hội đồng**: Kết hợp **hai lớp phòng thủ** — lớp trên là phân quyền theo vai trò và độ mật cuộc họp, lớp dưới là mã hoá dữ liệu tại nơi lưu trữ; dữ liệu cũ trước khi bật tính năng cũng có công cụ chuyển đổi sang trạng thái mã hoá một lần.

### 4. Voice ID — Thu hộ dùng được ngay, nhưng giữ chặt quyền tự quyết (30 ngày) & thời hạn lưu trữ (6 tháng)
- **Bối cảnh**: Thực tế họp cơ quan, lãnh đạo hoặc đại biểu mới chưa kịp đăng nhập tự thu giọng mẫu trước cuộc họp, trong khi Luật Bảo vệ dữ liệu cá nhân / Luật 91/2025/QH15 & Nghị định 356/2025/NĐ-CP yêu cầu phải có sự đồng ý của chính chủ và thời hạn lưu trữ rõ ràng.
- **Quy định nghiệp vụ**:
  - **Thu hộ dùng ngay**: Người được cấp quyền thu hộ (`VoiceCollector`) có thể thu mẫu giọng cho người chưa từng đăng ký và xác nhận người đó đã đồng ý điều khoản (`1.7`). Mẫu giọng thu hộ có tác dụng **nhận diện người nói ngay lập tức** để cuộc họp hôm đó không bị gián đoạn.
  - **Đồng ý tạm và hạn xác nhận 30 ngày**: Sự đồng ý do người thu hộ ghi thay chỉ mang tính **tạm thời**. Khi chính chủ đăng nhập lần sau, hệ thống nhắc **Xác nhận** hoặc **Từ chối** (nếu từ chối, xoá sạch ngay mẫu giọng và các gợi ý/tên máy tự điền). Nếu quá **30 ngày** chính chủ vẫn chưa xác nhận, hệ thống **tự động xoá sạch** dữ liệu sinh trắc học đó (nhưng vẫn giữ tên do Thư ký tự sửa bằng tay trong biên bản).
  - **Thời hạn lưu trữ tối đa 6 tháng**: Mọi mẫu giọng đều có hạn lưu trữ tối đa **6 tháng** kể từ lúc thu; hệ thống tự động thông báo trước **14 ngày** và xoá khi hết hạn nếu người dùng không gia hạn/thu lại.
- **Ý để trả lời Hội đồng**: Giải bài toán cân bằng giữa **tính thực dụng khi vận hành họp** (dùng được ngay qua thu hộ) và **tuân thủ pháp lý sinh trắc học** (quyền tự quyết tối hậu thuộc về chính chủ trong 30 ngày và không lưu giữ vô thời hạn).

### 5. Tách người nói chặt chẽ hơn & Minh bạch "Hồ sơ đầu vào AI"
- **Bối cảnh**: Từ kết quả thử nghiệm thực tế (kể cả buổi bảo vệ thử ngày 03/12/2026) và yêu cầu minh bạch hoá khi dùng AI hỗ trợ soạn thảo biên bản.
- **Quy định nghiệp vụ**:
  - **Tách và gộp người nói an toàn hơn**: Nâng ngưỡng gộp hai cụm giọng ở vòng 2 từ `0.80` lên **`0.90`** (vì đo thực tế trên 16 bản ghi phòng cho thấy hai người khác nhau có thể giống nhau tới `0.844`); chỉ giữ nhãn *"Người nói N"* cho những giọng máy chưa đặt được tên; bỏ nhãn phỏng đoán *"Có thể là…"* gây rối mắt; thống nhất đơn vị hiển thị là **"câu"** thay cho **"lượt"**.
  - **Dự thảo AI dễ đọc và không suy diễn**: Phần II (Nội dung thảo luận) trình bày gọn thành **mỗi mục một đoạn văn** dưới tên mục nghị sự. Hệ thống **không gửi tên tài liệu đính kèm cho AI** nữa để tránh AI tự suy diễn nội dung tài liệu mà nó không được đọc.
  - **Minh bạch "Hồ sơ đầu vào AI"**: Hệ thống lưu nguyên văn dữ liệu AI đã dùng để viết dự thảo. Tại **tab Biên bản**, Chủ toạ và Thư ký xem được mục **"Hồ sơ đã dùng"** (tóm tắt số liệu nguồn, không lộ câu lệnh hệ thống). Tại **Nhật ký kiểm toán**, Quản trị viên xem được chi tiết hồ sơ đầu vào của từng lần tạo dự thảo (riêng cuộc họp Mật được ẩn để bảo mật).
- **Ý để trả lời Hội đồng**: Tăng độ tin cậy của bản gỡ băng (thà tách thận trọng còn hơn gộp nhầm hai đại biểu thành một người) và bảo đảm **tính giải trình (auditability)** — biết rõ AI đã đọc những gì để viết ra bản dự thảo.

### 6. Chủ toạ duyệt và ban hành biên bản bất cứ lúc nào sau khi họp kết thúc
- **Bối cảnh**: Trước đây quy trình ép Thư ký phải bấm "Gửi duyệt" thì Chủ toạ mới bấm "Phê duyệt và ban hành" được — gây vướng nếu Chủ toạ tự rà soát, chỉnh sửa xong biên bản ngay sau họp.
- **Quy định nghiệp vụ**: Sau khi cuộc họp đã chuyển sang trạng thái **Đã kết thúc**, Chủ toạ có toàn quyền **duyệt và ban hành biên bản bất cứ lúc nào**, không phụ thuộc Thư ký đã gửi duyệt hay chưa và không phụ thuộc ai là người sửa bản nháp sau cùng. Nếu cuộc họp chưa kết thúc, hệ thống chặn thao tác ban hành (`409/MSG426`).
- **Ý để trả lời Hội đồng**: Vẫn giữ đúng nguyên tắc **chỉ Chủ toạ mới có thẩm quyền ban hành pháp lý**, đồng thời loại bỏ điểm nghẽn hình thức khi Thư ký vắng mặt hoặc Chủ toạ trực tiếp hoàn tất biên bản sau cuộc họp.

### 7. Hoàn tất kiểm thử toàn hệ thống Round 3 đạt 100% (14/12/2026)
- **Bối cảnh**: Sau Round 1 (còn ghi nhận lỗi thực tế ở xoá đoạn ghi âm, giao diện điện thoại và sao lưu dữ liệu), nhóm đã sửa dứt điểm và kiểm thử lại qua Round 2 → Round 3.
- **Kết quả chốt cuối kỳ (14/12/2026)**:
  - **Unit Test**: **686 / 686 Passed** (100%).
  - **Integration Test (UI + API)**: **588 / 588 UI Passed** + **874 / 874 API Passed** (**1.462 / 1.462 Passed**, 100%).
  - **System Test (Chức năng FRs)**: **69 / 69 Passed** (100%).
  - **System Test (Phi chức năng NFRs)**: **39 / 39 Pass** (đã đóng lỗi sao lưu `SCRUM-215` và loại bỏ 8 ca thiếu điều kiện hạ tầng đo dài ngày).
  - **Tổng hợp lỗi toàn dự án**: **230 lỗi đã đóng, 0 lỗi còn mở**.
- **Ý để trả lời Hội đồng**: Chứng minh quy trình kiểm thử có chiều sâu và trung thực — có ghi nhận lỗi thật ở vòng đầu, sửa lỗi triệt để kèm test hồi quy tự động và đạt 100% ở vòng chốt cuối.

---

## FE-01 — Authentication & Account Security

1. **Tóm tắt**: Xác thực người dùng nội bộ qua Email/Mật khẩu hoặc Google OAuth, quản lý phiên đăng nhập bằng JWT + HttpOnly refresh cookie, và cấp phiên truy cập giới hạn phạm vi cuộc họp cho Guest qua mã OTP email.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
    U["Người dùng / Guest"] -->|"Email + Password / Google"| Auth["AuthEndpoints (/api/auth)"]
    Auth -->|"Verify + DummyHash / Google sub"| AuthSvc["AuthenticationService"]
    AuthSvc -->|"Active + Audit (BR-009)"| Session["AccessToken + tc_refresh_token (HttpOnly)"]
    AuthSvc -->|"Token hết hạn / Logout"| End(["Kết thúc phiên"])
    U -->|"Link mời + OTP 6 số"| GuestEp["GuestAccessEndpoints (/api/guest-access)"]
    GuestEp -->|"Check Published/InProgress"| GuestSvc["GuestAccessService"]
    GuestSvc -->|"Khai báo tên 1 lần"| GuestTok["Guest Token (12h, 1 cuộc họp)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-01 | Sign in with Email and Password | Mọi user nội bộ (kể cả role rỗng capability) | Tài khoản `IsActive = true`; bị rate-limit theo IP & email (`MSG414`) |
| UC-02 | Sign in with Google | User nội bộ có sẵn tài khoản cùng email | Email đã tồn tại (`BR-003`); lần đầu tự link `GoogleSubjectId` (`user.google_linked`) |
| UC-03 | Sign Out | User đã đăng nhập | Thu hồi refresh token trong store và xoá cookie `tc_refresh_token` |
| UC-04 | Access Meeting via Guest Invitation | Guest có link mời hợp lệ | Cuộc họp ở `Published`/`InProgress`; OTP 6 số (5 lần sai khoá mã, 60s resend, 20 mã/24h); phiên 12h |

4. **BR cốt lõi phải nhớ**:
- **Tài khoản bị vô hiệu hoá không thể đăng nhập hay dùng chức năng nào** (`BR-001`), và mọi refresh token bị thu hồi.
- **Role không có capability vẫn đăng nhập được** như `Member` (`BR-002`); kiểm quyền thực sự diễn ra ở backend.
- **Google sign-in chỉ chấp nhận tài khoản nội bộ đã có sẵn**, tuyệt đối không tự tạo tài khoản mới (`BR-003`).
- **Thông báo lỗi đăng nhập không tiết lộ email có tồn tại hay không** (`BR-004`, dùng `_dummyHash` chống timing attack).
- **Mọi lần đăng nhập (thành công hoặc thất bại vào tài khoản tồn tại) và xác minh Guest đều ghi Audit Log** (`BR-009`).
- **Guest chỉ vào đúng cuộc họp được mời tối đa 12 giờ**, không gia hạn, mất quyền ngay khi đăng xuất, thu hồi lời mời hoặc cuộc họp kết thúc (`BR-052`, `BR-053`, `BR-054`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `AuthEndpoints.cs` (`/api/auth/login`, `/google`, `/refresh`, `/logout`, `/me`, `/password-reset`); `GuestAccessEndpoints.cs` (`/api/guest-access/invitations/{invitationId:guid}`, `/code`, `/verify`, `/api/guest-access/session`, `/profile`) |
| `Service (Application)` | `AuthenticationService` (dummy hash, auto-link Google `sub`, rotate single-use refresh token); `GuestAccessService` (OTP HMAC, lock `ReadCommitted`, 12h session, tự khai báo `SelfDeclaredDisplayName` 1 lần) |
| `Rules & Entity (Domain)` | `GuestAccessRules` (`OpenStatuses`: `Published`, `InProgress`); `User`, `GuestSession`, `GuestVerificationChallenge`, `MeetingGuestInvitation` |
| `Frontend` | `features/auth/` (`LoginPage.tsx`, `GoogleSignInButton.tsx`, `AuthProvider.tsx`, `RequireAuth.tsx`); `features/guest/` (`GuestPage.tsx`, `GuestVerifyForm.tsx`, `GuestProfileForm.tsx`, `GuestMeetingPage.tsx`, `GuestRoomPage.tsx`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    users {
        uuid id PK
        citext email UK
        string password_hash
        string google_subject_id UK
        bool is_active
    }
    meeting_guest_invitations {
        uuid id PK
        uuid meeting_id FK
        citext email
        timestamp revoked_at
    }
    guest_verification_challenges {
        uuid id PK
        uuid invitation_id FK
        string code_hash
        int failed_attempts
        timestamp consumed_at
    }
    guest_sessions {
        uuid id PK
        uuid invitation_id FK
        timestamp expires_at
        timestamp revoked_at
    }
    meeting_guest_invitations ||--o{ guest_verification_challenges : "sinh mã OTP"
    meeting_guest_invitations ||--o{ guest_sessions : "cấp phiên 12h"
```
- **`users`**: Có check `password_hash IS NOT NULL OR google_subject_id IS NOT NULL` đảm bảo mọi tài khoản đều có cách đăng nhập; **Refresh Token không lưu PostgreSQL mà lưu trong Redis** (`RedisRefreshTokenStore`).
- **`meeting_guest_invitations`**: Link mời suy ra bằng HMAC từ `id` nên không lưu token; mỗi email chỉ có tối đa 1 lời mời còn hiệu lực (`revoked_at IS NULL`) trong một cuộc họp.
- **`guest_verification_challenges` & `guest_sessions`**: Chỉ lưu hash của OTP (`code_hash`) và gắn `Cascade` theo lời mời (thu hồi/hết hạn cắt phiên ngay; một lời mời có thể mở nhiều `guest_sessions` trên nhiều thiết bị).

7. **Điểm hay bị hỏi / Dễ nhầm**:
- Former UC-09 (tự khoá tài khoản sau N lần sai mật khẩu) đã bị PO **drop ngày 2026-11-15**; hệ thống chỉ giữ rate limit theo phút (`AuthRateLimiting`, `SignInEmailLimiter`, `MSG414`).
- `GET /api/auth/me` luôn đọc lại trạng thái `IsActive` và `Capabilities` từ DB thay vì tin claims trong access token.

---

## FE-02 — User & Profile Management

1. **Tóm tắt**: Cho phép `System Admin` xem, tạo, cập nhật, kích hoạt/vô hiệu hoá tài khoản nội bộ, gán System Role và gửi liên kết đặt lại mật khẩu một lần qua email.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
    Admin["System Admin (AdminUsers)"] -->|"/api/users"| Ep["UserEndpoints"]
    Ep -->|"Create / Update / Status"| Guard["IAdministratorInvariantGuard"]
    Guard -->|"Khoá & kiểm tra Admin cuối"| Svc["UserService"]
    Svc -->|"Deactivate"| Side["Thu hồi Session + Voice ID + CalendarShare"]
    Svc -->|"UC-07 RequestReset"| Mail["PasswordResetEmailSender (link 60 phút)"]
    Mail -->|"Owner mở /reset-password#token"| Reset["AuthEndpoints (/password-reset)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-05 | View User Accounts | `AdminUsers` (`System Admin`) | Xem, tìm kiếm không dấu, lọc theo `System Role` và `Account Status` |
| UC-06a | Create User Account | `AdminUsers` | Email duy nhất (`BR-005`), mật khẩu >= 12 ký tự, tạo mặc định `IsActive = true` (`BR-006`) |
| UC-06b | Update User Account | `AdminUsers` | Sửa `FullName`, `Email`, `RoleId` cùng 1 lần lưu; đổi Email cắt hết session, giữ nguyên nếu chỉ đổi Role |
| UC-06c | Deactivate / Reactivate | `AdminUsers` | Không tự vô hiệu hoá chính mình; không vô hiệu hoá Admin cuối cùng; Deactivate xoá Voice ID & dừng CalendarShare |
| UC-07 | Reset User Password | `AdminUsers` gửi; Owner đặt lại | Chỉ cho tài khoản Active có mật khẩu (không cho Google-only); link dùng 1 lần, hạn 60 phút |
| UC-08 | Assign System Role | `AdminUsers` | Đổi Role giữ nguyên session, hiệu lực từ action kế tiếp (`BR-008`); dùng chung API `PUT /api/users/{id:guid}` |

4. **BR cốt lõi phải nhớ**:
- **Một địa chỉ Email chỉ thuộc tối đa một tài khoản** (`BR-005`, enforce bằng unique index `citext`), tài khoản mới tạo luôn `Active` (`BR-006`).
- **Tài khoản bị vô hiệu hoá không bị xoá** để giữ lịch sử họp/phê duyệt (`BR-001`), đồng thời tự động xoá **Voice ID** (`BR-117`) và dừng các **CalendarShare** (`BR-142`, `BR-143`); bật lại không khôi phục cả hai.
- **Đổi System Role giữ nguyên session đang mở**, cập nhật quyền ở action kế tiếp và phát thông báo realtime (`BR-008`); nếu mất `MeetingCreator` thì dừng các CalendarShare đang xem (`BR-142`, `BR-143`).
- **Luôn phải còn ít nhất 1 tài khoản Active giữ quyền `AdminUsers`** — kiểm tra đồng thời dưới lock chung `IAdministratorInvariantGuard`.
- **Mọi thao tác tạo, sửa, đổi trạng thái, gửi link và hoàn tất đặt lại mật khẩu đều ghi Audit Log** (`BR-009`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `UserEndpoints.cs` (`/api/users`: `GET /`, `GET /{id:guid}`, `POST /`, `PUT /{id:guid}`, `PUT /{id:guid}/status`, `POST /{id:guid}/password-reset` — gắn `.RequireAdminUsers()`); `AuthEndpoints.cs` (`POST /api/auth/password-reset`) |
| `Service (Application)` | `UserService` (validate min 12 chars, `AdministratorInvariantGuard`, gọi `IVoiceIdErasure`, `ICalendarShareStopper`, `ICapabilitiesChangePublisher`, `IPasswordResetTokenStore` 60 phút) |
| `Rules & Entity (Domain)` | `BuiltInRoles` (`Member` mặc định, `Approver`, `Admin`); `User`, `Role`, `AuditActions` |
| `Frontend` | `features/access/` (`UsersPage.tsx`, `UserFormDialog.tsx`); `features/auth/` (`ResetPasswordPage.tsx`, `RequireCapability.tsx`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    roles {
        uuid id PK
        string name UK
        bool is_built_in
    }
    users {
        uuid id PK
        string full_name
        citext email UK
        uuid role_id FK
        bool is_active
    }
    roles ||--o{ users : "cấp System Role cho"
```
- **Không bao giờ xoá cứng `users`**: Vô hiệu hoá chỉ đặt `is_active = false` để bảo toàn FK lịch sử họp/duyệt; FK `role_id` đặt `Restrict` nên không xoá được Role đang có user (kể cả user đã khoá).
- **Token reset mật khẩu lưu ở Redis** (`RedisPasswordResetTokenStore`, hạn 60 phút, dùng 1 lần), không tạo bảng DB.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- `UserEndpoints` dùng `.RequireAdminUsers()` để re-read DB mỗi request (tránh token cũ còn hạn 15 phút vẫn thao tác admin được khi vừa bị hạ quyền/khoá).
- UC-07 không có mật khẩu mới do Admin chọn: Admin chỉ gửi link, chủ tài khoản tự đặt lại tại `#token=...` (Google-only không có `PasswordHash` sẽ trả `MSG14`).

---

## FE-03 — Role-Based Access Control

1. **Tóm tắt**: Quản lý ma trận phân quyền `Role ↔ Capability`, CRUD các `Custom Role` và tra cứu nhật ký kiểm toán (`Audit Log`) chỉ đọc của toàn hệ thống.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
    Admin["System Admin (AdminUsers)"] -->|"/api/roles/capabilities"| PermEp["RolePermissionEndpoints"]
    Admin -->|"/api/roles"| RoleEp["RoleEndpoints"]
    Admin -->|"/api/audit-log"| AuditEp["AuditLogEndpoints"]
    PermEp & RoleEp --> Guard["AdministratorInvariantGuard"]
    Guard --> RoleSvcs["RolePermissionService / RoleService"]
    RoleSvcs -->|"Lưu DB + Audit"| Push["CapabilitiesChangePublisher + CalendarShareStopper"]
    AuditEp --> QuerySvc["AuditLogQueryService (Che tên cuộc họp Mật)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-09 | View Role & Permission Matrix | `AdminUsers` (`System Admin`) | Xem danh sách Role (3 Built-in trước, Custom sau) và 4 `Capability` chuẩn của hệ thống |
| UC-10 | Configure Role Permissions | `AdminUsers` | Lưu theo từng dòng Role; cấm cấu hình làm mất tài khoản Active cuối cùng giữ `AdminUsers` (`MSG17`) |
| UC-11a | Create Role | `AdminUsers` | Tên bắt buộc <= 64 ký tự (không trùng case-insensitive, `MSG21`), mô tả <= 256, capabilities có thể rỗng |
| UC-11b | Update Role | `AdminUsers` | Chỉ sửa tên và mô tả của Custom Role; Role mặc định trả `MSG24`; đổi quyền phải qua UC-10 |
| UC-11c | Delete Role | `AdminUsers` | Chỉ xoá Custom Role khi `UserCount == 0` (tính cả tài khoản đã vô hiệu hoá, `MSG25`) |
| UC-12 | View Audit Log | `AdminUsers` | Chỉ đọc (`BR-012`), phân trang mới nhất trước; hỗ trợ lọc thời gian, actor (`user`/`guest`/`system`), action, `q` |

4. **BR cốt lõi phải nhớ**:
- **Chỉ các `Capability` do hệ thống định nghĩa mới được cấp cho Role** (`BR-007` — danh mục cố định trong enum `Capability` / `PermissionCatalog`).
- **Thay đổi quyền của Role có hiệu lực ở action kế tiếp mà không kết thúc session** (`BR-008`), và dừng `CalendarShare` nếu mất quyền `MeetingCreator` (`BR-142`, `BR-143`).
- **Audit Log là chỉ đọc, không ai được sửa hoặc xoá** (`BR-012`), mọi thay đổi Role/Permission đều ghi dấu vết trước-sau (`BR-009`).
- **Audit Log tự động che tên và chi tiết nhạy cảm của cuộc họp Mật (`Secret`)**, chỉ hiển thị nhãn bảo mật; xem Audit Log không cấp quyền mở tài liệu hay cuộc họp đó.

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `RolePermissionEndpoints.cs` (`/api/roles/capabilities`: `GET`, `PUT`); `RoleEndpoints.cs` (`/api/roles`: `GET`, `POST`, `PUT /{id:guid}`, `DELETE /{id:guid}`); `AuditLogEndpoints.cs` (`/api/audit-log`: `GET`, `/event-types`, `/{id}/ai-input`) |
| `Service (Application)` | `RolePermissionService` & `RoleService` (dùng `AdministratorInvariantGuard`, chuẩn hoá Unicode NFC tên role, `ICapabilitiesChangePublisher`); `AuditService` & `AuditLogQueryService` (`WithoutNames` lọc `AuditLogSecrecy`, `summary.requested` mở hồ sơ đầu vào AI trừ cuộc họp `Secret`) |
| `Rules & Entity (Domain)` | `BuiltInRoles` (`Member`, `Approver`, `Admin`), `PermissionCatalog`, `AuditEventCatalog`, `AuditLogSecrecy`; `Role`, `RoleCapability`, `AuditLogEntry` |
| `Frontend` | `features/access/` (`RolesPage.tsx`, `RoleFormDialog.tsx`); `features/audit/` (`AuditLogPage.tsx`, `AuditEntrySheet.tsx`, `AiInputSheet.tsx`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    roles {
        uuid id PK
        string name UK
        string description
        bool is_built_in
    }
    role_capabilities {
        uuid role_id PK
        string capability PK
    }
    users {
        uuid id PK
        uuid role_id FK
        bool is_active
    }
    audit_log {
        uuid id PK
        uuid actor_id FK
        string action
        string object_type
        uuid object_id
        string details
        timestamp occurred_at
    }
    roles ||--o{ role_capabilities : "sở hữu quyền"
    roles ||--o{ users : "gán cho"
    users |o--o{ audit_log : "ghi dấu thao tác"
```
- **`role_capabilities`**: Khoá ghép `(role_id, capability)` lưu enum `Capability` dưới dạng chuỗi; xoá Custom Role tự `Cascade` xoá các dòng quyền của role đó.
- **`audit_log`**: **Chỉ ghi thêm (append-only)**; `actor_id` cho phép `null` với sự kiện hệ thống/Guest; đánh 3 index `(occurred_at)`, `(object_type, object_id)`, `(action, occurred_at)` để lọc nhanh.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- Hệ thống chỉ có **3 Built-in Roles** (`Member`, `Approver`, `Admin`) theo ADR-0075; *Chair* và *Secretary* là vai trò trong từng cuộc họp (`MeetingRole`), không phải System Role.
- Xoá Role (`UC-11c`) kiểm tra số người giữ Role **bao gồm cả tài khoản đã vô hiệu hoá** (`CountUsersAsync`), tránh tái kích hoạt sau này bị mồ côi Role.

---

## FE-04 — Meeting Management

1. **Tóm tắt**: Quản lý toàn bộ vòng đời cuộc họp từ tạo bản nháp, chỉnh sửa/dời lịch, trình duyệt, công bố đến bắt đầu, kết thúc hoặc huỷ.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  D["Draft"] -->|Submit| W["WaitingApproval"]
  W -->|Reject| R["Rejected"]
  R -->|Resubmit / ReturnToDraft| D
  W -->|Approve| A["Approved"]
  A -->|Publish| P["Published"]
  P -->|Start| I["InProgress"]
  I -->|"End / AutoEnd (24h)"| E["Ended"]
  D -.->|Cancel| C["Cancelled"]
  P -.->|"Cancel / AutoCancel (24h)"| C
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-13 | Create Meeting | User có `MeetingCreator` (Member, Approver) | Tạo ở `Draft`, chọn 1–100 thành phần (đúng 1 Chair), `PlannedStartTime` > hiện tại |
| UC-14 | Update Meeting | Creator (`CreatedById`) | Sửa toàn bộ ở `Draft`/`Rejected`; ở `Published` chỉ Reschedule giờ/địa điểm/link |
| UC-15 | View Meeting Details | Creator, Approver (từ `WaitingApproval`), Chair, Secretary, Member | Theo `MeetingReadPolicy`; lý do từ chối chỉ Creator/Approver/Chair/Secretary thấy |
| UC-16 | View Meeting List | Mọi user đang active | Lọc server-side theo quan hệ và trạng thái; `Cancelled` vẫn hiện, lịch ẩn họp đã Declined |
| UC-17 | Submit Meeting for Approval | Creator (`CreatedById`) | Ở `Draft`/`Rejected`; chọn Approver khác Creator |
| UC-18 | Review Meeting Approval | `AssignedApproverId` được gán | Ở `WaitingApproval`; `Reject` bắt buộc nhập lý do (<= 1.000 ký tự) |
| UC-19 | Publish Meeting | Creator (`CreatedById`) còn `MeetingCreator` | Ở `Approved`, phải có đúng 1 Chair và >= 1 Secretary active |
| UC-20 | Start Meeting | Chair hoặc Secretary đang active của cuộc họp | Ở `Published`, đủ 1 Chair + >= 1 Secretary active |
| UC-21 | End Meeting | Chair hiện tại đang active | Ở `InProgress`; tự hoàn thành agenda `InProgress`, xoá draft vote, đóng phòng |
| UC-22 | Cancel Meeting | Creator (`CreatedById`) | Trước khi bắt đầu (`Draft`..`Published`); bắt buộc lý do (<= 1.000 ký tự), final |

4. **BR cốt lõi phải nhớ**:
- **Tạo & Sửa (`BR-013`, `BR-014`, `BR-015`)**: Tạo mới vào `Draft` với start > hiện tại, end > start; sửa đầy đủ chỉ ở `Draft`/`Rejected`; ở `Published` chỉ đổi lịch/địa điểm/link và gửi thông báo dời lịch.
- **Quyền đọc theo trạng thái (`BR-016`, `BR-017`, `BR-030`)**: Member thường chỉ đọc từ `Published` trở đi (kể cả `Cancelled` từ `Published`); Chair/Secretary/Creator đọc mọi trạng thái; Approver đọc từ lúc gửi duyệt.
- **Duyệt & Công bố (`BR-018`–`BR-021`)**: `WaitingApproval` khoá sửa thông tin chung; mỗi vòng có 1 Approver; công bố đòi hỏi đúng 1 Chair và >= 1 Secretary active.
- **Vận hành & Quá hạn (`BR-024`–`BR-029`)**: Chair hoặc Secretary Start, chỉ Chair End; End đóng phòng online nhưng giữ Vote đang mở; hệ thống tự huỷ sau 24h quá start và tự kết thúc sau 24h quá end.
- **Lịch sử append-only (`BR-022`, `BR-023`)**: Mọi chuyển trạng thái ghi `MeetingStatusHistory` không sửa/xoá; lỗi gửi email/thông báo không rollback giao dịch (`BR-032`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `MeetingEndpoints.cs`: `POST/GET /api/meetings`, `PUT/GET /api/meetings/{id}`, `GET /api/meetings/approvers`, `GET .../submission-readiness`, `POST .../transitions`, `GET .../history` |
| `Service (Application)` | `MeetingService`, `MeetingLifecycleService`, `MeetingOverdueService`: transaction `ReadCommitted` + row lock (`forUpdate`), `IMeetingChangePublisher` bắn SignalR `/hubs/meetings` (`meetingChanged`), post-commit timeout budget đóng LiveKit room/agenda/vote |
| `Rules & Entity (Domain)` | `MeetingRules`, `MeetingReadPolicy`, `MeetingSubmissionReadinessRules`, `MeetingInvitationRecipientPolicy`; entity `Meeting`, `MeetingStatusHistory` |
| `Frontend` | `features/meetings/`: `MeetingsPage.tsx`, `MeetingDialogs.tsx`, `MeetingForm.tsx`, `detail/MeetingDetailPage.tsx`, `workflow/MeetingWorkflowBar.tsx`, `workflow/MeetingHistory.tsx`, `useMeetingEvents.ts` |

6. **Bảng DB chính**:
```mermaid
erDiagram
    users {
        uuid id PK
        string full_name
    }
    meetings {
        uuid id PK
        string title
        string status
        string sensitivity
        string mode
        uuid created_by_id FK
        uuid assigned_approver_id FK
        bigint participants_revision
    }
    meeting_status_history {
        uuid id PK
        uuid meeting_id FK
        uuid actor_id FK
        string from_status
        string to_status
        string action
        timestamp occurred_at
    }
    users ||--o{ meetings : "tạo / duyệt / huỷ"
    meetings ||--o{ meeting_status_history : "lưu vết trạng thái"
    users ||--o{ meeting_status_history : "thực hiện"
```
- **`meetings`**: Lưu trực tiếp lịch dự kiến & thực tế (bảng `meeting_sessions` đã xoá theo ADR-0013); các enum lưu string; check `participants_revision >= 0` dùng làm ETag chống ghi đè danh sách tham dự.
- **`meeting_status_history`**: **Append-only** làm bằng chứng pháp lý; FK `meeting_id` đặt `Restrict` để không bao giờ mất lịch sử chuyển trạng thái.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Trả về 404 thay vì 403**: User không có quyền đọc một `meetingId` cụ thể nhận `404` để giấu sự tồn tại; endpoint còn có thêm `ReturnToDraft` và `TransferOrganizer` (khi Admin phục hồi creator bị vô hiệu hoá).
- **Secretary được Start nhưng không được End**: Theo `MeetingLifecycleService`, cả Chair và Secretary đều mở họp được (nếu Chair đang tới muộn), nhưng chỉ Chair mới kết thúc cuộc họp.

---

## FE-05 — Agenda Management

1. **Tóm tắt**: Quản lý chương trình nghị sự (tạo, sửa, xoá, sắp xếp mục), điều phối mục đang thảo luận, ghi kết luận mục và ghi chú trực tiếp của Thư ký.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  P["Pending (Draft..InProgress)"] -->|"Chair: Start"| I["InProgress (tối đa 1 mục)"]
  I -->|"Chair: Complete / End họp"| D["Done"]
  I -->|"Chair / Secretary"| C["Kết luận mục (UC-27)"]
  D -->|"Trước khi tạo biên bản"| C
  I -->|"Secretary: Ghi chú (UC-28)"| N["MeetingNote"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-23a | Create Agenda Item | Chair hoặc Secretary active | Cuộc họp `Draft`..`InProgress`; tạo ở `Pending`; có thể gắn Presenter là participant/Guest |
| UC-23b | Update Agenda Item | Chair hoặc Secretary active | Cuộc họp `Draft`..`InProgress`; sửa Title/Description/Presenter bất kể item `Pending`/`InProgress`/`Done` |
| UC-23c | Delete Agenda Item | Chair hoặc Secretary active | Cuộc họp `Draft`..`InProgress`; **chỉ xoá được item `Pending`** |
| UC-23d | Reorder Agenda Items | Chair hoặc Secretary active | Cuộc họp `Draft`..`InProgress` có >= 2 item; kiểm tra `OrderVersion` tránh conflict |
| UC-24 | Set Current Agenda Item | Chỉ Chair active | Cuộc họp `InProgress`, item `Pending`, chưa có item nào khác `InProgress` |
| UC-25 | Complete Agenda Item | Chỉ Chair active | Cuộc họp `InProgress`, item đang `InProgress`; tự ghi `ActualEndedAt` |
| UC-26 | View Meeting Agenda | User xem được họp + Guest hợp lệ | Guest chỉ xem khi `Published`/`InProgress`; tự cập nhật realtime |
| UC-27 | Record Conclusion | Chair hoặc Secretary active | Item `InProgress`/`Done`, họp `InProgress` hoặc `Ended` khi chưa có bản nháp biên bản |
| UC-28 | Take Meeting Notes | Secretary viết; Chair đọc read-only | Họp `InProgress` hoặc `Ended` chưa có biên bản; tối đa 20.000 ký tự, có mark `Ý kiến:`/`Kết luận:`/`Nhiệm vụ:` |

4. **BR cốt lõi phải nhớ**:
- **Phạm vi lập kế hoạch (`BR-058`, `BR-059`)**: Chair và Secretary được thêm/sửa/xoá/sắp xếp từ `Draft` đến `InProgress`; từ `Ended` trở đi bị khoá.
- **Chạy tuần tự tuỳ ý (`BR-060`–`BR-062`)**: Chỉ Chair bắt đầu hoặc hoàn thành item; bắt đầu được bất kỳ item `Pending` nào nhưng **tối đa 1 item `InProgress`**, xong không tự nhảy mục tiếp theo.
- **Bảo toàn dữ liệu liên kết (`BR-063`–`BR-065`)**: Chỉ xoá item `Pending`; gỡ người khỏi họp làm item mất Presenter; xoá item không xoá tài liệu họp.
- **Kết luận & Ghi chú (`BR-066`, `BR-067`, `BR-134`)**: Mỗi item có tối đa 1 kết luận; kết luận và ghi chú chỉ sửa được tới trước khi dựng bản nháp biên bản; người ngoài Chair/Secretary hoàn toàn không thấy ghi chú (`404`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `AgendaEndpoints.cs` (`/api/meetings/{meetingId}/agenda`, `/editor-options`, `/{itemId}`, `/order`, `/{itemId}/current`, `/{itemId}/complete`, `/{itemId}/conclusion`); `MeetingNoteEndpoints.cs` (`GET/PUT .../notes`) |
| `Service (Application)` | `AgendaService`, `AgendaMeetingEnd`, `MeetingNoteService`: khoá dòng `Meeting`, reorder dùng `OrderVersion` (SHA-256 trên `Id:Position:Status`) trả `409 MSG143`; notes dùng `UpdatedAt` (±1ms) trả `409 MSG418`; đẩy SignalR `agendaChanged` / `notesChanged` |
| `Rules & Entity (Domain)` | `AgendaRules`, `AgendaExecution` (Domain), `MeetingNoteRules` (Application/Notes); entity `AgendaItem`, `MeetingNote`, `MeetingDocumentAgendaItem` |
| `Frontend` | `features/agenda/` (`AgendaPanel.tsx` dùng `@dnd-kit`, `AgendaItemDialog.tsx`, `AgendaConclusion.tsx`, `useAgenda.ts`); `features/notes/` (`NotesPanel.tsx`, `noteDrafts.ts` lưu nháp offline trên trình duyệt) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    meetings {
        uuid id PK
        string status
    }
    agenda_items {
        uuid id PK
        uuid meeting_id FK
        int position
        string status
        uuid presenter_id FK
        uuid presenter_guest_invitation_id FK
        string conclusion
    }
    meeting_notes {
        uuid id PK
        uuid meeting_id FK
        uuid agenda_item_id FK
        uuid author_id FK
        string body
    }
    meetings ||--o{ agenda_items : "gồm các mục"
    meetings ||--o{ meeting_notes : "chứa ghi chú"
    agenda_items |o--o{ meeting_notes : "gắn mục tuỳ chọn"
```
- **`agenda_items`**: Unique partial index `ix_agenda_items_one_current` ép mỗi cuộc họp có **tối đa 1 mục `InProgress`**; check không cho vừa có `presenter_id` vừa có `presenter_guest_invitation_id`, và bộ 3 cột `conclusion` (`conclusion`, `conclusion_updated_by_id`, `conclusion_updated_at`) phải cùng null hoặc cùng có giá trị.
- **`meeting_notes`**: Unique theo `(meeting_id, agenda_item_id, author_id)`; xoá agenda item chỉ `SetNull` cột `agenda_item_id` chứ không làm mất ghi chú.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Thứ tự vs. Thực thi**: `Reorder` đổi `Position` của cả item `Done`, còn `Start` không bắt buộc theo thứ tự từ trên xuống; kết thúc họp sẽ tự động hoàn thành item đang `InProgress` qua `AgendaMeetingEnd`.
- **Liên kết tài liệu**: `AgendaItemDialog` không chọn tài liệu đính kèm (bỏ qua `documentIds` để giữ nguyên link cũ); việc gắn tài liệu nằm ở nút kẹp giấy (UC-36b) và lưu ở bảng nối `meeting_document_agenda_items`.

---

## FE-06 — Meeting Participant Management

1. **Tóm tắt**: Quản lý danh sách thành viên nội bộ và khách mời ngoài hệ thống, phân vai trò họp, bàn giao chủ toạ, phản hồi lời mời và điểm danh chính thức.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  M["Secretary / Chair"] -->|"Thêm / Mời (UC-30a)"| R["Roster (Pending)"]
  M -->|"Đổi vai / Gỡ (UC-30b, UC-30c)"| R
  R -->|"Published / InProgress"| RSVP["RSVP 1 lần (UC-31)"]
  C["Chair"] -->|"Bàn giao (UC-34)"| NC["Chair mới"]
  R -->|"InProgress: Secretary"| ATT["Điểm danh (UC-33)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-29 | View Participants | User xem được họp + Guest hợp lệ | Guest chỉ thấy tên & email của chính mình; người đã bị gỡ không hiện |
| UC-30a | Add Participant / Guest | Chair hoặc Secretary active | Trong `Draft`, `Rejected`, `Approved`, `Published`, `InProgress` (`WaitingApproval` read-only) |
| UC-30b | Manage Meeting Role | Chair hoặc Secretary active | Không được làm mất Chair/Secretary bắt buộc; sau công bố Secretary chỉ đổi Chair nếu Chair bị khoá tài khoản |
| UC-30c | Remove / Revoke | Chair hoặc Secretary active | Giữ lịch sử RSVP/điểm danh; thu hồi quyền truy cập, xoá Presenter & đóng lượt phát biểu |
| UC-31 | Respond Invitation | Invitee nội bộ (trừ Chair) hoặc Guest | Ở `Published`/`InProgress`; chỉ chọn `Accepted`/`Declined` **1 lần duy nhất** |
| UC-32 | View Response Status | User xem được họp + Guest hợp lệ | Hiển thị nhãn cạnh tên, **không hiện tổng số**; Chair & người chưa trả lời không có nhãn |
| UC-33 | Record Attendance | Chỉ Secretary active | Chỉ khi `InProgress`; đánh dấu `Present`/`Absent` cho từng người hoặc nhiều người |
| UC-34 | Hand Over Chair | Chỉ Chair hiện tại đang active | Ở `Published`/`InProgress`; chuyển sang Member nội bộ active (không phải Secretary), mình thành `Member` |

4. **BR cốt lõi phải nhớ**:
- **Quyền & Trạng thái sửa Roster (`BR-036`, `BR-037`)**: Chỉ Chair và Secretary quản lý thành phần (Creator không có quyền riêng); `WaitingApproval` và `Ended`/`Cancelled` bị khoá sửa.
- **Ràng buộc vai trò (`BR-038`–`BR-040`)**: Mỗi user active xuất hiện tối đa 1 lần với 1 vai trò (`Chair`/`Secretary`/`Member`); khi `Published`/`InProgress` luôn phải có đúng 1 Chair và >= 1 Secretary.
- **Đổi & Bàn giao Chair (`BR-041`, `BR-042`)**: Trước công bố Secretary đổi được Chair; từ công bố trở đi chỉ Chair tự bàn giao qua UC-34 (trừ khi Chair bị khoá thì Secretary thay được).
- **Lịch sử & Độc lập (`BR-043`–`BR-045`)**: Đổi vai không reset RSVP hay điểm danh; người bị gỡ/thu hồi giữ nguyên bản ghi lịch sử nhưng không còn quyền truy cập hay tính vào số lượng hiện tại.
- **RSVP & Khách mời (`BR-046`–`BR-055`)**: Chair không RSVP; chưa trả lời tính là sẽ dự; `Declined` chỉ ẩn khỏi lịch cá nhân chứ **không mất quyền xem tài liệu/vào phòng**; Guest không có role hệ thống và không vào phòng với quyền điều hành.
- **Điểm danh (`BR-056`, `BR-057`)**: Chỉ Secretary điểm danh khi `InProgress`; người chưa điểm danh để trống (`Unknown`), điểm danh chưa đủ **không chặn** End Meeting.

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `ParticipantEndpoints.cs` (`/api/meetings/participant-options`, `.../participant-context`, `.../participants`, `.../guest-invitations`, `.../assignments`, `.../chair-handover`, `.../invitation-response`); `AttendanceEndpoints.cs` (`GET/POST .../attendance`) |
| `Service (Application)` | `ParticipantService` dùng `If-Match` ETag (`"participants-{revision}"`, hỗ trợ `-gzip`/`-zstd`/`-br`) trả `409 MSG275`, lock user theo thứ tự tránh deadlock; `AttendanceService` dùng SHA-256 `rowVersion` từng dòng trả `409 MSG151`; ghi `AuditLogEntry`, đẩy SignalR `participantsChanged`/`attendanceChanged` |
| `Rules & Entity (Domain)` | `ParticipantRules`, `AttendanceRules`; entity `MeetingParticipant`, `MeetingGuestInvitation` |
| `Frontend` | `features/participants/` (`ParticipantsPanel.tsx`, `ParticipantDialogs.tsx`, `RosterField.tsx`, `Rsvp.tsx`); `features/attendance/` (`AttendancePanel.tsx`, `AttendanceCell.tsx`, `useAttendance.ts` auto-poll 15s khi `InProgress`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    meetings {
        uuid id PK
        bigint participants_revision
    }
    users {
        uuid id PK
        citext email UK
    }
    meeting_participants {
        uuid id PK
        uuid meeting_id FK
        uuid user_id FK
        string role
        string assignment_status
        string response
        string attendance
        bigint attendance_version
    }
    meeting_guest_invitations {
        uuid id PK
        uuid meeting_id FK
        citext email
        string response
        string attendance
        timestamp revoked_at
    }
    meetings ||--o{ meeting_participants : "thành viên nội bộ"
    users ||--o{ meeting_participants : "tham gia"
    meetings ||--o{ meeting_guest_invitations : "mời khách ngoài"
```
- **`meeting_participants`**: Hai unique partial index bảo vệ dữ liệu: mỗi user chỉ xuất hiện 1 lần khi `assignment_status = 'Current'`, và mỗi cuộc họp chỉ có **đúng 1 Chair** (`ux_current_meeting_chair`); gỡ người chỉ đổi trạng thái sang `Removed` + ghi `removed_at`/`removed_by_id` để giữ lịch sử RSVP & điểm danh.
- **`meeting_guest_invitations`**: Tách hẳn khỏi `users` và `meeting_participants`; unique `(meeting_id, email)` khi `revoked_at IS NULL`, có cột `attendance_version` riêng phục vụ optimistic lock lúc điểm danh.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **RSVP khác Điểm danh khác Vào phòng**: RSVP là xác nhận trước (chỉ đổi lịch cá nhân), vào phòng LiveKit không tự đánh dấu `Present`, chỉ Secretary bấm điểm danh mới ghi nhận chính thức.
- **Gỡ giữa cuộc họp**: Khi remove participant/revoke guest, `ParticipantService` đồng thời xoá Presenter ở `AgendaItem`, đóng `SpeakingRequest` đang mở và đẩy event thu hồi quyền phòng họp.

---

## FE-07 — Personal Document Library & Meeting Document Management

1. **Tóm tắt**: Quản lý kho tài liệu cá nhân (thư mục tối đa 5 cấp, tệp PDF/DOCX/XLSX) và gắn, xem, tải, góp ý, xác nhận đã đọc tài liệu trong phạm vi từng cuộc họp kèm watermark bảo mật và mã hoá lúc lưu.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  U["Upload / Chọn từ Kho cá nhân"] --> V["Validate PDF/DOCX/XLSX (<=10MB, <=10 tệp/100MB)"]
  V --> S["StoredFileWriter: mã hoá AES-256-GCM & ghi SeaweedFS"]
  S --> M["Gắn vào Cuộc họp / Mục nghị sự / Biểu quyết"]
  M --> R["Xem trực tuyến (phủ Watermark tên/email/giờ) & Góp ý (UC-38)"]
  M --> D["Tải về bản sao có Watermark (trừ họp Mật & Guest Nội bộ)"]
  M --> C["Xác nhận đọc trang cuối (UC-42)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-35a, UC-35b | Xem danh sách, đọc & tải tài liệu họp | Mọi người xem được họp (kể cả Guest) | Họp Mật: chỉ xem online (audit); Guest họp Nội bộ: cấm tải; tài liệu Vote Nháp: chỉ Chair/Secretary |
| UC-36a, UC-36b | Thêm từ kho/máy & gắn vào Agenda Item | Chair, Secretary | Trước khi họp Ended/Cancelled; upload máy tự lưu thêm vào Kho cá nhân |
| UC-36c, UC-36d | Gỡ khỏi cuộc họp / gỡ liên kết Agenda Item | Chair, Secretary | Trước khi họp Ended/Cancelled; gỡ khỏi họp giữ lại comment như history |
| UC-37, UC-37a | Xem Kho cá nhân / Kho tài khoản bị khoá | Chủ sở hữu / System Admin (UC-37a) | UC-37a chỉ đọc tài khoản Deactivated, ẩn tài liệu họp Mật, mọi lần đọc ghi audit |
| UC-38 | Góp ý tài liệu họp (kèm trang PDF, reply 1 cấp) | Mọi người xem được họp (kể cả Guest) | Ghi đến trước khi họp Ended/Cancelled; sau Ended chỉ đọc |
| UC-39, UC-40a–c | Upload, xoá, đổi tên, di chuyển tài liệu cá nhân | Chủ sở hữu (internal user) | Xoá ở kho cá nhân không gỡ tài liệu đã gắn vào cuộc họp |
| UC-41a–d | Tạo, đổi tên, di chuyển, xoá thư mục cá nhân | Chủ sở hữu (internal user) | Tối đa 5 cấp, không chuyển vào chính nó/thư mục con, chỉ xoá thư mục rỗng |
| UC-42 | Xác nhận đã đọc tài liệu Biểu quyết | Cử tri hợp lệ (kể cả Guest) | Họp InProgress, Vote đang Open, đã cuộn tới trang cuối PDF |

4. **BR cốt lõi phải nhớ**:
- **Không phiên bản file & Định dạng (`BR-068`, `BR-069`, ADR-0102)**: File tải lên không sửa nội dung gốc; nhận **PDF, DOCX và XLSX** (kiểm magic bytes/OPC XML, chặn `.xls`, `.xlsm`, `.xlsb`, `.xltx`); FE đọc XLSX thành bảng bằng `jszip` (chỉ giá trị đã lưu).
- **Watermark & Mã hoá lúc lưu (ADR-0103, ADR-0105, ADR-0111)**: Mọi tài liệu họp khi xem phủ lớp chữ tên/email/giờ trên trình xem; bản tải về gắn watermark trong tiến trình con (tệp gốc không đổi, lỗi trả `422 MSG487`). Cuộc họp `Secret` trả tệp gốc và chỉ phủ watermark trên trình xem (`MSG488` ngừng dùng; retry `503` sau `2, 4, 8s`). File trên SeaweedFS mã hoá **AES-256-GCM theo khối 64 KiB**.
- **Tài liệu họp tách biệt Kho cá nhân**: Gỡ khỏi cuộc họp không xoá ở kho cá nhân và ngược lại; thêm lại cùng file không khôi phục góp ý cũ (`BR-074`, `BR-075`, `BR-076`).
- **Độc lập sau khi kết thúc**: Tài liệu và góp ý chuyển sang chỉ đọc khi cuộc họp Ended (`BR-080`); chỉ Chair/Secretary thêm/gỡ/gắn link trước khi kết thúc (`BR-070`, `BR-071`).
- **Chính sách tải & Audit**: Họp Mật cấm tải với mọi vai trò và audit mọi lượt xem; họp Nội bộ audit lượt tải và cấm Guest tải (`BR-010`, `BR-081`, `BR-055`).
- **Riêng tư kho cá nhân**: Tài khoản khác hỏi tài liệu/thư mục luôn trả 404/MSG175 (`BR-083`); thư mục tối đa 5 cấp và chỉ xoá khi rỗng (`BR-084`); Admin đọc kho tài khoản khoá phải audit và giấu họp Mật (`BR-085`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `PersonalLibraryEndpoints.cs` (`/api/documents`, `/api/folders`, `/api/users/{userId}/library`); `MeetingDocumentEndpoints.cs` (`/api/meetings/{meetingId}/documents`, `.../agenda/{agendaItemId}/documents`); `DocumentCommentEndpoints.cs` (`/api/meetings/{meetingId}/documents/{meetingDocumentId}/comments`); `VoteEndpoints.cs` (`.../read-confirmation`) |
| `Service (Application)` | `MeetingDocumentService`, `PersonalLibraryService`, `DocumentCommentService`, `StoredFileWriter`, `MeetingDocumentAttacher`; lưu trữ SeaweedFS (`IFileStorage`), đếm trang PDF bằng child process `PdfPageCounter`, khoá giao dịch `ReadCommitted`, đẩy sự kiện `documentsChanged`/`commentsChanged` qua `MeetingHub` |
| `Rules & Entity (Domain)` | `DocumentFileRules`, `MeetingReadPolicy`, `ParticipantRules`, `GuestAccessRules`; Entity: `Document`, `Folder`, `StoredFile`, `MeetingDocument`, `MeetingDocumentAgendaItem`, `DocumentComment`, `DocumentReadConfirmation` |
| `Frontend` | `features/documents/` (`DocumentsPage`, `UserLibraryPage`, `DocumentsPanel`, `DocumentViewerPage`, `LibraryViewerPage`, `CommentsPanel`, `DocumentOverlayProvider`, `AddDocumentsDialog`, `LibraryDialogs`); `features/uploads/` (`UploadsProvider`, `UploadTray`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    stored_files {
        uuid id PK
        string storage_key UK
        int page_count
        timestamp purged_at
    }
    folders {
        uuid id PK
        uuid owner_id FK
        uuid parent_id FK
        uuid meeting_id FK
        string name
    }
    documents {
        uuid id PK
        uuid owner_id FK
        uuid folder_id FK
        uuid stored_file_id FK
        string file_name
    }
    meeting_documents {
        uuid id PK
        uuid meeting_id FK
        uuid stored_file_id FK
        uuid document_id FK
        timestamp removed_at
    }
    meeting_document_agenda_items {
        uuid meeting_document_id PK
        uuid agenda_item_id PK
    }
    document_comments {
        uuid id PK
        uuid meeting_document_id FK
        uuid parent_comment_id FK
        uuid author_id FK
        uuid guest_invitation_id FK
        int page_number
    }
    document_read_confirmations {
        uuid id PK
        uuid meeting_document_id FK
        uuid user_id FK
        uuid guest_invitation_id FK
    }
    stored_files ||--o{ documents : "tham chiếu"
    stored_files ||--o{ meeting_documents : "tham chiếu"
    folders |o--o{ folders : "tối đa 5 cấp"
    folders |o--o{ documents : "chứa"
    documents |o--o{ meeting_documents : "nguồn tuỳ chọn"
    meeting_documents ||--o{ meeting_document_agenda_items : "gắn mục nghị sự"
    meeting_documents ||--o{ document_comments : "góp ý"
    document_comments |o--o{ document_comments : "trả lời 1 cấp"
    meeting_documents ||--o{ document_read_confirmations : "xác nhận đọc"
```
- **Tách byte file khỏi ngữ cảnh**: File vật lý nằm trên **SeaweedFS** (`storage_key` trong `stored_files`), còn `documents` (kho cá nhân) và `meeting_documents` (cuộc họp) chỉ giữ tham chiếu — nên xoá một bên không xoá bên kia.
- **Lịch sử & đọc**: Gỡ tài liệu họp chỉ ghi `removed_at` (nên giữ được `document_comments`); tác giả comment và `document_read_confirmations` đều bị DB check đúng 1 người (`user` XOR `guest_invitation`).

7. **Điểm hay bị hỏi / Dễ nhầm**:
- UC-36a/UC-39 giới hạn hiện hành trong code và UC Spec đều là **10 tệp / 100 MB tổng / 10 MB mỗi tệp** (đã cập nhật từ 50 MB/200 MB), kiểm tra định dạng thực chất bằng magic bytes/OPC XML chứ không tin đuôi file.
- Giao diện xác nhận đã đọc (UC-42) nằm trong luồng xem tài liệu (`DocumentViewerPage`), nhưng endpoint xử lý nằm ở `VoteEndpoints.cs`.

---

## FE-08 — Online Meeting Room Management

1. **Tóm tắt**: Vận hành phòng họp trực tuyến trên nền tảng LiveKit kèm tiền sảnh kiểm tra thiết bị, điều phối mic/camera/chia sẻ màn hình, chat tạm thời, Picture-in-Picture, đăng ký phát biểu và ghi chú cuộc họp.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  L["Tiền sảnh PreJoin (test mic/cam, Guest tick thông báo ghi âm)"] --> J["POST /call/join lấy LiveKit Token"]
  J --> R["Vào RoomView: Audio/Video/ScreenShare/Chat"]
  R --> S["Giơ tay phát biểu (Queued -> Invited -> Speaking -> Finished)"]
  R --> M["Chủ toạ tắt mic người khác (one-way) / mời phát biểu"]
  W["LiveKit Webhook + CallRoomJanitor (30s)"] --> DB["Đồng bộ CallSession & đóng phòng khi End"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-43 | Kiểm tra thiết bị ở tiền sảnh & vào phòng | Participant hiện hành, Guest hợp lệ (<50 người) | Họp Online/Hybrid đang InProgress; Guest phải xác nhận thông báo ghi âm (audit) |
| UC-44 | Rời phòng họp trực tuyến | Mọi người đang trong phòng | Không đổi trạng thái họp/điểm danh/phiếu bầu; kết nối tab mới tự đá tab cũ |
| UC-45a–d | Bật/tắt mic, cam, chia sẻ màn hình, chọn thiết bị | Mọi người trong phòng / tiền sảnh | Chỉ 1 người share màn hình tại 1 thời điểm; mic bật đồng thời kích hoạt ghi câu nói |
| UC-46 | Xem danh sách người đang trong phòng | Mọi người trong phòng | Hiển thị theo vai trò (Chair, Secretary, Member, Guest), không tính là điểm danh |
| UC-47 | Tắt micro của người khác | Chair hiện hành | Chỉ tắt một chiều, người bị tắt tự bật lại được; không hỗ trợ bật mic hộ hay đuổi khỏi phòng |
| UC-48 | Nhắn tin chat trong phòng | Mọi người trong phòng | Tối đa 1.000 ký tự, không lưu DB, mất khi đóng phòng |
| UC-49 | Thu nhỏ phòng họp sang cửa sổ nổi (PiP) | Mọi người trong phòng | Dùng chung 1 kết nối LiveKit, không tạo phiên tham gia thứ hai |
| UC-50 | Giơ tay, hạ tay & điều phối lượt phát biểu | Mọi người trong phòng (giơ/hạ); Chair (mời, xếp thứ tự, từ chối, đóng lượt) | Họp InProgress & đang trong phòng; mỗi người tối đa 1 yêu cầu mở, tối đa 1 người giữ lượt |

4. **BR cốt lõi phải nhớ**:
- **Quyền vào phòng chặt chẽ**: Chỉ Participant trong danh sách hoặc Guest hợp lệ được vào; người tạo hoặc người duyệt họp nếu không tham gia sẽ bị từ chối (`BR-100`).
- **Tách biệt với điểm danh**: Rời phòng hoặc mất kết nối không làm thay đổi trạng thái cuộc họp, danh sách, vai trò hay kết quả điểm danh (`BR-101`).
- **Điều hành phòng & Chat**: Chỉ Chair tắt mic người khác một chiều (`BR-102`); tin nhắn chat trong phòng không được lưu trữ (`BR-103`).
- **Hàng đợi phát biểu**: Mỗi người có tối đa 1 yêu cầu đang mở (`BR-104`); chỉ Chair sắp xếp, mời, từ chối và đóng lượt (`BR-105`); lịch sử lượt phát biểu lưu theo cuộc họp, không phải task (`BR-106`).
- **Ghi chú cuộc họp**: Chỉ Secretary ghi chú (từ InProgress tới trước khi tạo bản nháp biên bản), Chair chỉ đọc, người khác không thấy (`BR-134`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `CallEndpoints.cs` (`GET /api/meetings/{id}/call/`, `POST .../join`, `POST .../participants/{identity}/mute`, `POST /api/livekit/webhook`); `SpeakingEndpoints.cs` (`GET/POST /api/meetings/{meetingId}/speaking-requests`, `DELETE /{requestId}`, `POST /{requestId}/{move-up,move-down,decline,invite,start,finish}`); `MeetingNoteEndpoints.cs` (`GET/PUT /api/meetings/{meetingId}/notes`) |
| `Service (Application)` | `CallRoomService`, `CallRoomAccessPublisher` (đẩy người bị gỡ khỏi phòng ngay lập tức), `SpeakingService`, `SpeakingMeetingEnd`, `MeetingNoteService`; tích hợp `ILiveKitGateway` + `CallRoomJanitor` (reconcile mỗi 30s), SignalR `MeetingHub` (`speakingChanged`, `speakingInvited`, `notesChanged`), lock row `Meeting` & optimistic concurrency `UpdatedAt` cho ghi chú |
| `Rules & Entity (Domain)` | `CallRoomNames`, `MeetingReadPolicy`, `ParticipantRules`, `GuestAccessRules` (Domain) cùng `CallRoomRules`, `SpeakingRules`, `MeetingNoteRules` (Application); Entity: `CallSession`, `CallParticipant`, `SpeakingRequest`, `MeetingNote` |
| `Frontend` | `features/calls/room/` (`MeetingRoomPage`, `RoomView`, `devices`, `pipWindow`); `features/speaking/` (`SpeakingPanel`, `useSpeaking`, `useRaisedHandAlerts`); `features/notes/` (`NotesPanel`, `noteDrafts`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    meetings {
        uuid id PK
        string status
        string mode
    }
    call_sessions {
        uuid id PK
        uuid meeting_id FK
        string status
        timestamp started_at
        timestamp ended_at
    }
    call_participants {
        uuid id PK
        uuid call_session_id FK
        uuid user_id FK
        uuid guest_session_id FK
        timestamp joined_at
        timestamp left_at
    }
    speaking_requests {
        uuid id PK
        uuid meeting_id FK
        uuid user_id FK
        uuid guest_invitation_id FK
        int queue_position
        string status
    }
    meetings ||--o{ call_sessions : "mở phòng họp"
    call_sessions ||--o{ call_participants : "lượt vào phòng"
    meetings ||--o{ speaking_requests : "hàng đợi phát biểu"
```
- **`call_sessions` & `call_participants`**: Mỗi cuộc họp chỉ mở tối đa **1 phòng `Active`**; mỗi người (`user_id` XOR `guest_session_id`) chỉ giữ tối đa **1 lượt đang mở** (`left_at IS NULL`) trong một phiên gọi.
- **`speaking_requests`**: Check đúng 1 người giơ tay (`user_id` XOR `guest_invitation_id`), unique partial index chặn mỗi người gửi quá 1 yêu cầu mở (`Queued`/`Invited`/`Speaking`) và chặn có quá 1 người đang giữ lượt (`Invited`/`Speaking`).
- **Tin nhắn chat trong phòng không có bảng DB** (`BR-103`).

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Bị loại giữa cuộc họp**: Khi bị xoá khỏi danh sách hoặc huỷ mời Guest, `CallRoomAccessPublisher` ép LiveKit đá khỏi phòng trong ~2 giây (không chờ 30s của `CallRoomJanitor`) và đóng luôn yêu cầu phát biểu đang mở.
- **Ghi lời trên điện thoại & F5**: Bỏ ràng buộc `deviceId 'default'` để iPhone/mobile ghi được lời; F5 vào phòng tự lấy lại khoá mic của chính tab đó; thanh mic nổi (`mic-dock`) tự chừa đáy trên Lịch và danh sách.
- **Một nút Kết thúc (BF-02)**: Luồng kết thúc cuộc họp hợp nhất về một nút End duy nhất.

---

## FE-09 — Meeting Recording

1. **Tóm tắt**: Ghi âm cuộc họp theo hình thức tổ chức (mic phòng cho họp trực tiếp/Hybrid, thu từng câu theo micro cho Online/Hybrid, trộn bản ghi tổng hợp sau họp) và quản lý phát lại, tải MP3, xoá, lưu trữ 180 ngày.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  M["Hình thức họp (InPerson / Hybrid / Online)"] -->|"InPerson & Hybrid"| RM["Mic phòng: stream WAV 16kHz theo part -> gộp Recording"]
  M -->|"InPerson"| UP["Upload file audio ngoài (chỉ InPerson)"]
  M -->|"Online & Hybrid"| SC["Mic cá nhân: gửi từng câu SpeechClip -> Python Worker"]
  RM --> TR["TranscriptionWorker gỡ băng & gộp CombinedRecordingWorker"]
  SC --> TR
  TR --> RET["Nghe/Tải MP3 (trừ Mật) & tự xoá sau 180 ngày"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-51a, UC-51b | Xem danh sách & nghe lại bản ghi / câu nói | Chair, Secretary, Participant hiện hành | Không lộ cho Guest/người tạo/người duyệt ngoài roster; câu bị loại chỉ Chair/Secretary nghe & đọc được |
| UC-51c | Tải bản ghi hoặc xuất bản gỡ băng | Chair, Secretary hiện hành | Cấm tuyệt đối với cuộc họp Mật; file tải về luôn chuyển sang định dạng MP3 |
| UC-52a, UC-52d | Bật/tắt mic phòng (take) & xoá từng take | Secretary hiện hành | Chỉ InPerson/Hybrid đang InProgress; take đầu phải xác nhận thông báo ghi âm; chỉ xoá take khi có >= 2 take |
| UC-52c | Tải lên tệp âm thanh từ ngoài | Secretary hiện hành | Chỉ áp dụng cho cuộc họp InPerson (InProgress hoặc Ended), phải xác nhận consent |
| UC-52e | Xoá vĩnh viễn bản ghi (audio + transcript) | Secretary hiện hành | Bản ghi ở trạng thái Available (không xoá khi take đang ghi); giữ lại audit log |
| UC-53 | Xem, nghe và xoá câu nói từ micro của mình | Participant hiện hành, Guest (chỉ câu của mình) | Guest chỉ truy cập trong phiên họp; Secretary có quyền sửa chữ/xoá mọi câu, Chair/Secretary loại câu khỏi biên bản |

4. **BR cốt lõi phải nhớ**:
- **Cách ghi âm theo chế độ họp**: Online chỉ ghi theo micro từng người (`SpeechClip`); InPerson ghi mic phòng hoặc upload file; Hybrid bắt buộc ghi mic phòng trực tiếp kèm mic người họp online (`BR-107`).
- **Quyền quản lý & đồng thuận**: Chỉ Secretary bật/tắt mic phòng, upload, xoá take hoặc xoá bản ghi (`BR-108`); lần ghi đầu tiên phải xác nhận đã thông báo người dự và lưu mục đích (`BR-109`).
- **Lưu trữ 180 ngày**: Bản ghi, bản gỡ băng và các câu nói tự động xoá sau 180 ngày tính từ lượt ghi đầu tiên; các lượt sau không gia hạn (`BR-110`).
- **Phân quyền nghe, tải & loại câu**: Thành viên tham gia được nghe (`BR-111`); chỉ Chair/Secretary được tải MP3/xuất text và bị chặn ở họp Mật (`BR-112`); câu bị loại cần lý do (`Leak`/`Other`) và chỉ Chair/Secretary đọc được (`BR-114`).
- **Xử lý nội bộ & Mã hoá lúc lưu (`BR-121`, `BR-122`, ADR-0105)**: Audio xử lý hoàn toàn nội bộ và mã hoá trên SeaweedFS bằng **AES-256-CTR** (seek/tua được khi phát lại); nghe bản ghi cuộc họp `Secret` ghi nhận audit log (`SCRUM-290`); bản ghi tổng hợp chỉ để nghe/tải, không tạo transcript riêng.
- **Nhật ký & Đồng bộ thời gian mic**: Báo một lần cho người dự khi Thư ký bật mic phòng thu âm; bù lệch đồng hồ máy người nói (`sentAt`) và tính giờ câu lùi từ mẫu mới nhất; thời lượng từng người nói tính theo tổng thời lượng câu; log câu bị bỏ/từ chối (không ghi nội dung).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `RecordingEndpoints.cs` (`/api/meetings/{meetingId}/recordings`, `.../takes`, `/api/recordings/{recordingId}/{playback,download,audio,complete,parts/{part},takes/{take}}`); `SpeechClipEndpoints.cs` (`/api/meetings/{meetingId}/speech-clips`, `.../speech-clips.txt`, `/api/speech-clips/{clipId}/{text,exclusion,playback,audio}`) |
| `Service (Application)` | `RecordingService`, `RoomTakeService`, `SpeechClipService` (dùng `SpeechClipGate` giới hạn 2 slot song song tới worker), `CombinedRecordingService`; hỗ trợ ký URL ngắn hạn cho `<audio>`, `ffmpeg` (`IAudioTranscoder`) xuất MP3 on-the-fly, worker nền `CombinedRecordingWorker` (30s) & `RecordingRetentionWorker` (15 phút), SignalR `speechChanged` |
| `Rules & Entity (Domain)` | `SpeechClipRules`, `SpeechClipFold`, `SpeechClipPeaks`, `ParticipantRules` (Domain) cùng `RecordingRules`, `CombinedRecordingRules` (Application); Entity: `Recording`, `SpeechClip`, `Transcript`, `TranscriptSegment`, `TranscriptSpeaker` |
| `Frontend` | `features/recordings/` (`RecordingsPanel`, `RecorderCard`, `RoomMicProvider`, `useRoomRecorder`, `ConsentDialog`, `PlayerBar`, `TranscriptView`, `SpokenWords`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    meetings {
        uuid id PK
        string mode
    }
    recordings {
        uuid id PK
        uuid meeting_id FK
        string source
        string status
        jsonb takes
        timestamp consent_obtained_at
        timestamp retain_until
        timestamp deleted_at
    }
    speech_clips {
        uuid id PK
        uuid meeting_id FK
        uuid speaker_id FK
        uuid guest_invitation_id FK
        string client_clip_id
        int duration_ms
        jsonb segments
        timestamp excluded_at
    }
    meetings ||--o{ recordings : "bản ghi phòng / upload / combined"
    meetings ||--o{ speech_clips : "câu nói từng mic"
```
- **`recordings`**: Unique partial index `ix_recordings_one_open_take` đảm bảo tối đa 1 phiên `BrowserCapture` đang `Pending`; giữ 4 cột chứng từ NĐ 13/2023 (`consent_obtained_at`, `consent_purpose`, `retain_until`, `deleted_at`) ngay cả sau khi xoá file audio.
- **`speech_clips`**: Check `duration_ms > 0` và `speaker_id` XOR `guest_invitation_id`; unique theo `(meeting_id, speaker/guest, client_clip_id)` chống gửi trùng khi rớt mạng; bị loại chỉ đánh dấu `excluded_at`, còn xoá hẳn mới mất file.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Họp Hybrid không cho upload file audio**: Bắt buộc ghi trực tiếp qua mic phòng để khớp đồng hồ thời gian thực khi trộn `CombinedRecording` với các `SpeechClip` từ xa.
- **Xoá bản ghi / hết hạn 180 ngày**: File audio và toàn bộ `Transcript` bị xoá vật lý, nhưng dòng `Recording` chuyển sang `Deleted` kèm audit log để chứng minh bản ghi từng tồn tại và đã được xoá đúng quy định.

---

## FE-10 — Transcription, Speaker Identification & Meeting Summary

1. **Tóm tắt**: Chuyển giọng nói thành văn bản (room recording & per-mic speech clips), gợi ý/gán người nói bằng Voice ID có đồng thuận sinh trắc học, và tạo/duyệt dự thảo nội dung cuộc họp bằng LLM nội bộ.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
  A["Audio / Mic"] --> B["Speech Worker (Gipformer)"]
  B --> C["Transcript + Voice ID Match"]
  C --> D["Secretary gán tên và sửa chữ"]
  E["Meeting Ended"] --> F["SummaryWorker + Local LLM"]
  D --> F
  F --> G["Dự thảo 3 mục (I-III)"]
  G --> H["Chair hoặc Secretary review"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-54a/b | Xem & xuất `.txt` transcript / speech clips | `54a`: Chair, Secretary, Participant; `54b`: Chair, Secretary | Transcript `Completed` (54b cấm cuộc họp Secret; Guest chỉ xem câu mic của mình) |
| UC-55a/b | Sửa text & gán tên theo voice hoặc từng câu | Secretary | Gợi ý Voice ID chỉ Secretary thấy; chỉ gán người trong roster hoặc Guest hợp lệ |
| UC-55c/d | Loại/khôi phục câu hoặc xoá hẳn câu mic | `55c`: Chair, Secretary; `55d`: Secretary (hoặc Speaker ở UC-53) | Loại giữ nguyên dữ liệu (chỉ 2 officer thấy); xoá mất cả text lẫn audio |
| UC-56a..f | Quản lý Voice ID cá nhân (consent, thu/nghe/xoá, rút) | Mọi internal user | Tối đa 5 mẫu tự thu; rút đồng thuận xoá sạch mẫu, gợi ý và tên máy tự điền |
| UC-57a..d | Thu hộ, nghe, xoá giọng mẫu ngoài cuộc họp | Người có capability `VoiceCollector` | Target active, xác nhận đồng ý thay dùng nhận giọng **ngay** (tạm 30 ngày, `ADR-0110`), tối đa 5 mẫu; chính chủ xác nhận (`MSG489`) hoặc từ chối (`MSG490`) |
| UC-58..61 | Tạo/tạo lại, xem, sửa, duyệt dự thảo AI 3 mục | Chair, Secretary tạo/sửa/duyệt; người khác chỉ xem sau review | Meeting `Ended` và có >= 1 câu thoại; lưu `ai_input` (mã hoá, `ADR-0109`); Chair/Secretary xem *Hồ sơ đã dùng* (`ADR-0112`); AI không nhận tên tài liệu |

4. **BR cốt lõi phải nhớ**:
- **Không lộ dữ liệu ra ngoài (`BR-121`, `BR-129`)**: Audio, Voice ID và bản gỡ băng chỉ xử lý tại speech worker và LLM nội bộ.
- **Voice ID tách biệt & rút đồng thuận triệt để (`BR-116`, `BR-117`, `BR-124`)**: Đồng thuận riêng với ghi âm; rút đồng thuận hoặc khoá tài khoản xoá hết mẫu giọng, gợi ý và tên máy tự điền (tên Thư ký gán vẫn giữ).
- **Tự điền vs gợi ý (`BR-120`, `BR-123`, `BR-124`)**: Chỉ đối chiếu người đã đồng ý trong danh sách cuộc họp (không Guest); notice >= `1.2` mới tự điền khi khớp chắc.
- **Giữ chỉnh tay khi chạy lại (`BR-125`, `BR-154`)**: Re-transcribe mang theo chữ đã sửa, tên Thư ký gán và câu chuyển voice; phần không khớp chỉ ghi vết audit log.
- **AI viết dự thảo trung thực (`BR-126`, `BR-127`, `BR-128`)**: Chỉ tạo khi `Ended` và có lời thoại; AI không viết điểm danh hay kết quả biểu quyết (copy thẳng từ closed votes).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `TranscriptEndpoints.cs` (`/api/recordings/{id}/transcript`, `/speakers/{label}`, `/transcribe`, `/transcript.txt`, `/api/transcript-segments/{id}`), `SpeechClipEndpoints.cs` (`/api/meetings/{id}/speech-clips`), `VoiceIdEndpoints.cs` (`/api/me/voice`, `/api/users/{id}/voice-collection`), `SummaryEndpoints.cs` (`/api/meetings/{id}/summary`, `/review`) |
| `Service (Application)` | `TranscriptionService` + `TranscriptionWorker`, `SpeechClipService` (`SpeechClipGate`), `VoiceIdService` + `VoiceCollectionService` + `VoiceIdRetentionService` (`VoiceIdRetentionWorker`), `SummaryService` + `SummaryWorker` + `SummaryWriter` + `DeadlineGrounding` (AES-256-GCM cho voiceprint, `SpeakerMatcher` so khớp cosine, `SummaryWriter` cắt transcript theo agenda viết đoạn văn phần II — ADR-0100, lưu `ai_input` mã hoá — ADR-0109) |
| `Rules & Entity (Domain)` | `TranscriptRules`, `TranscriptCarry`, `ShortLineRules`, `VoiceIdRules`, `SummaryLimits`; entities `Transcript`, `TranscriptSegment`, `TranscriptSpeaker`, `SpeechClip`, `VoiceConsent`, `VoiceSample`, `MeetingSummary` |
| `Frontend` | `features/recordings/` (`TranscriptView`, `SpeakerList`, `SpokenWords`), `features/speech/` (`SpeechPanel`, `SpeechTimeline`, `useMicCapture`), `features/voice/` (`VoicePage`, `VoiceEnrol`, `PersonVoiceCollection`, `VoiceConfirmation`, `SampleExpiry`), `features/minutes/` (`OutlineSections`, `NameVoicesSheet`, `AiInputFacts`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    recordings {
        uuid id PK
        uuid meeting_id FK
    }
    transcripts {
        uuid id PK
        uuid recording_id UK
        string status
    }
    transcript_segments {
        uuid id PK
        uuid transcript_id FK
        int position
        string text
        string speaker_label
    }
    transcript_speakers {
        uuid id PK
        uuid transcript_id FK
        string label
        uuid suggested_user_id FK
        uuid assigned_user_id FK
        uuid assigned_guest_id FK
    }
    voice_consents {
        uuid id PK
        uuid user_id FK
        string notice_version
        timestamp withdrawn_at
    }
    voice_samples {
        uuid id PK
        uuid user_id FK
        uuid consent_id FK
        uuid collected_by_id FK
        bytea ciphertext
    }
    meeting_summaries {
        uuid id PK
        uuid meeting_id UK
        string status
        jsonb content
        uuid reviewed_by_id FK
    }
    recordings ||--o| transcripts : "tối đa 1 bản gỡ băng"
    transcripts ||--o{ transcript_segments : "gồm các câu"
    transcripts ||--o{ transcript_speakers : "nhãn người nói"
    voice_consents ||--o{ voice_samples : "bảo trợ mẫu giọng"
```
- **Cách ly sinh trắc học (`voice_consents` & `voice_samples`)**: Mỗi người tối đa 1 `voice_consents` còn hiệu lực (`withdrawn_at IS NULL`); rút consent giữ lại dòng này nhưng `Cascade` xoá sạch `voice_samples` (bảng **duy nhất** được phép chứa vector giọng mã hoá AES-256-GCM; `DatabaseModelTests` chặn rò sang bảng khác).
- **`transcripts` & `meeting_summaries`**: Tối đa 1 transcript mỗi `recording_id` và tối đa 1 `meeting_summaries` mỗi `meeting_id`; sửa text ở `transcript_segments` tự xoá `word_starts_ms`/`word_confidence`.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Voice ID — Thu hộ dùng ngay & Thời hạn lưu trữ (ADR-0107, ADR-0110)**: Notice hiện hành là **`1.7`**, tối đa **5** mẫu thu hộ (`MaxProxySamples = 5`), chỉ `VoiceCollector` thu ngoài cuộc họp. Mẫu thu hộ được dùng nhận giọng **ngay lập tức** (`onBehalf`), nhưng chính chủ phải xác nhận trong **30 ngày** (`MSG489` / từ chối `MSG490`), quá hạn tự xoá cả gợi ý & tên máy đã điền. Mọi mẫu giọng lưu tối đa **6 tháng** (`VoiceIdRetentionWorker` báo trước 14 ngày rồi xoá theo Luật 91/2025/QH15 & NĐ 356/2025/NĐ-CP).
- **Gỡ băng & Ghép người nói (ADR-0099, ADR-0108)**: Ẩn chip *"Có thể là…"* trên màn Bản ghi (vẫn giữ/phát câu nghi lọt); danh sách Người nói đổi "lượt" thành **"câu"**; gộp vòng 2 nâng ngưỡng từ `0,8` lên **`0,9`**, **"Người nói N"** chỉ đếm các giọng máy không đặt được tên.
- **Dự thảo AI (ADR-0100, ADR-0109, ADR-0112)**: Phần II viết **mỗi mục một đoạn văn** (bỏ bước đổi tên người nói bằng code); lưu nguyên văn `meeting_summaries.ai_input` (mã hoá) kèm audit `summary.requested`; Chair/Secretary xem *Hồ sơ đã dùng* (`inputFacts`) ở tab Biên bản; AI không nhận tên tài liệu nữa.
- **Combined recording (`BR-122`)**: Bản ghi tổng hợp chỉ để nghe/tải; gọi `POST /transcribe` trả `409 MSG479` vì lời nói đã được gỡ băng ở mic phòng và từng mic riêng. Bảng `ai_provider_settings` cũ đã bỏ theo ADR-0088.

---

## FE-11 — Voting Management

1. **Tóm tắt**: Quản lý vòng đời biểu quyết của cuộc họp từ tạo nháp, gắn tài liệu bắt buộc đọc, mở bỏ phiếu cho nhóm vai trò cố định, ghi nhận phiếu công khai/kín đến đóng kiểm phiếu và chốt kết luận.

2. **Luồng chính (Mermaid)**:
```mermaid
stateDiagram-v2
  [*] --> Draft: Chair hoặc Secretary tạo (Approved/Published/InProgress)
  Draft --> Open: Chair mở (InProgress, tối đa 1 Open)
  Draft --> [*]: Xoá nháp hoặc tự xoá khi Meeting Ended/Cancelled
  Open --> Closed: Chair đóng (InProgress hoặc Ended)
  Closed --> Concluded: Chair chốt Passed / NotPassed / Deferred
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-62a/b | Xem danh sách & chi tiết biểu quyết | Người có quyền xem Meeting (kể cả Guest hợp lệ) | `Draft` chỉ Chair/Secretary thấy; khi `Open` chỉ xem tỷ lệ tham gia, ẩn kết quả từng phương án |
| UC-63 | Tạo / sửa / xoá biểu quyết nháp | Chair, Secretary | Meeting `Approved`, `Published` hoặc `InProgress`; mặc định Public, 3 lựa chọn, 4 vai trò |
| UC-64 | Mở biểu quyết (hoặc mở ngay khi lưu) | Chỉ Chair | Meeting `InProgress`, chưa có vote `Open` khác, >= 1 cử tri hợp lệ |
| UC-65 (+ UC-42) | Xác nhận đọc tài liệu & bỏ phiếu | Chair, Secretary, Member, Guest thuộc danh sách chốt lúc mở | Meeting `InProgress`, vote `Open`, còn quyền truy cập, đã xác nhận đọc hết tài liệu gắn kèm |
| UC-66 | Đóng biểu quyết & kiểm phiếu | Chỉ Chair | Vote `Open`, Meeting `InProgress` hoặc `Ended`; tính % theo tổng phiếu đã bỏ |
| UC-67 | Ghi kết luận (`Passed`/`NotPassed`/`Deferred`) | Chỉ Chair | Vote `Closed`, Meeting `InProgress` hoặc `Ended`; ghi 1 lần duy nhất, không sửa lại |
| UC-68a/b | Gắn/gỡ tài liệu vào biểu quyết nháp | Chair, Secretary | Chỉ khi vote ở `Draft`; nguồn từ Meeting docs, Personal Library hoặc upload mới |

4. **BR cốt lõi phải nhớ**:
- **Thuộc Meeting & tối đa 1 Open (`BR-087`, `BR-090`)**: Biểu quyết không gắn Agenda Item; mỗi cuộc họp chỉ mở 1 vote tại một thời điểm, các nháp còn lại tự xoá khi Meeting kết thúc/huỷ.
- **Chốt danh sách cử tri khi mở (`BR-091`)**: Cố định theo vai trò đã chọn và quyền đọc lúc mở, không phụ thuộc điểm danh và không đổi nếu vai trò đổi sau đó.
- **Đọc đủ tài liệu mới được bỏ phiếu (`BR-094`, `BR-095`)**: Phải xác nhận cuộn tới trang cuối từng tài liệu đính kèm còn trong cuộc họp trước khi `Cast`.
- **Bỏ phiếu kín ở tầng dữ liệu (`BR-096`, `BR-097`)**: Secret vote chỉ lưu `VoteReceipt` (chống bỏ 2 lần) và tăng counter, tuyệt đối không lưu `VoteChoice` gắn cử tri với phương án.
- **Kết thúc họp không đóng vote & không suy kết luận (`BR-026`, `BR-098`, `BR-099`)**: Sau khi `Ended`, Chair vẫn đóng vote và tự quyết kết luận (hệ thống không suy từ đa số phiếu).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `VoteEndpoints.cs` (`/api/meetings/{id}/votes`, `/open`, `/ballots`, `/close`, `/conclusion`, `/documents`, `/documents/from-library`, `/documents/upload`, `/api/meetings/{id}/documents/{docId}/read-confirmation`) |
| `Service (Application)` | `VoteService`, `VoteMeetingEnd` (lock theo thứ tự `Meeting -> User -> Vote`, bắt `UniqueConflictException` cho 1 Open vote và chống double-vote, phiếu không sửa/rút, push SignalR qua `IVoteChangePublisher`) |
| `Rules & Entity (Domain)` | `VoteRules`, `VotesRuleTypes`; entities `VotingSession`, `VotingOption`, `VoteEligibleVoter`, `VoteDocument`, `DocumentReadConfirmation`, `VoteReceipt`, `VoteChoice` |
| `Frontend` | `features/votes/` (`VotingPanel` dùng chung cho tab chi tiết & room panel, `VoteDialog`, `ReadConfirmButton`, `VoteOpenedNotice`, `useVotes`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    voting_sessions {
        uuid id PK
        uuid meeting_id FK
        string status
        bool is_anonymous
        string conclusion
    }
    voting_options {
        uuid id PK
        uuid voting_session_id FK
        int position
        string label
        int ballot_count
    }
    vote_eligible_voters {
        uuid id PK
        uuid voting_session_id FK
        uuid user_id FK
        uuid guest_invitation_id FK
    }
    vote_documents {
        uuid voting_session_id PK
        uuid meeting_document_id PK
    }
    document_read_confirmations {
        uuid id PK
        uuid meeting_document_id FK
        uuid user_id FK
        uuid guest_invitation_id FK
    }
    vote_receipts {
        uuid id PK
        uuid voting_session_id FK
        uuid voter_id FK
        uuid guest_invitation_id FK
    }
    vote_choices {
        uuid id PK
        uuid voting_session_id FK
        uuid voting_option_id FK
        uuid voter_id FK
        uuid guest_invitation_id FK
    }
    voting_sessions ||--o{ voting_options : "phương án & bộ đếm"
    voting_sessions ||--o{ vote_eligible_voters : "chốt cử tri lúc mở"
    voting_sessions ||--o{ vote_documents : "tài liệu phải đọc"
    voting_sessions ||--o{ vote_receipts : "biên nhận đã bầu"
    voting_sessions ||--o{ vote_choices : "lá phiếu (chỉ Public)"
    voting_options ||--o{ vote_choices : "được chọn"
```
- **Cơ chế bỏ phiếu kín & Mã hoá lúc lưu (`BR-096`, `BR-097`, ADR-0105)**: Khi `is_anonymous = true`, hệ thống **chỉ** ghi `vote_receipts` (ép mỗi cử tri chỉ bầu 1 lần) và cộng `voting_options.ballot_count`, **tuyệt đối không ghi dòng nào vào `vote_choices`** (check `num_nonnulls(voter_id, guest_invitation_id) = 1` cấm lưu dòng vô danh). Phiếu công khai (`vote_choices`) và 7 cột nội dung họp được mã hoá `enc:v1:` (`VoteChoiceSeal` gắn lựa chọn với phiên + người, bỏ FK).
- **Ép quy tắc ở DB**: Unique partial index trên `voting_sessions(meeting_id)` khi `status = 'Open'` đảm bảo tối đa 1 vote đang mở; `document_read_confirmations` gắn theo `meeting_document_id` nên xác nhận đọc 1 lần dùng chung cho mọi Vote gắn cùng tài liệu.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Tài liệu gắn nháp Vote (`BR-079`)**: Tài liệu upload riêng cho `Draft` vote bị ẩn với Member/Guest; chỉ khi vote mở mới hiển thị để cử tri xác nhận đọc.
- **Điểm danh vs Quyền bỏ phiếu (`BR-091`)**: Người bị đánh Vắng mặt trong điểm danh vẫn bỏ phiếu được nếu thuộc vai trò đã chọn lúc mở và còn quyền xem Meeting.

---

## FE-12 — Meeting Minutes & Approval

1. **Tóm tắt**: Tổng hợp biên bản theo mẫu cố định (Mẫu 1.4 Nghị định 30/2020/NĐ-CP) từ hồ sơ cuộc họp và dự thảo AI, hỗ trợ soạn thảo HTML an toàn, gửi duyệt, phê duyệt ban hành ngay, trả lại sửa hoặc lập bản đính chính.

2. **Luồng chính (Mermaid)**:
```mermaid
stateDiagram-v2
  [*] --> Draft: Chair/Secretary tạo từ mẫu (Meeting Ended)
  Draft --> WaitingApproval: Secretary gửi duyệt
  WaitingApproval --> Rejected: Chair trả lại (có lý do)
  Rejected --> WaitingApproval: Secretary sửa và gửi lại
  WaitingApproval --> Issued: Chair duyệt (Ban hành ngay)
  Issued --> Superseded: Khi bản đính chính được Issued
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-69 | Xem & tải Word/PDF biên bản | Chair, Secretary (mọi bản); internal reader (chỉ `Issued`/`Superseded`) | Guest không xem/tải được; cuộc họp `Secret` cấm tải DOCX/PDF |
| UC-70 | Tạo / tạo lại biên bản từ mẫu cố định | Chair, Secretary | Meeting `Ended`; ghép thông tin họp, ghi chú Thư ký, kết quả vote đóng và Dự thảo AI I–III |
| UC-71 | Sửa nội dung biên bản | Chair, Secretary | Revision ở `Draft` hoặc `Rejected`; kiểm tra optimistic lock theo `UpdatedAt` |
| UC-72 | Gửi duyệt biên bản | Chỉ Secretary | Meeting `Ended`, revision ở `Draft` hoặc `Rejected`; không có thao tác rút lại |
| UC-73 | Phê duyệt & ban hành ngay | Chỉ Chair | Meeting `Ended`, bất kể Thư ký đã gửi duyệt hay chưa (`ADR-0106`); lưu audit `BR-010`, gửi notification + email |
| UC-74 | Trả lại biên bản để sửa | Chỉ Chair | Revision ở `WaitingApproval`; bắt buộc lý do 1..2.000 ký tự |
| UC-75 | Tạo bản đính chính từ bản đã ban hành | Chair, Secretary | Revision đang chọn là `Issued` và chưa có bản đính chính nào chưa ban hành |
| *(Đã drop)* | Ký số / giả lập chữ ký biên bản (former UC-62/63 cũ, SCRUM-37) | — | PO đã loại bỏ khỏi phạm vi ngày 2026-11-14 |

4. **BR cốt lõi phải nhớ**:
- **Một mẫu cố định & Tasks là text thuần (`BR-130`, `BR-133`)**: Chỉ dùng Mẫu 1.4 NĐ 30/2020/NĐ-CP; không quản lý đầu việc, người phụ trách hay hạn hoàn thành.
- **Phân tách quyền xem theo trạng thái (`BR-131`, `BR-139`)**: `Draft`, `WaitingApproval`, `Rejected` chỉ Chủ toạ và Thư ký thấy; người đọc nội bộ khác chỉ thấy bản `Issued`/`Superseded`.
- **Phân vai trình – duyệt & Ban hành sau họp (`BR-135`–`BR-137`, ADR-0106)**: Chỉ Thư ký gửi duyệt; sau khi cuộc họp `Ended`, Chủ toạ có thể duyệt và **ban hành ngay bất cứ lúc nào** (kể cả khi Thư ký chưa gửi duyệt hay ai sửa sau cùng; chưa kết thúc trả `409 MSG426`). Bỏ cột `meeting_minutes.last_edited_by_id` (`DropMinutesLastEditor`). Meeting vẫn giữ trạng thái `Ended`.
- **Bất biến sau ban hành & cơ chế đính chính (`BR-138`)**: Bản `Issued` không sửa được; đính chính tạo `RevisionNumber + 1` kế thừa text cũ (tối đa 1 bản chưa ban hành cùng lúc).
- **Chặn xuất file cuộc họp Mật (`BR-132`)**: Biên bản cuộc họp `Secret` chỉ xem trực tuyến, chặn tải Word/PDF.

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `MinutesEndpoints.cs` (`/api/meetings/{id}/minutes`, `/api/minutes/{id}`, `/submit`, `/approve`, `/reject`, `/corrections`, `/export?format=docx|pdf`) |
| `Service (Application)` | `MinutesService`, `MinutesTemplate` (lock row `Meeting` & `MeetingMinutes`, sanitize HTML allow-list qua `IMinutesRenderer`, optimistic lock `UpdatedAt` ±1ms, xuất DOCX/PDF và xếp hàng email khi ban hành) |
| `Rules & Entity (Domain)` | `MinutesLimits`, `MeetingNoteRules`; entity `MeetingMinutes` (`RevisionNumber`, `SupersedesId`, `BuiltFromDraftAt`, `Status`, `RejectionReason`) |
| `Frontend` | `features/minutes/` (`MinutesPanel`, `MinutesPaper`, `MinutesEditor` lazy-loaded TipTap, `ReturnMinutesDialog`, `AiInputFacts`, `editor/Toolbar`, `editor/FindBar`, `editor/schema`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    meetings {
        uuid id PK
        string status
        string sensitivity
    }
    meeting_minutes {
        uuid id PK
        uuid meeting_id FK
        int revision_number
        uuid supersedes_id FK
        string status
        uuid submitted_by_id FK
        uuid approved_by_id FK
        uuid returned_by_id FK
    }
    meetings ||--o{ meeting_minutes : "các phiên bản biên bản"
    meeting_minutes |o--o| meeting_minutes : "đính chính bản trước"
```
- **`meeting_minutes`**: Unique `(meeting_id, revision_number)`; tạo bản đính chính là thêm dòng mới trỏ `supersedes_id` về bản `Issued` cũ (không bao giờ ghi đè bản đã ban hành); khi bản mới `Issued`, bản cũ chuyển `Superseded`.
- **Không còn bảng chữ ký (`minutes_signatures`)**: Đã xoá bằng migration `DropMinutesSignature` theo quyết định PO 14/11/2026.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- **Dự thảo AI (`MeetingSummary`) vs Biên bản (`MeetingMinutes`)**: Dự thảo AI là nguyên liệu 3 mục I–III (vẫn đổ vào Mẫu 1.4 dù chưa review, kèm cảnh báo nếu chưa review hoặc dự thảo mới hơn biên bản); Biên bản mới có luồng trình duyệt `Secretary -> Chair` và ban hành `Issued`.
- **Đính chính không dựng lại từ mẫu**: Gọi `POST /minutes` (`rebuild=true`) khi đang ở bản đính chính (`SupersedesId != null`) bị chặn (`409 MSG456`), phải sửa trực tiếp trên editor.

---

## FE-13 — Email & In-App Notification

1. **Tóm tắt**: Quản lý thông báo trong ứng dụng theo thời gian thực qua SignalR, nhắc lịch họp trước 15 phút và hàng đợi gửi email (lời mời `.ics`, thay đổi, hủy, nhắc lịch) kèm webhook theo dõi trạng thái giao nhận.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
    A["Sự kiện họp / Nhắc 15p"] --> B["Lưu Notification & Outbox"]
    B --> C["NotificationWorker (5s)"]
    C --> D["SignalR (/hubs/notifications)"]
    B --> E["EmailDeliveryWorker"]
    E --> F["SMTP / Resend + Webhook"]
    D --> G["Mở thông báo: Đánh dấu đọc & Check quyền"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-76 | Xem danh sách & số thông báo chưa đọc | Mọi internal user đang Active | Mở panel không tự đổi trạng thái đã đọc; đẩy realtime khi online |
| UC-77a | Đánh dấu 1 thông báo đã đọc | Chủ sở hữu thông báo | Kiểm tra đúng `UserId` sở hữu (chặn đọc/sửa của người khác) |
| UC-77b | Đánh dấu tất cả đã đọc | Chủ sở hữu thông báo | Cập nhật toàn bộ thông báo chưa đọc của user, kể cả trang chưa tải |
| UC-78 | Mở đối tượng từ thông báo | Chủ sở hữu thông báo | Đánh dấu đọc (lỗi lưu không chặn mở) rồi check lại quyền đọc đích |

4. **BR cốt lõi phải nhớ**:
- **Không tự thông báo cho chính mình**: người thực hiện hành động không nhận in-app notification cho hành động đó (`BR-035`).
- **Thông báo lỗi không hoàn tác nghiệp vụ**: gửi notification/email thất bại không rollback hành động gốc (`BR-032`).
- **Kiểm tra quyền khi mở đích**: chỉ đọc/sửa thông báo của mình (`BR-033`) và luôn re-check quyền trên Meeting/CalendarShare/VoiceSample khi click (`BR-034`).
- **Nhắc lịch trước 15 phút**: quét họp `Published` sắp bắt đầu trong 15 phút để gửi chuông + email cho internal user và email cho Guest chưa bị thu hồi; dời lịch sẽ nhắc lại, người mời trong 15 phút cuối không nhận email nhắc trùng (`BR-155`).
- **Tự động dọn dữ liệu hết hạn**: xóa thông báo đã đọc sau 90 ngày, mọi thông báo sau 180 ngày và thân email đã gửi/lỗi sau 30 ngày (`BR-156`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `NotificationEndpoints.cs` (`GET /api/notifications`, `/unread-count`, `/{id}/target`, `POST /{id}/read`, `/read-all`), `EmailEndpoints.cs` (`POST /api/email/resend/webhook` kiểm chữ ký Svix HMAC-SHA256), `NotificationHub.cs` (`/hubs/notifications`) |
| `Service (Application)` | `NotificationService`, `EmailQueueProcessor`, `MeetingInvitationDispatchProcessor`, `MeetingReminderEmails`, `ResendWebhookReceiver`; dùng DB outbox với `LeaseToken`, `DeduplicationKey`, exponential backoff; chạy qua `NotificationWorker` (5s), `EmailDeliveryWorker` (SMTP/Resend + `.ics`), `DataRetentionWorker` |
| `Rules & Entity (Domain)` | `MeetingInvitationRecipientPolicy`; entities `Notification`, `EmailMessage`, `MeetingInvitationDispatch` |
| `Frontend` | `features/notifications/`: `NotificationsProvider.tsx`, `NotificationBell.tsx`, `NotificationPanel.tsx`, `notificationKinds.ts`, `useNotificationRefresh.ts` |

6. **Bảng DB chính**:
```mermaid
erDiagram
    notifications {
        uuid id PK
        uuid user_id FK
        uuid meeting_id FK
        uuid origin_history_id FK
        string type
        string deduplication_key UK
        timestamp read_at
        timestamp pushed_at
    }
    meeting_invitation_dispatches {
        uuid id PK
        uuid meeting_id FK
        uuid participant_id FK
        uuid guest_invitation_id FK
        uuid email_message_id FK
        string event_kind
        string deduplication_key UK
    }
    email_messages {
        uuid id PK
        uuid meeting_id FK
        string status
        string delivery_state
        string provider_message_id
        string deduplication_key UK
        timestamp lease_expires_at
    }
    email_messages |o--o{ meeting_invitation_dispatches : "xếp hàng gửi thư"
```
- **Chống gửi trùng bằng `deduplication_key`**: Cả 3 bảng dùng `deduplication_key` unique (cộng thêm unique `(origin_history_id, user_id, type)` trên `notifications`) để worker chạy lại không bắn thông báo/email lặp.
- **Outbox có `lease_token` & dọn tự động (`BR-156`)**: `email_messages` giữ trạng thái giao nhận từ Resend webhook (`provider_message_id`, `delivery_state`), còn `DataRetentionWorker` dọn chuông sau 90/180 ngày và thân email sau 30 ngày.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- Guest không có hộp thư trong app nên chỉ nhận email (kể cả nhắc lịch 15 phút), không có `Notification`.
- Mở thông báo không điều hướng trực tiếp theo URL lưu sẵn mà gọi `GET /api/notifications/{id}/target` để server check lại quyền truy cập (`404` nếu đã mất quyền).

---

## FE-14 — Reporting & Statistics

1. **Tóm tắt**: Tổng hợp số liệu thống kê cuộc họp theo kỳ (tối đa 24 tháng), truy vấn động 6 bảng dữ liệu với nhóm/lọc/sắp xếp và xuất file Excel `.xlsx` có ghi nhận audit log.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
    A["Chọn kỳ (<=24 tháng) & bảng"] --> B["Kiểm tra quyền MeetingReadPolicy"]
    B --> C["Tổng hợp chỉ số Header"]
    B --> D["Nhóm, lọc, sắp xếp bảng"]
    C --> E["Hiển thị UI + Hàng Tổng"]
    D --> E
    E --> F["Xuất .xlsx thuần XML"]
    F --> G["Ghi AuditLog (BR-010)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-79a | Xem thống kê & truy vấn bảng báo cáo | Mọi internal user đang Active | Mặc định 12 tháng tới tháng hiện tại; tối đa 24 tháng; từ chối nếu khoảng sai (`MSG463`) hoặc tham số sai (`MSG484`) |
| UC-79b | Xuất báo cáo ra Excel (`.xlsx`) | Mọi internal user đang Active | Xuất đúng bảng đang xem kèm hàng `Tổng` (`bao-cao-<table>_<from>_<to>.xlsx`); bắt buộc ghi audit log trước khi trả file |

4. **BR cốt lõi phải nhớ**:
- **Chỉ dành cho internal user**: mọi tài khoản nội bộ đang Active đều xem và xuất được theo phạm vi đọc của mình; Guest không có quyền (`BR-149`).
- **Lọc quyền đọc từ tầng truy vấn**: chỉ tính các cuộc họp user được phép đọc theo `PlannedStart` (giờ Việt Nam), trạng thái và độ mật hiện tại (`BR-150`).
- **Công thức chỉ số & dữ liệu thiếu**: tỷ lệ có mặt, thời lượng thực tế, thời gian tới khi ban hành biên bản và giờ ghi âm (không cộng bản `Combined`) tính theo công thức chuẩn; cuộc họp thiếu dữ liệu bị loại khỏi mẫu số trung bình (`BR-151`).
- **Bảo mật nội dung cuộc họp**: chỉ số đầu trang chỉ hiện số; bảng truy vấn theo người/cuộc họp chỉ hiện tên người (Guest chỉ hiện tên, không email) hoặc tiêu đề cuộc họp được phép đọc, tuyệt đối không lộ nội dung họp (`BR-152`).
- **Quyền đọc từng bảng con**: biểu quyết nháp và biên bản chưa ban hành chỉ tính cho Chair/Secretary; bản ghi âm chỉ tính cho người thuộc roster cuộc họp (`BR-153`).
- **Audit mọi lượt xuất file**: mọi thao tác xuất Excel đều phải ghi nhận vào `AuditLog` kèm người xuất, bảng, bộ lọc và kỳ báo cáo (`BR-010`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `ReportEndpoints.cs`: `GET /api/reports/meetings`, `GET /api/reports/meetings/export`, `GET /api/reports/query`, `GET /api/reports/query/export` (gắn `Cache-Control: private, no-store`) |
| `Service (Application)` | `ReportService`, `ReportCatalog` (6 bảng: `meetings`, `participants`, `votes`, `documents`, `minutes`, `recordings`), `ReportPeriod`; Infrastructure dùng `MeetingReportXlsx` & `ReportTableXlsx` dựng `.xlsx` thuần XML qua `ZipArchive` giữ nguyên kiểu số |
| `Rules & Entity (Domain)` | `MeetingReadPolicy`; entities `Meeting`, `MeetingParticipant`, `VotingSession`, `MeetingDocument`, `MeetingMinutes`, `Recording` |
| `Frontend` | `features/reports/`: `ReportsPage.tsx`, `reportQuery.ts`, `reportFormat.ts` (route `/mgmt/reports`) |

6. **Bảng DB chính**:
```mermaid
flowchart LR
    SRC["7 bảng nguồn (meetings, meeting_participants, meeting_guest_invitations, voting_sessions, meeting_documents, meeting_minutes, recordings)"] -->|"Đọc chỉ đọc + lọc MeetingReadPolicy"| RPT["ReportService (6 bảng tổng hợp động)"]
    RPT -->|"Xuất .xlsx (UC-79b)"| AUD["audit_log (BR-010)"]
```
- **Không có bảng dữ liệu riêng**: Báo cáo đọc tổng hợp trực tiếp từ 7 bảng nguồn theo phạm vi đọc `MeetingReadPolicy` của chính người đang xem.
- **Ghi `audit_log` bắt buộc khi xuất Excel**: Chỉ khi giao dịch ghi log xuất báo cáo commit thành công thì file `.xlsx` mới được trả về client.

7. **Điểm hay bị hỏi / Dễ nhầm**:
- Ngay cả System Admin cũng chỉ thấy số liệu của các cuộc họp mà mình có quyền đọc theo `MeetingReadPolicy`, không phải toàn bộ dữ liệu hệ thống.
- Khi không có cuộc họp nào đọc được trong kỳ, UI hiện `MSG466`, nhưng xuất Excel vẫn tạo file với số đếm bằng 0 và các mức trung bình là "Chưa có dữ liệu".

---

## FE-15 — Working Calendar & Meeting Time Search

1. **Tóm tắt**: Hiển thị lịch làm việc cá nhân, quản lý chia sẻ lịch rảnh/bận hai mức độ (không lộ nội dung họp), xem tuần lịch được chia sẻ và tìm khung giờ trống chung để tạo cuộc họp nháp.

2. **Luồng chính (Mermaid)**:
```mermaid
flowchart LR
    A["Xin xem (UC-80a) / Chia sẻ (UC-80b)"] --> B["Pending"]
    B -->|"Chấp nhận (UC-80c)"| C["Effective (Level 1 hoặc 2)"]
    B -->|"Từ chối / Rút"| D["Declined / Withdrawn"]
    C -->|"Ngừng / Hết hạn / Mất quyền"| E["Ended / Stopped"]
    C --> F["Xem lịch tuần (UC-81c)"]
    C --> G["Tìm slot trống (UC-81a) & Tạo Draft (UC-81b)"]
```

3. **Bảng UC & Quyền nhanh**:
| UC | Chức năng | Ai được làm | Điều kiện / Trạng thái |
|---|---|---|---|
| UC-80a | Gửi yêu cầu xin xem lịch | User có quyền `MeetingCreator` | Chọn tối đa 365 ngày, Level 1/2; không trùng cặp `Pending`/`Effective` |
| UC-80b | Chia sẻ lịch trực tiếp cho người khác | Mọi internal user Active | Luôn chia sẻ ở Level 1 cho người nhận có quyền `MeetingCreator` |
| UC-80c | Phản hồi yêu cầu / thay đổi chia sẻ | Bên được hỏi (hoặc Owner với change) | Chấp nhận UC-80a có thể hạ Level hoặc thu hẹp khoảng ngày; sender bị khóa chỉ được từ chối |
| UC-80d | Thay đổi chia sẻ đang hiệu lực | Viewer (xin tăng) / Owner (sửa ngay) | Viewer chỉ xin nâng Level hoặc kéo dài ngày (1 pending/lần); Owner hạ/đổi ngày trực tiếp |
| UC-80e | Rút yêu cầu hoặc ngừng chia sẻ | Bên gửi (rút) / Hai bên (ngừng) | Rút khi `Pending`; ngừng khi `Effective`; `Stopped` không bao giờ khôi phục lại |
| UC-80f | Xem danh sách chia sẻ lịch | Mọi internal user Active | `asViewer` chỉ hiện cho `MeetingCreator`; share quá `EndDate` tự ẩn |
| UC-81a | Tìm khung giờ họp trống chung | User có quyền `MeetingCreator` | 1–10 người (+ tùy chọn bản thân), khoảng <= 31 ngày; không có slot chung sẽ trả `MostFree` (`MSG445`) |
| UC-81b | Tạo cuộc họp Nháp từ slot | User có quyền `MeetingCreator` | Check lại slot theo dữ liệu chia sẻ; người đầu thành Chair, còn lại Member, người tìm là Secretary |
| UC-81c | Xem lịch tuần được chia sẻ | User có quyền `MeetingCreator` | Hiển thị khối bận 00:00–24:00 (giờ VN) từng người; ngày ngoài khoảng chia sẻ hiện `unknown` |

4. **BR cốt lõi phải nhớ**:
- **Hai mức độ chia sẻ & bảo mật tuyệt đối**: Level 1 chỉ tính họp `Normal`, Level 2 tính `Normal` + `Internal`, họp `Secret` không bao giờ chia sẻ; người xem chỉ thấy rảnh/bận/`unknown`/chưa chia sẻ, không lộ tiêu đề hay địa điểm (`BR-140`, `BR-141`).
- **Ràng buộc vòng đời chia sẻ**: mỗi cặp `(Owner, Viewer)` chỉ có tối đa 1 chia sẻ `Pending` hoặc `Effective`; chia sẻ tự dừng (`Stopped`) nếu người xem mất quyền `MeetingCreator` hoặc tài khoản bị vô hiệu hóa, và hết hiệu lực sau `EndDate` (`BR-142`, `BR-143`).
- **Quy ước ngày chưa chia sẻ & vượt mức**: ngày ngoài khoảng chia sẻ là `unknown` (không tính là rảnh); họp vượt quá Level chia sẻ hiển thị như rảnh; lịch riêng của người tìm luôn tính đủ kể cả `Secret` (`BR-144`, `BR-145`).
- **Trạng thái cuộc họp tính là bận**: chỉ tính phân công `Current` (Chair/Secretary/Member, chưa `Declined`) của các cuộc họp `WaitingApproval`, `Approved`, `Published`, `InProgress`, `Ended`; bỏ qua `Draft`, `Rejected`, `Cancelled` và Guest (`BR-146`, `BR-147`).
- **Không lộ thông tin họp Mật khi tạo Draft**: slot trùng với họp `Secret` chưa tiết lộ vẫn tạo được Draft bình thường và không phát sinh cảnh báo/lỗi riêng (`BR-148`).

5. **Bản đồ Code (BE + FE)**:
| Tầng | Thành phần chính |
|---|---|
| `Endpoints (Web)` | `CalendarSharingEndpoints.cs` (`/api/calendar/shares`, `/shared-week`, `/share-candidates`, `/{id}/accept\|decline\|withdraw\|end`, `PATCH /{id}`), `MeetingSlotEndpoints.cs` (`POST /api/calendar/slots`, `POST /api/calendar/slots/draft`) |
| `Service (Application)` | `CalendarSharingService`, `SharedCalendarService`, `MeetingSlotService`, `CalendarBusyReader`; dùng lock cặp user + unique index chống race condition, gộp khoảng bận (`Merge`/`Clip`) theo giờ VN, tìm slot `O(log n)` bằng binary search và re-check trước khi tạo Draft (409 `MSG446`) |
| `Rules & Entity (Domain)` | `CalendarShareRules`, `CalendarBusyRules`, `MeetingSlotRules`, `MeetingSlotFinder`, `VietnamTime`; entity `CalendarShare` |
| `Frontend` | `features/calendar/` (`CalendarPage.tsx`), `features/calendarSharing/` (`CalendarSharingPage.tsx`, `SharedWeek.tsx`, `ShareDialogs.tsx`, `ShareRow.tsx`), `features/findTime/` (`FindTimePage.tsx`, `InviteePicker.tsx`, `SlotSettingsPanel.tsx`, `SlotResults.tsx`, `SlotDraftDialog.tsx`) |

6. **Bảng DB chính**:
```mermaid
erDiagram
    users {
        uuid id PK
        string full_name
    }
    calendar_shares {
        uuid id PK
        uuid owner_id FK
        uuid viewer_id FK
        string level
        string status
        date start_date
        date end_date
        string pending_level
        date pending_end_date
    }
    meetings {
        uuid id PK
        string status
        string sensitivity
    }
    meeting_participants {
        uuid id PK
        uuid meeting_id FK
        uuid user_id FK
        string assignment_status
        string response
    }
    users ||--o{ calendar_shares : "chia sẻ / được xem lịch"
    users ||--o{ meeting_participants : "tính lịch bận"
    meetings ||--o{ meeting_participants : "nguồn khối bận"
```
- **`calendar_shares`**: Check `owner_id <> viewer_id`, `start_date <= end_date`, và bộ 3 cột xin đổi (`pending_requested_at`, `pending_level`, `pending_end_date`) phải cùng null hoặc cùng có giá trị; unique partial index đảm bảo mỗi cặp `(owner_id, viewer_id)` chỉ có tối đa 1 chia sẻ đang mở (`Pending`/`Effective`).
- **Tính rảnh/bận không lưu cache DB**: Đọc trực tiếp từ `meetings` + `meeting_participants` (bỏ qua `Draft`, `Rejected`, `Cancelled`, người đã `Declined` và họp `Secret` khi chia sẻ cho người khác).

7. **Điểm hay bị hỏi / Dễ nhầm**:
- Người không có quyền `MeetingCreator` vẫn mở được trang `/calendar/sharing` để trả lời/quản lý chia sẻ lịch **của chính mình**, nhưng không thấy mục xin xem lịch người khác, tab lịch tuần và trang `/calendar/find`.
- `CalendarPage.tsx` (lịch làm việc cá nhân của user) tách biệt hoàn toàn với `SharedWeek.tsx` (lịch bận ẩn danh của người khác chia sẻ cho mình).

---

## Tra cứu nhanh 41 bảng DB → Cụm chức năng

> Toàn bộ 41 `DbSet` trong `TrustCabinetDbContext` (theo `ModelSnapshot`).

| # | Bảng PostgreSQL | Entity (Domain) | Cụm FE chính |
|---|---|---|---|
| 1 | `users` | `User` | [FE-01](#fe-01--authentication--account-security), [FE-02](#fe-02--user--profile-management) |
| 2 | `roles` | `Role` | [FE-02](#fe-02--user--profile-management), [FE-03](#fe-03--role-based-access-control) |
| 3 | `role_capabilities` | `RoleCapability` | [FE-03](#fe-03--role-based-access-control) |
| 4 | `audit_log` | `AuditLogEntry` | [FE-03](#fe-03--role-based-access-control), [FE-14](#fe-14--reporting--statistics) |
| 5 | `guest_verification_challenges` | `GuestVerificationChallenge` | [FE-01](#fe-01--authentication--account-security) |
| 6 | `guest_sessions` | `GuestSession` | [FE-01](#fe-01--authentication--account-security) |
| 7 | `meetings` | `Meeting` | [FE-04](#fe-04--meeting-management), [FE-14](#fe-14--reporting--statistics), [FE-15](#fe-15--working-calendar--meeting-time-search) |
| 8 | `meeting_status_history` | `MeetingStatusHistory` | [FE-04](#fe-04--meeting-management) |
| 9 | `agenda_items` | `AgendaItem` | [FE-05](#fe-05--agenda-management) |
| 10 | `meeting_notes` | `MeetingNote` | [FE-05](#fe-05--agenda-management), [FE-08](#fe-08--online-meeting-room-management) |
| 11 | `meeting_participants` | `MeetingParticipant` | [FE-06](#fe-06--meeting-participant-management), [FE-15](#fe-15--working-calendar--meeting-time-search) |
| 12 | `meeting_guest_invitations` | `MeetingGuestInvitation` | [FE-01](#fe-01--authentication--account-security), [FE-06](#fe-06--meeting-participant-management) |
| 13 | `stored_files` | `StoredFile` | [FE-07](#fe-07--personal-document-library--meeting-document-management) |
| 14 | `folders` | `Folder` | [FE-07](#fe-07--personal-document-library--meeting-document-management) |
| 15 | `documents` | `Document` | [FE-07](#fe-07--personal-document-library--meeting-document-management) |
| 16 | `meeting_documents` | `MeetingDocument` | [FE-07](#fe-07--personal-document-library--meeting-document-management) |
| 17 | `meeting_document_agenda_items` | `MeetingDocumentAgendaItem` | [FE-07](#fe-07--personal-document-library--meeting-document-management) |
| 18 | `document_comments` | `DocumentComment` | [FE-07](#fe-07--personal-document-library--meeting-document-management) |
| 19 | `document_read_confirmations` | `DocumentReadConfirmation` | [FE-07](#fe-07--personal-document-library--meeting-document-management), [FE-11](#fe-11--voting-management) |
| 20 | `call_sessions` | `CallSession` | [FE-08](#fe-08--online-meeting-room-management) |
| 21 | `call_participants` | `CallParticipant` | [FE-08](#fe-08--online-meeting-room-management) |
| 22 | `speaking_requests` | `SpeakingRequest` | [FE-08](#fe-08--online-meeting-room-management) |
| 23 | `recordings` | `Recording` | [FE-09](#fe-09--meeting-recording) |
| 24 | `speech_clips` | `SpeechClip` | [FE-09](#fe-09--meeting-recording), [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 25 | `transcripts` | `Transcript` | [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 26 | `transcript_segments` | `TranscriptSegment` | [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 27 | `transcript_speakers` | `TranscriptSpeaker` | [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 28 | `voice_consents` | `VoiceConsent` | [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 29 | `voice_samples` | `VoiceSample` | [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 30 | `meeting_summaries` | `MeetingSummary` | [FE-10](#fe-10--transcription-speaker-identification--meeting-summary) |
| 31 | `voting_sessions` | `VotingSession` | [FE-11](#fe-11--voting-management) |
| 32 | `voting_options` | `VotingOption` | [FE-11](#fe-11--voting-management) |
| 33 | `vote_eligible_voters` | `VoteEligibleVoter` | [FE-11](#fe-11--voting-management) |
| 34 | `vote_documents` | `VoteDocument` | [FE-11](#fe-11--voting-management) |
| 35 | `vote_receipts` | `VoteReceipt` | [FE-11](#fe-11--voting-management) |
| 36 | `vote_choices` | `VoteChoice` | [FE-11](#fe-11--voting-management) |
| 37 | `meeting_minutes` | `MeetingMinutes` | [FE-12](#fe-12--meeting-minutes--approval) |
| 38 | `notifications` | `Notification` | [FE-13](#fe-13--email--in-app-notification) |
| 39 | `email_messages` | `EmailMessage` | [FE-13](#fe-13--email--in-app-notification) |
| 40 | `meeting_invitation_dispatches` | `MeetingInvitationDispatch` | [FE-13](#fe-13--email--in-app-notification) |
| 41 | `calendar_shares` | `CalendarShare` | [FE-15](#fe-15--working-calendar--meeting-time-search) |

> **Cố ý KHÔNG có bảng trong DB** ([02-erd.md](../02-design/02-erd.md)): nhiệm vụ/action items (`tasks`), tổ chức/đơn vị (`organizations`, `org_units`), khoá chữ ký biên bản (`minutes_signatures` đã xoá theo PO 14/11/2026), cấu hình AI (`ai_provider_settings` đã xoá theo ADR-0088), phiên họp tách rời (`meeting_sessions` đã gộp vào `meetings` theo ADR-0013), tin nhắn chat trong phòng (`BR-103`). Refresh token & password reset token lưu ở **Redis**, file nhị phân lưu ở **SeaweedFS** (mã hoá **AES-256-GCM / AES-256-CTR** theo **ADR-0105** cùng 7 cột nội dung DB mã hoá `enc:v1:` bằng `Encryption:Key` + HKDF; chuyển đổi dữ liệu cũ một lần qua `--encrypt-existing`).

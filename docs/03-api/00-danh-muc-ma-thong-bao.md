# 00 · Danh mục mã thông báo (`MSGnn`)

Nguồn sự thật duy nhất cho mọi mã `code` mà API trả về hoặc FE tự hiển thị. Đặc tả use case,
sequence diagram, code BE, code FE và test đều phải khớp với bảng này.

Business Rule là hệ quy tắc riêng, không dùng mã `BR` thay mã `MSG`. Nội dung BR tập trung tại
[danh mục Business Rules](../01-requirements/06-business-rules.md); UC dẫn chiếu BR và MSG tại
các bước tương ứng, còn sequence thể hiện cùng BR ID và message của nhánh đó.

## Quy tắc

1. **Một dải số chung cho cả dự án.** Không đánh lại từ `MSG01` cho mỗi use case hay mỗi sơ đồ —
   đó chính là lỗi đã khiến `MSG01`, `MSG03`, `MSG04` mang nhiều nghĩa khác nhau.
2. **Một mã = một tình huống.** Cùng một tình huống xuất hiện ở nhiều endpoint thì dùng chung mã
   (ví dụ `MSG02` "tài khoản không khả dụng" ở cả `/login` lẫn `/google`). Hai tình huống khác nhau
   thì không bao giờ chung mã, kể cả khi câu chữ gần giống nhau.
3. **Định dạng `MSG` + hai chữ số** (`MSG07`, `MSG41`); qua `MSG99` thì dùng ba chữ số (`MSG100`).
   Không dùng mã dạng chữ (`MEETING_CREATED`, `NOTIFICATION_LOAD_FAILED`, …).
4. **Mã mới lấy số kế tiếp** ở mục [Mã tiếp theo](#mã-tiếp-theo), rồi thêm một dòng vào bảng dưới
   **trong cùng commit** với code.
5. **Không tái sử dụng số.** Mã bị bỏ thì giữ nguyên dòng, đánh dấu *Ngừng dùng*, không gán số đó
   cho nghĩa khác.
6. **FE khớp theo `code`, không khớp theo `message`.** Câu chữ đổi được bất cứ lúc nào; `code` là
   hợp đồng.
7. Trong code BE, khai báo mã thành hằng số có tên theo mẫu `Msg29Created = "MSG29"` ở đầu file
   endpoint, không rải chuỗi `"MSGnn"` trong thân hàm.

## Attendance — contract Backend SCRUM-26

UC-33 đã có Backend theo [contract điểm danh](10-diem-danh.md). Các dòng nguồn UC phía dưới giữ để truy vết; MSG147–151 không còn chỉ dành sẵn.

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG147` | 200 | POST attendance, gồm no-op hợp lệ | Lưu điểm danh thành công. |
| `MSG148` | 400 | Body, entry hoặc định dạng token không hợp lệ | Thông tin điểm danh không hợp lệ. Chọn Có mặt hoặc Vắng cho từng người được gửi. |
| `MSG149` | 409 | Meeting không còn InProgress | Chỉ được điểm danh khi cuộc họp đang diễn ra. |
| `MSG150` | 503 | Không lưu được hoặc kết quả commit chưa xác định | Không xác nhận được kết quả lưu điểm danh. Vui lòng tải lại dữ liệu trước khi thử lại. |
| `MSG151` | 409 | Entry không còn current hoặc version điểm danh stale | Thành phần hoặc dữ liệu điểm danh đã thay đổi. Vui lòng tải lại và kiểm tra trước khi lưu. |
| `MSG289` | 500 | GET attendance lỗi đọc | Không tải được dữ liệu điểm danh. |
| `MSG278` | 400 | Query GET attendance không hợp lệ | Tham số phân trang điểm danh không hợp lệ. |

Dùng lại 415/MSG34 và 413/MSG87 cho content-type và body 64 KiB; 401 authentication, 403/404 body rỗng. MSG150 không hứa rollback khi client/server mất kết nối đúng lúc commit. MSG151 bao gồm xung đột điểm danh theo entry, không dùng revision roster.

## Participants — contract Backend SCRUM-20

Các mã UC-29–UC-32 dưới đây đã có Backend. OTP/session production thuộc UC-04 riêng. Mã trong bảng nguồn UC phía dưới giữ để truy vết, không còn là “chưa triển khai” với những mã được liệt kê ở đây.

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG95` | 500 | GET participant context/roster/options/own-response hoặc /api/meetings/participant-options lỗi đọc | Không tải được danh sách thành phần hoặc phản hồi lời mời. |
| `MSG96` | 201 | Thêm internal/Guest hoặc recovery thêm Secretary | Thêm thành phần tham dự thành công. — Mời Khách (`POST …/guest-invitations`): `Đã mời khách. Thư mời sẽ được gửi tới email của khách.` |
| `MSG97` | 400 | Selection/batch/Guest input không hợp lệ | Thông tin gửi lên không hợp lệ. |
| `MSG98` | 409 | State không cho sửa roster | Không thể sửa thành phần ở trạng thái hiện tại của cuộc họp. |
| `MSG99` | 503 | Add/recovery không lưu được | Không lưu được thay đổi. Vui lòng thử lại. |
| `MSG100` | 200 | Đổi role hoặc recovery current Member | Cập nhật vai trò cuộc họp thành công. |
| `MSG101` | 400 | Role/atomic replacement input sai | Vai trò cuộc họp hoặc yêu cầu thay vai trò không hợp lệ. |
| `MSG102` | 503 | Role/grants không lưu được | Không lưu được thay đổi. Vui lòng thử lại. |
| `MSG103` | 200 | Remove/revoke | Gỡ thành phần tham dự thành công. — Thu hồi lời mời Khách (`DELETE …/guest-invitations/{id}`): `Đã thu hồi lời mời khách.` |
| `MSG104` | 503 | Remove/revoke không lưu được | Không lưu được thay đổi. Vui lòng thử lại. |
| `MSG105` | 200 | Own invitation response được ghi | Đã ghi nhận phản hồi lời mời. |
| `MSG106` | 400 | Response/schema sai | Thông tin gửi lên không hợp lệ. |
| `MSG107` | 409 | Invitation đọc được nhưng không còn answerable | Lời mời này không còn cho phép phản hồi. |
| `MSG108` | 503 | Response không lưu được | Không lưu được thay đổi. Vui lòng thử lại. |
| `MSG109` | 409 | Vi phạm required Chair/Secretary | Cuộc họp phải giữ Chủ toạ và Thư ký theo quy định. Hãy phân công người thay thế. |
| `MSG285` | 409 | PUT invitation-response: đã trả lời Tham dự/Không tham dự rồi, gửi câu trả lời khác (trả lời một lần, như AI-eCabinet) | Bạn đã trả lời lời mời này. Câu trả lời không đổi được. |
| `MSG286` | 409 | PUT invitation-response: Chủ toạ trả lời lời mời | Chủ toạ điều hành cuộc họp nên không cần xác nhận tham dự. |
| `MSG152` | — | Ngừng dùng — quyền bổ sung đã bỏ theo PO 20/10/2026 | Không tái cấp. |
| `MSG153` | — | Ngừng dùng — quyền bổ sung đã bỏ theo PO 20/10/2026 | Không tái cấp. |
| `MSG154` | 200 | Role/grants không có thay đổi, hoặc gửi lại đúng câu trả lời đã ghi; FE cũng tự hiện câu này khi lưu form sửa/dời lịch cuộc họp mà không đổi gì, không gọi `PUT` (SCRUM-149) | Không có thay đổi cần lưu. |
| `MSG275` | 409 | Revision roster stale | Danh sách thành phần đã thay đổi. Vui lòng tải lại và thử lại. |
| `MSG276` | 400 | Query (kể cả lookup trước tạo họp) hoặc If-Match thiếu/sai | Query hoặc If-Match không hợp lệ. Vui lòng tải lại dữ liệu. |

Endpoint Participants dùng lại `415/MSG34` cho content-type và `413/MSG87` cho giới hạn 64 KiB. 401 authentication; 403/404 body rỗng theo quyền và khả năng tiết lộ tài nguyên.

## Agenda — contract Backend SCRUM-25

Các dòng nguồn UC trong bảng phía dưới được giữ để đối chiếu phân bổ, nhưng MSG60–76, MSG128, MSG142–143 và MSG271–274 **đã triển khai**, không còn dành sẵn. Endpoint và câu phản hồi hiện hành:

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG60` | 201 | POST agenda | Tạo mục nghị sự thành công. |
| `MSG61` | 200 | PUT item | Cập nhật mục nghị sự thành công. |
| `MSG62` | 200 | DELETE item | Xoá mục nghị sự thành công. |
| `MSG63` | 200 | PUT order | Sắp xếp mục nghị sự thành công. |
| `MSG64` | 200 | POST current | Bắt đầu mục nghị sự thành công. |
| `MSG65` | 200 | POST complete | Hoàn thành mục nghị sự thành công. |
| `MSG66` | 400 | POST/PUT item; errors theo trường hoặc body | Thông tin mục nghị sự không hợp lệ. |
| `MSG67` | 403 | Planning/options: thiếu Chair/Secretary | Bạn không có quyền thực hiện thao tác này. |
| `MSG67` | 409 | Planning/options: meeting đã khóa | Trạng thái cuộc họp không cho phép thao tác này. |
| `MSG68` | 503 | Lưu tạo thất bại | Không lưu được thao tác nghị sự. Vui lòng thử lại. |
| `MSG69` | 503 | Lưu sửa thất bại | Không lưu được thao tác nghị sự. Vui lòng thử lại. |
| `MSG70` | 503 | Lưu xóa thất bại | Không lưu được thao tác nghị sự. Vui lòng thử lại. |
| `MSG71` | 503 | Lưu reorder thất bại | Không lưu được thao tác nghị sự. Vui lòng thử lại. |
| `MSG72` | 409 | Start: đã có current | Đã có mục nghị sự đang diễn ra. |
| `MSG73` | 403 | Start: thiếu Chair | Bạn không có quyền thực hiện thao tác này. |
| `MSG73` | 409 | Start: trạng thái meeting/item không hợp lệ | Trạng thái cuộc họp không cho phép thao tác này. / Mục nghị sự không còn ở trạng thái chờ. |
| `MSG74` | 403 | Complete: thiếu Chair | Bạn không có quyền thực hiện thao tác này. |
| `MSG74` | 409 | Complete: trạng thái meeting/item không hợp lệ | Trạng thái cuộc họp không cho phép thao tác này. / Chỉ được hoàn thành mục nghị sự đang diễn ra. |
| `MSG75` | 503 | Lưu start thất bại | Không lưu được thao tác nghị sự. Vui lòng thử lại. |
| `MSG76` | 503 | Lưu complete thất bại hoặc actual time không hợp lệ | Không lưu được thao tác nghị sự. Vui lòng thử lại. |
| `MSG128` | 500 | GET agenda/options thất bại | Không tải được chương trình nghị sự. |
| `MSG142` | 409 | Xóa item đã bắt đầu | Chỉ được xoá mục nghị sự chưa bắt đầu. |
| `MSG143` | 400 | Reorder: body hoặc tập ID toàn bộ mục không hợp lệ | Danh sách sắp xếp phải chứa đúng mỗi mục nghị sự một lần. |
| `MSG143` | 409 | Reorder: orderVersion cũ | Chương trình nghị sự đã thay đổi. Vui lòng tải lại. |
| `MSG34` | 415 | Agenda POST/PUT có body không phải JSON | Yêu cầu phải dùng Content-Type application/json. |
| `MSG87` | 413 | Agenda POST/PUT có body vượt 64 KiB | Nội dung yêu cầu vượt quá 64 KiB. |

### Contract bổ sung PO 20/10/2026 — SCRUM-20 / SCRUM-97

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG256` | 409 | PUT assignments: Secretary tác động Chair còn active ở Published/InProgress | Chỉ Chủ toạ được giao vai trò Chủ toạ khi tài khoản hiện tại còn hoạt động. |
| `MSG257` | 200 | PUT assignments / POST chair-handover: Chair bàn giao ở Published/InProgress | Giao vai trò Chủ toạ thành công. |
| `MSG258` | 200 | GET chair-handover-candidates: toàn meeting không có current active Member đủ điều kiện. FE không gọi endpoint này và không hiển thị mã: không ai nhận được thì không dòng nào có lựa chọn "Chủ toạ" | Không có thành viên đủ điều kiện nhận vai trò Chủ toạ. Hãy thêm thành viên nội bộ trước. |
| `MSG259` | 400 | PUT assignments / POST chair-handover: người nhận Chair không phải current active Member khác Chair | Người nhận vai trò Chủ toạ phải là thành viên nội bộ hiện tại, đang hoạt động và không phải Thư ký. |
| `MSG260` | 409 | GET chair-handover-candidates / POST chair-handover: người đọc nội bộ không còn là current Chair hoặc status không cho bàn giao | Bạn không còn quyền giao vai trò Chủ toạ cho cuộc họp này. |
| `MSG277` | 400 | POST meetings: roster khởi tạo không hợp lệ | Danh sách thành phần tham dự không hợp lệ. |

`MSG258` và `MSG260` đã triển khai trong API chuyên biệt UC-34 của SCRUM-97. `MSG258` là empty state trong response thành công, không dùng cho search không khớp; BE vẫn trả mã này nhưng FE không hiển thị (ẩn lựa chọn Chủ toạ). SCRUM-26 dùng `MSG289` cho lỗi đọc và `MSG278` cho query không hợp lệ; `MSG277` đã thuộc validation roster khi tạo họp trong PR #92.

### Bắt đầu/kết thúc cuộc họp — SCRUM-69 (UC-20, UC-21)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG110` | 200 | `POST /api/meetings/{id}/transitions` | Start thành công | `Bắt đầu cuộc họp thành công.` | BE |
| `MSG111` | 200 | `POST /api/meetings/{id}/transitions` | End thành công | `Kết thúc cuộc họp thành công.` | BE |
| `MSG112` | 403 | `POST /api/meetings/{id}/transitions` | Start: caller đọc được nhưng không phải active current Chair hoặc Secretary | `Không thể bắt đầu cuộc họp này.` | BE |
| `MSG112` | 409 | `POST /api/meetings/{id}/transitions` | Start: sai trạng thái hoặc thiếu roster | `Không thể bắt đầu cuộc họp này.` | BE |
| `MSG114` | 403 | `POST /api/meetings/{id}/transitions` | End: caller đọc được nhưng không phải active current Chair | `Không thể kết thúc cuộc họp này.` | BE |
| `MSG114` | 409 | `POST /api/meetings/{id}/transitions` | End: sai trạng thái | `Không thể kết thúc cuộc họp này.` | BE |
| `MSG115` | 503 | `POST /api/meetings/{id}/transitions` | Start: lỗi persistence trước commit | `Không thể bắt đầu cuộc họp. Vui lòng thử lại.` | BE |
| `MSG116` | 503 | `POST /api/meetings/{id}/transitions` | End: lỗi persistence hoặc timestamp agenda không hợp lệ trước commit | `Không thể kết thúc cuộc họp. Vui lòng thử lại.` | BE |

## Tài liệu cuộc họp — contract Backend SCRUM-107

`POST /api/meetings/{id}/documents/upload` (UC-36a AF-1), chi tiết ở [11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md). Các mã dưới đây **đã triển khai**; dòng nguồn UC phía dưới giữ để truy vết. Không cấp mã mới.

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG161` | 201 | Tải lên thành công, kèm `addedCount` và `documents` | Đã thêm tài liệu vào cuộc họp. |
| `MSG162` | 403 | Xem được cuộc họp nhưng không còn là Chủ toạ/Thư ký hiện tại | Bạn không còn quyền thêm tài liệu vào cuộc họp này. |
| `MSG164` | 400 | Không có tệp, không phải multipart, multipart hỏng, hoặc tệp có đuôi khác `.pdf`/`.docx`/`.xlsx` (thêm `.xlsx` theo góp ý hội đồng, SCRUM-285) / nội dung không khớp đuôi / rỗng / quá 10 MB (UC-36a, UC-39, NFR, họp 19/11/2026; trước là 50 MB); `errors["files[i]"]` | Hãy chọn tệp PDF, DOCX hoặc XLSX hợp lệ, mỗi tệp không quá 10 MB. |
| `MSG166` | 503 | Kho tệp/DB lỗi hoặc chưa cấu hình kho tệp, hoặc chờ quá 30 giây mà chưa tới lượt kiểm PDF (ADR-0044 §6); đã xoá object của lần tải | Không thêm được tài liệu. Chưa có tài liệu nào được thêm. Vui lòng thử lại. |
| `MSG172` | 409 | Cuộc họp `Ended`, kể cả khi vừa kết thúc trong lúc tải | Không thể thêm tài liệu sau khi cuộc họp đã kết thúc. |
| `MSG349` | 409 | Cuộc họp `Cancelled` (BR-028) | Cuộc họp đã huỷ nên không thay đổi được nữa. |
| `MSG174` | 404 | Không xem được cuộc họp hoặc cuộc họp không tồn tại (cùng body) | Không truy cập được cuộc họp này. |
| `MSG288` | 400 | Quá 10 tệp hoặc tổng quá 100 MB (UC-36a, UC-36b, UC-39, họp 19/11/2026; trước là 200 MB) | Mỗi lần tải tối đa 10 tệp, tổng dung lượng không quá 100 MB. |

## Xem tài liệu cuộc họp — contract Backend SCRUM-21

`GET /api/meetings/{id}/documents` (UC-35a) và `GET /api/meetings/{id}/documents/{meetingDocumentId}/content` (UC-35b),
chi tiết ở [11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#scrum-21--xem-và-tải-tài-liệu). Các mã dưới đây **đã triển khai**;
dòng nguồn UC phía dưới giữ để truy vết. `MSG382` (tệp đã mất khỏi kho) và `MSG383` (FE: trình duyệt không vẽ được tệp)
cấp thêm sau lượt test E2E 02/11/2026.

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG156` | 404 | Không xem được cuộc họp, cuộc họp không tồn tại, hoặc tài liệu đã gỡ / không thuộc cuộc họp này (cùng body); Khách mà phiên UC-04 không còn hiệu lực hay cuộc họp không còn `Published`/`InProgress` (SCRUM-123) | Không truy cập được tài liệu của cuộc họp. |
| `MSG157` | 500 | GET danh sách lỗi đọc DB | Không tải được danh sách tài liệu. Vui lòng thử lại. |
| `MSG158` | 503 | GET content (xem) không đọc được tệp: kho chưa cấu hình/lỗi, DB lỗi, hoặc không ghi được nhật ký kiểm toán — lỗi tạm thời (object đã mất hẳn là `MSG382`) | Không hiển thị được tài liệu. Vui lòng thử lại. |
| `MSG159` | 403 | `?download=true` với cuộc họp `Secret` (BR-081) | Tài liệu của cuộc họp Mật chỉ được xem trực tuyến, không được tải về. |
| `MSG485` | 403 | `?download=true` bởi Khách mời với cuộc họp `Internal` (BR-081, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md)) | Khách mời chỉ được xem trực tuyến, không được tải tài liệu của cuộc họp Nội bộ. |
| `MSG160` | 503 | Như `MSG158` nhưng khi `?download=true` | Không tải về được tài liệu. Vui lòng thử lại. |
| `MSG487` | 422 | `?download=true`: không gắn được watermark tên người tải vào bản tải về (PDF hỏng hay có mật khẩu, part XML quá lớn); không trả bản chưa gắn, xem trực tuyến vẫn được ([ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md), SCRUM-286) | Không gắn được watermark vào tài liệu này nên không tải về được. Bạn vẫn xem trực tuyến được. |
| `MSG488` | — | **Ngừng dùng** ([ADR-0111](../05-decisions/0111-xem-tai-lieu-mat-chi-phu-watermark-tren-trinh-xem.md), Hải 13/12/2026): lần xem tài liệu cuộc họp `Secret` trả tệp gốc, watermark chỉ phủ trên trình xem, nên không còn lỗi gắn watermark khi xem. Không tái cấp | ~~Không gắn được watermark vào tài liệu này nên không mở được.~~ |
| `MSG382` | 410 | GET content (xem hoặc tải về) của tài liệu cuộc họp, của kho cá nhân, hay kho của tài khoản đã khoá: dòng còn nhưng object đã mất hẳn khỏi kho tệp (`NoSuchKey`) — thử lại không có ích, FE không hiện nút Thử lại | Tệp của tài liệu này không còn trên kho lưu trữ nên không mở được. Hãy báo quản trị viên. |
| `MSG383` | — | — (FE, trình xem) Tệp đã về trình duyệt nhưng pdf.js / docx-preview / bộ đọc XLSX không vẽ được (tệp hỏng, định dạng chưa hỗ trợ); không có nút Thử lại | Trình duyệt không hiển thị được tệp này. Tệp có thể bị hỏng hoặc dùng định dạng chưa hỗ trợ. |

## Kho tài liệu cá nhân — contract Backend SCRUM-110, SCRUM-111 (SCRUM-58)

`/api/folders` (UC-41a–d), `/api/documents` (UC-37, UC-39, UC-40a–c) và `/api/users/{userId}/library` (Quản trị viên
đọc kho của tài khoản đã khoá, PO 27/10/2026), chi tiết ở [14-kho-tai-lieu-ca-nhan.md](14-kho-tai-lieu-ca-nhan.md).

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG175` | 404 | Thư mục hoặc tài liệu không tồn tại, của người khác, hoặc kho của tài khoản còn hoạt động khi Quản trị viên đọc (cùng body) | Mục này không còn trong kho tài liệu của bạn. |
| `MSG176` | 500 | GET kho lỗi đọc DB | Không tải được kho tài liệu của bạn. Vui lòng thử lại. |
| `MSG177` | 201 | Tải lên kho thành công, kèm `addedCount` và `documents` | Đã tải tài liệu lên kho của bạn. |
| `MSG178` | 503 | Tải lên kho: kho tệp/DB lỗi hoặc chưa cấu hình kho tệp, hoặc chờ quá 30 giây mà chưa tới lượt kiểm PDF (ADR-0044 §6); đã xoá object của lần tải | Không tải lên được tệp. Chưa có tài liệu nào được thêm. Vui lòng thử lại. |
| `MSG179` | 404 | Thư mục đích (tải lên, tạo thư mục, chuyển) không tồn tại hoặc của người khác | Thư mục đích không còn trong kho tài liệu của bạn. |
| `MSG180` | 200 | Xoá tài liệu khỏi kho | Đã xoá tài liệu khỏi kho của bạn. |
| `MSG181` | 503 | Xoá tài liệu lỗi DB | Không xoá được tài liệu. Kho tài liệu của bạn không thay đổi. |
| `MSG183` | 200 | Đổi tên tài liệu | Đã đổi tên tài liệu. |
| `MSG184` | 503 | Đổi tên tài liệu lỗi DB | Không đổi được tên tài liệu. Tên vẫn giữ nguyên. |
| `MSG185` | 200 | Chuyển tài liệu | Đã chuyển tài liệu. |
| `MSG186` | 503 | Chuyển tài liệu lỗi DB | Không chuyển được tài liệu. Vị trí vẫn giữ nguyên. |
| `MSG187` | 201 | Tạo thư mục | Đã tạo thư mục. |
| `MSG188` | 400 | Tên thư mục trống (tạo, đổi tên) | Hãy nhập tên thư mục. |
| `MSG189` | 409 | Thư mục mới, hoặc thư mục con sâu nhất sau khi chuyển, vượt cấp 5 (UC-37, UC-40b, UC-40c, UC-41a, UC-41b, UC-41c, UC-41d) | Thư mục chỉ lồng tối đa 5 cấp. |
| `MSG190` | 503 | Tạo thư mục lỗi DB | Không tạo được thư mục. Chưa có thư mục nào được tạo. |
| `MSG191` | 200 | Đổi tên thư mục | Đã đổi tên thư mục. |
| `MSG192` | 503 | Đổi tên thư mục lỗi DB | Không đổi được tên thư mục. Tên vẫn giữ nguyên. |
| `MSG193` | 409 | Chuyển thư mục vào chính nó hoặc thư mục con của nó (BR-084) | Không thể chuyển thư mục vào chính nó hoặc thư mục con của nó. |
| `MSG194` | 200 | Chuyển thư mục | Đã chuyển thư mục. |
| `MSG195` | 503 | Chuyển thư mục lỗi DB | Không chuyển được thư mục. Vị trí vẫn giữ nguyên. |
| `MSG196` | 409 | Xoá thư mục còn tài liệu hoặc thư mục con (BR-084) | Chỉ xoá được thư mục rỗng. |
| `MSG197` | 200 | Xoá thư mục | Đã xoá thư mục. |
| `MSG198` | 503 | Xoá thư mục lỗi DB | Không xoá được thư mục. Thư mục không thay đổi. |
| `MSG346` | 409 | Bộ nhớ tài liệu của cả hệ thống không đủ chỗ cho lần tải (ADR-0034, ADR-0084, `FileStorage:MaxTotalGigabytes`, mặc định 250 GB): vào kho (UC-39), vào cuộc họp hoặc vào mục nghị sự (UC-36a, UC-36b AF-1); không tệp nào được thêm | Bộ nhớ tài liệu của hệ thống đã đầy. Chưa có tài liệu nào được tải lên. Hãy báo quản trị viên. |
| `MSG347` | 400 | Đổi tên tài liệu: tên trống hoặc chỉ có phần đuôi, có ký tự điều khiển, dài quá 255 ký tự, hoặc đổi phần đuôi `.pdf`/`.docx`/`.xlsx` | Tên tài liệu không hợp lệ. Tên không được trống và phải giữ phần đuôi .pdf, .docx hoặc .xlsx của tệp. |
| `MSG348` | 400 | Tên thư mục quá 400 ký tự; góp ý quá 4.000 ký tự (SCRUM-23) | Nội dung vượt quá độ dài cho phép. |

Dùng lại cho cùng tình huống: `MSG164`/`MSG288` (tải lên kho, như UC-36a AF-1), `MSG158`/`MSG160` (mở tệp trong kho
lỗi, như UC-35b).

## Gắn và gỡ tài liệu cuộc họp — contract Backend SCRUM-112 (SCRUM-58)

`POST /api/meetings/{id}/documents` (UC-36a từ kho), `DELETE /api/meetings/{id}/documents/{meetingDocumentId}` (UC-36c),
`POST /api/meetings/{id}/agenda/{itemId}/documents[/from-library|/upload]` (UC-36b) và
`DELETE /api/meetings/{id}/agenda/{itemId}/documents/{meetingDocumentId}` (UC-36d), chi tiết ở
[11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#scrum-58--gắn-và-gỡ-tài-liệu-của-cuộc-họp).

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG165` | 409 | Tệp của tài liệu đã chọn từ kho đang có trong cuộc họp, khi thêm vào nhóm chung (UC-36a). Chọn từ kho cho một mục (UC-36b AF-2) hay một biểu quyết (UC-68a AF-2) thì tài liệu cuộc họp sẵn có được gắn thay, không trả mã này | Một hoặc nhiều tài liệu đã chọn đã có trong cuộc họp. |
| `MSG167` | 200 | Gỡ tài liệu khỏi cuộc họp | Đã gỡ tài liệu khỏi cuộc họp. |
| `MSG169` | 403 | Gỡ: xem được cuộc họp nhưng không còn là Chủ toạ/Thư ký hiện tại | Bạn không còn quyền gỡ tài liệu khỏi cuộc họp này. |
| `MSG170` | 404 | Tài liệu đã gỡ, của cuộc họp khác, hoặc không chọn tài liệu nào khi gắn (cùng body) | Tài liệu này không còn trong cuộc họp. Hãy tải lại danh sách tài liệu. |
| `MSG171` | 503 | Gỡ lỗi DB | Không gỡ được tài liệu. Tài liệu vẫn còn trong cuộc họp. Vui lòng thử lại. |
| `MSG238` | 200 | Gắn tài liệu vào mục nghị sự (cả ba nguồn) | Đã gắn tài liệu vào mục nghị sự. |
| `MSG239` | 200 | Gỡ một tài liệu khỏi mục nghị sự | Đã gỡ tài liệu khỏi mục nghị sự. |
| `MSG240` | 403 | Gắn: xem được cuộc họp nhưng không còn là Chủ toạ/Thư ký hiện tại | Bạn không còn quyền gắn tài liệu trong cuộc họp này. |
| `MSG241` | 403 | Gỡ khỏi mục: xem được cuộc họp nhưng không còn là Chủ toạ/Thư ký hiện tại | Bạn không còn quyền gỡ liên kết tài liệu trong cuộc họp này. |
| `MSG242` | 404 | Mục nghị sự không có trong cuộc họp này | Hãy chọn một mục nghị sự còn trong cuộc họp này. |
| `MSG243` | 409 | Tài liệu đã chọn đã gắn vào mục này | Một hoặc nhiều tài liệu đã chọn đã được gắn vào mục nghị sự này. |
| `MSG244` | 503 | Gắn tài liệu đã có trong cuộc họp lỗi DB | Không gắn được tài liệu. Chưa có liên kết nào thay đổi. Vui lòng thử lại. |
| `MSG245` | 503 | Gỡ khỏi mục lỗi DB | Không gỡ được liên kết tài liệu. Chưa có liên kết nào thay đổi. Vui lòng thử lại. |
| `MSG246` | 404 | Tài liệu không gắn với mục đã chọn | Tài liệu này không còn gắn với mục nghị sự đã chọn. Hãy tải lại danh sách tài liệu. |
| `MSG247` | 409 | Gắn hoặc gỡ khỏi mục khi cuộc họp đã kết thúc | Không thể thay đổi liên kết tài liệu sau khi cuộc họp đã kết thúc. |
| `MSG248` | 409 | Gỡ khỏi cuộc họp khi cuộc họp đã kết thúc | Không thể gỡ tài liệu sau khi cuộc họp đã kết thúc. |
| `MSG249` | 400 | Chọn từ kho: không chọn gì, hoặc có tài liệu không còn / không phải của mình (UC-36a, UC-36b AF-2) | Hãy chọn một hoặc nhiều tài liệu còn trong kho của bạn. |

Dùng lại cho cùng tình huống: `MSG161`/`MSG162`/`MSG166`/`MSG172` (thêm từ kho, như UC-36a AF-1), `MSG174` (mọi endpoint
ở đây), `MSG164`/`MSG288`/`MSG166` (UC-36b AF-1 tải từ máy), `MSG166` (UC-36b AF-2 lỗi lưu, theo sequence).

## Góp ý tài liệu cuộc họp — contract Backend SCRUM-23

`GET/POST /api/meetings/{id}/documents/{meetingDocumentId}/comments` (UC-38), chi tiết ở
[11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#scrum-23--góp-ý-trên-tài-liệu). Trả lời dùng chung các mã này.

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG156` | 404 | Không xem được cuộc họp, tài liệu đã gỡ / của cuộc họp khác, hoặc góp ý cần trả lời không thuộc tài liệu này | Không truy cập được tài liệu của cuộc họp. |
| `MSG199` | 201 | Gửi góp ý hoặc trả lời | Đã gửi góp ý. |
| `MSG200` | 400 | Nội dung trống (UC-38) | Hãy nhập nội dung góp ý. |
| `MSG202` | 503 | Lưu góp ý lỗi DB | Không gửi được góp ý. Chưa có góp ý nào được lưu. Vui lòng thử lại. |
| `MSG204` | 500 | GET góp ý lỗi đọc DB | Không tải được góp ý của tài liệu. Vui lòng thử lại. |
| `MSG251` | 409 | Cuộc họp đã kết thúc, kể cả khi vừa kết thúc lúc đang gửi (BR-079, BR-080) | Cuộc họp đã kết thúc nên góp ý chỉ còn để đọc. |

## Biểu quyết — contract Backend SCRUM-28

UC-62a–UC-67 đã có Backend theo [contract biểu quyết](15-bieu-quyet.md); SCRUM-96 thêm tài liệu của biểu quyết
(UC-68a, UC-68b), xác nhận đã đọc (UC-42) và chặn bỏ phiếu khi chưa đọc (`MSG252`). `MSG207` (danh sách rỗng) do FE tự
hiển thị. Dùng lại 415/MSG34 và 413/MSG87 cho content-type và body 64 KiB; 401 authentication, 403 body rỗng khi tài
khoản đã bị vô hiệu hoá. Gắn tài liệu dùng lại mã của UC-36a cho cùng tình huống: 404/`MSG170` (tài liệu không còn trong
cuộc họp, hoặc không chọn tài liệu nào), 400/`MSG164`, 400/`MSG288`, 409/`MSG346` (tải từ máy), 400/`MSG249`
(chọn từ kho; tệp đã có trong cuộc họp thì gắn tài liệu cuộc họp sẵn có, đã gắn biểu quyết này thì 409/`MSG266`), 503/`MSG166` (lưu lỗi khi tài liệu mới được thêm vào cuộc họp); xác nhận đọc dùng lại
404/`MSG156`, và 409/`MSG224`, 409/`MSG225` của UC-65 (chỉ người bỏ phiếu của một biểu quyết Open mới xác nhận được).

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG205` | 404 | Không đọc được cuộc họp, biểu quyết không tồn tại / của cuộc họp khác, hoặc nháp mà người gọi không được thấy | Không truy cập được biểu quyết của cuộc họp này. |
| `MSG206` | 500 | GET danh sách lỗi đọc DB | Không tải được danh sách biểu quyết. Vui lòng thử lại. |
| `MSG208` | 500 | GET chi tiết lỗi đọc DB | Không tải được trạng thái hoặc kết quả biểu quyết. Vui lòng thử lại. |
| `MSG209` | 400 | POST/PUT cấu hình sai (`errors` theo trường; phương án 2–20) hoặc body không đọc được | Thông tin biểu quyết không hợp lệ. Kiểm tra các trường được đánh dấu. |
| `MSG210` | 201 | Tạo nháp | Tạo biểu quyết nháp thành công. |
| `MSG211` | 200 | Sửa nháp | Cập nhật biểu quyết nháp thành công. |
| `MSG212` | 200 | Xoá nháp | Xoá biểu quyết nháp thành công. |
| `MSG213` | 409 | Không phải Chair/Secretary hiện hành, cuộc họp ngoài Approved/Published/InProgress, hoặc biểu quyết không còn Draft | Chỉ Chủ toạ hoặc Thư ký hiện hành được quản lý biểu quyết nháp, khi cuộc họp đã duyệt, đã công bố hoặc đang diễn ra. |
| `MSG214` | 503 | Tạo nháp lỗi DB | Không tạo được biểu quyết nháp. Chưa có nháp nào được tạo. Vui lòng thử lại. |
| `MSG215` | 503 | Sửa nháp lỗi DB | Không cập nhật được biểu quyết nháp. Nháp vẫn giữ nguyên. Vui lòng thử lại. |
| `MSG216` | 503 | Xoá nháp lỗi DB | Không xoá được biểu quyết nháp. Nháp vẫn giữ nguyên. Vui lòng thử lại. |
| `MSG217` | 200 | Mở biểu quyết, kể cả tạo hoặc sửa nháp kèm `openImmediately: true` | Mở biểu quyết thành công. |
| `MSG218` | 409 | Không phải Chair hiện hành, cuộc họp chưa InProgress, hoặc biểu quyết không còn Draft | Chỉ Chủ toạ hiện hành được mở biểu quyết nháp, khi cuộc họp đang diễn ra. |
| `MSG219` | 409 | Cuộc họp đã có biểu quyết Open khác, kể cả khi hai lệnh mở đến cùng lúc | Cuộc họp đang có biểu quyết khác đang mở. Hãy đóng biểu quyết đó trước. |
| `MSG220` | 409 | Không ai giữ các vai trò đã chọn lúc mở | Không có ai đủ điều kiện bỏ phiếu theo các vai trò đã chọn. Biểu quyết chưa được mở. |
| `MSG221` | 503 | Mở biểu quyết lỗi DB; với `openImmediately` thì không để lại nháp mới, nháp đang sửa giữ nguyên | Không mở được biểu quyết. Biểu quyết chưa được mở. Vui lòng thử lại. |
| `MSG222` | 400 | Bỏ phiếu thiếu `optionId` hoặc body không đọc được | Chọn một phương án trước khi gửi phiếu. |
| `MSG223` | 400 | `optionId` không thuộc biểu quyết này | Phương án đã chọn không thuộc biểu quyết này. |
| `MSG224` | 409 | Người gọi không có trong danh sách chốt lúc mở; xác nhận đọc (UC-42) khi không có trong danh sách bỏ phiếu của biểu quyết nào gắn tài liệu đó | Bạn không có trong danh sách được bỏ phiếu của biểu quyết này. |
| `MSG225` | 409 | Biểu quyết không Open hoặc cuộc họp không InProgress; xác nhận đọc khi không biểu quyết nào của người gọi gắn tài liệu đó còn Open | Biểu quyết này không còn nhận phiếu. |
| `MSG226` | 409 | Đã bỏ phiếu, kể cả hai phiếu gửi cùng lúc | Phiếu của bạn đã được ghi nhận, không thể đổi hoặc rút. |
| `MSG227` | 200 | Bỏ phiếu | Đã ghi nhận phiếu của bạn. |
| `MSG228` | 503 | Ghi phiếu lỗi DB; không có receipt, bộ đếm phương án không đổi | Không ghi được phiếu. Chưa có phiếu nào được ghi. Vui lòng thử lại. |
| `MSG229` | 200 | Đóng biểu quyết, body kèm `result` | Đã đóng biểu quyết. Kết quả đã sẵn sàng. |
| `MSG230` | 409 | Không phải Chair hiện hành, cuộc họp ngoài InProgress/Ended, hoặc biểu quyết không Open | Chỉ Chủ toạ hiện hành được đóng biểu quyết đang mở, khi cuộc họp đang diễn ra hoặc đã kết thúc. |
| `MSG231` | 503 | Đóng biểu quyết lỗi DB | Không đóng được biểu quyết. Biểu quyết và các phiếu đã ghi vẫn giữ nguyên. Vui lòng thử lại. |
| `MSG232` | 400 | Kết luận ngoài `Passed`/`NotPassed`/`Deferred`, ghi chú quá 2000 ký tự, hoặc body không đọc được | Chọn Thông qua, Không thông qua hoặc Hoãn. |
| `MSG233` | 409 | Đã có kết luận | Kết luận biểu quyết đã được ghi và không thể sửa. |
| `MSG234` | 409 | Không phải Chair hiện hành, cuộc họp ngoài InProgress/Ended, hoặc biểu quyết chưa Closed | Chỉ Chủ toạ hiện hành được ghi kết luận cho biểu quyết đã đóng, khi cuộc họp đang diễn ra hoặc đã kết thúc. |
| `MSG235` | 200 | Ghi kết luận | Ghi kết luận biểu quyết thành công. |
| `MSG236` | 503 | Ghi kết luận lỗi DB | Không ghi được kết luận biểu quyết. Chưa có kết luận nào được ghi. Vui lòng thử lại. |
| `MSG252` | 409 | `POST …/ballots`: còn tài liệu của biểu quyết (chưa bị gỡ khỏi cuộc họp) mà người gọi chưa xác nhận đọc; body kèm `documents` chưa đọc | Hãy xác nhận đã đọc mọi tài liệu của biểu quyết trước khi bỏ phiếu. |
| `MSG253` | 200 | `POST /api/meetings/{id}/documents/{docId}/read-confirmation`: ghi xác nhận, hoặc đã xác nhận từ trước (`alreadyConfirmed: true`, giữ thời điểm cũ) | Đã xác nhận đọc tài liệu. |
| `MSG254` | 400 | Xác nhận đọc mà `lastPageReached` khác `true`, hoặc body không đọc được | Hãy cuộn tới trang cuối của tài liệu trước khi xác nhận đã đọc. |
| `MSG255` | 503 | Xác nhận đọc lỗi DB | Không xác nhận được việc đọc tài liệu. Vui lòng thử lại. |
| `MSG265` | 200 | `POST …/votes/{voteId}/documents`, `/documents/from-library`, `/documents/upload` | Gắn tài liệu vào biểu quyết thành công. |
| `MSG266` | 409 | Một tài liệu đã chọn đã gắn vào biểu quyết | Một hoặc nhiều tài liệu đã chọn đã được gắn vào biểu quyết. |
| `MSG267` | 503 | Gắn tài liệu cuộc họp vào biểu quyết lỗi DB | Không gắn được tài liệu. Chưa có tài liệu nào được gắn. Vui lòng thử lại. |
| `MSG268` | 200 | `DELETE …/votes/{voteId}/documents/{docId}` | Gỡ tài liệu khỏi biểu quyết thành công. |
| `MSG269` | 404 | Tài liệu không còn gắn với biểu quyết, hoặc đã bị gỡ khỏi cuộc họp | Tài liệu này không còn gắn với biểu quyết. Hãy tải lại danh sách. |
| `MSG270` | 503 | Gỡ tài liệu khỏi biểu quyết lỗi DB | Không gỡ được tài liệu. Chưa có thay đổi nào. Vui lòng thử lại. |

## Truy cập Khách — contract Backend SCRUM-116 (UC-04)

`/api/guest-access/*`, chi tiết ở [16-truy-cap-khach-uc04.md](16-truy-cap-khach-uc04.md). Lời mời sai token, bị thu
hồi hay cuộc họp không còn mở đều trả cùng `MSG371`, không lộ lý do.

| Mã | HTTP | Endpoint / tình huống | Thông báo |
|---|---|---|---|
| `MSG126` | 400 | `POST …/verify`: mã sai, hết hạn, đã dùng (EX-2); kèm `remainingAttempts` khi mã còn hiệu lực | Không xác minh được lời mời. Vui lòng kiểm tra mã và thử lại. |
| `MSG371` | 404 | `POST /api/guest-access/invitations/{id}`, `…/code`, `…/verify`: lời mời không còn hiệu lực (EX-1) | Lời mời không còn hiệu lực. Vui lòng liên hệ Thư ký cuộc họp. |
| `MSG372` | 400 | `POST …/verify`: mã bị khoá sau 5 lần sai | Bạn đã nhập sai quá số lần cho phép. Vui lòng gửi lại mã mới. |
| `MSG373` | 429 | `POST …/code`: gửi lại trong vòng 1 phút, kèm `retryAfterSeconds` | Vui lòng chờ trước khi gửi lại mã. |
| `MSG374` | 503 | `/api/guest-access/*`: không đọc/lưu được dữ liệu hoặc không gửi được email (EX-3) | Không thể xác minh lúc này. Vui lòng thử lại sau. |
| `MSG375` | 200 | `POST …/code`: đã gửi mã | Đã gửi mã xác minh tới email được mời. |
| `MSG376` | 200 | `PUT /api/guest-access/session/profile`: lưu hồ sơ tự khai | Đã lưu thông tin hiển thị. |
| `MSG377` | 400 | `PUT …/session/profile`: tên hiển thị trống/quá 200 ký tự, chức vụ quá 200 ký tự, hoặc có ký tự điều khiển/định dạng | Thông tin hiển thị không hợp lệ. |
| `MSG378` | 404 | `GET`/`PUT /api/guest-access/session…`: phiên hết hạn, đã đăng xuất, lời mời bị thu hồi hoặc cuộc họp không còn mở | Phiên truy cập đã kết thúc. Vui lòng mở lại liên kết trong email. |
| `MSG379` | 429 | `POST …/code`: lời mời đã gửi đủ 20 mã trong 24 giờ, kèm `retryAfterSeconds` | Bạn đã yêu cầu quá số mã cho phép trong 24 giờ. Vui lòng thử lại sau hoặc liên hệ Thư ký cuộc họp. |
| `MSG381` | 409 | `PUT …/session/profile`: lời mời đã có tên tự khai, giá trị gửi lên khác (PO 01/11/2026) | Tên hiển thị đã được khai cho lời mời này và không thể đổi. |

## Mã tiếp theo

**`MSG499`** — `MSG498` cấp cho `week` của tuần được chia sẻ nằm ngoài khoảng 01/01/2000 – 31/12/2100 (`400`, kiểm tra validation 22/12/2026: ngày ở hai đầu lịch làm server lỗi `500`); `week` sai định dạng vẫn `400` không mã. `MSG496` cấp cho duyệt hoặc công bố cuộc họp đã qua giờ bắt đầu (`409`, rà soát validation 22/12/2026; gửi duyệt cùng tình huống báo `MSG81` kèm `errors.plannedStartTime`). `MSG492`–`MSG495` cấp cho màn Quy tắc AI của quản trị: sửa và khôi phục lời dặn mà dự thảo AI gửi cho model (Lộc 21/12/2026, [ADR-0115](../05-decisions/0115-quan-tri-sua-loi-dan-ai.md), [contract](26-loi-dan-ai.md)). `MSG489`–`MSG491` cấp cho người được thu hộ tự xác nhận hoặc từ chối đồng ý Voice ID người thu đã ghi nhận thay họ (PO 12/12/2026, [ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)). `MSG488` cấp cho xem tài liệu cuộc họp Mật mà không gắn được watermark vào bản xem (`422`, review tuần 03–10/12/2026, [ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md)), rồi ngừng dùng ngày 13/12/2026 vì lần xem trả lại tệp gốc, watermark chỉ phủ trên trình xem ([ADR-0111](../05-decisions/0111-xem-tai-lieu-mat-chi-phu-watermark-tren-trinh-xem.md)). `MSG487` cấp cho tải tài liệu cuộc họp mà không gắn được watermark tên người tải vào bản tải về (`422`, SCRUM-286, [ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md)). `MSG486` cấp cho duyệt dự thảo AI và duyệt biên bản mà người duyệt chưa xác nhận đã đọc nội dung (`400`, Lộc 30/11/2026: ô xác nhận trước nút duyệt; một tình huống trên hai endpoint). `MSG485` đã triển khai cho Khách mời yêu cầu tải tài liệu của cuộc họp `Internal` (`403`, SCRUM-282, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md)). `MSG484` cấp cho truy vấn báo cáo (`GET /api/reports/query`, `…/export`) nhận tham số không có: bảng, cách nhóm, cách sắp xếp, số nhóm hoặc giá trị lọc mà bảng đó không có (thầy hướng dẫn góp ý ngày 22/11/2026: báo cáo cho người dùng tự chọn tham số); đọc lỗi và xuất lỗi của truy vấn dùng lại `MSG464`, `MSG465`, khoảng thời gian sai dùng lại `MSG463`. `MSG477` ngừng dùng vì Thư ký cuộc họp không còn thu Voice ID hộ ([ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md)). `MSG483` cấp cho mẫu thu hộ gửi lên mà người thu chưa xác nhận người được thu đồng ý cho lần thu này ([ADR-0073](../05-decisions/0073-hoi-y-nguoi-duoc-thu-moi-lan-thu-ho.md), báo lỗi của Lộc 21/11/2026). `MSG482` cấp cho tải bản ghi dạng MP3 khi server chưa chuyển được (không có ffmpeg hoặc ffmpeg lỗi; [ADR-0069](../05-decisions/0069-ban-ghi-tong-hop-hop-truc-tuyen-tai-mp3.md), PO 20/11/2026). `MSG481` cấp cho dự thảo AI của cuộc họp chưa có lời thoại nào (Khánh 19/11/2026: chưa đủ thông tin vẫn tạo được dự thảo); cùng lúc `MSG386`, `MSG398` đổi điều kiện thành "chưa kết thúc" (trước là "chưa bắt đầu"), vẫn một tình huống: trạng thái cuộc họp chưa cho tạo. `MSG480` (FE) cấp cho màn chờ phòng họp khi không kết nối được tới phòng (khác `MSG332` mất kết nối khi đang trong phòng; audit UI 16/11/2026). `MSG478` đã triển khai cho họp kết hợp không nhận tệp ghi âm tải lên, `MSG479` cho bản ghi tổng hợp không chuyển chữ ([ADR-0061](../05-decisions/0061-hop-ket-hop-mot-dong-thoi-gian.md), SCRUM-153). `MSG473`–`MSG477` đã triển khai cho Thư ký thu Voice ID hộ ([ADR-0060](../05-decisions/0060-thu-ky-thu-voice-id-ho.md), [contract](13-nhan-dien-giong-noi.md#thư-ký-thu-giọng-mẫu-hộ--adr-0060)); `MSG471`, `MSG472` ngừng dùng vì một lần đồng ý Voice ID gồm cả thu hộ ([ADR-0060](../05-decisions/0060-thu-ky-thu-voice-id-ho.md)). `MSG435`–`MSG455` (trừ `MSG440` ngừng dùng và `MSG444`–`MSG446` của SCRUM-137), `MSG467`, `MSG468` đã triển khai cho chia sẻ lịch (SCRUM-142, UC-80a → UC-80f, UC-81c, [contract](23-chia-se-lich.md)); `MSG439` do FE hiển thị. `MSG469`–`MSG470` đã triển khai cho xem nhật ký kiểm toán (SCRUM-16, UC-12, [contract](21-nhat-ky-kiem-toan.md)), theo [đặc tả sơ bộ](../notes/NOTE-dac-ta-so-bo-scrum-16.md), đã vào Report 3 ngày 10/11/2026. `MSG463`–`MSG465` đã triển khai cho báo cáo và thống kê (SCRUM-38, UC-79a, UC-79b, [contract](22-bao-cao-thong-ke.md)), `MSG466` do FE hiển thị (FE đã làm, trang Báo cáo), theo [đặc tả sơ bộ](../notes/NOTE-dac-ta-so-bo-scrum-38.md). `MSG457`–`MSG462` cấp cho đăng ký phát biểu (SCRUM-27, UC-50, [contract](20-dang-ky-phat-bieu.md)); UC-50 dùng lại `MSG117`, không dùng `MSG124` vì không thao tác nào gọi LiveKit. `MSG424`–`MSG434` và `MSG456` đã triển khai cho gửi duyệt, duyệt và ban hành, trả lại và đính chính biên bản (SCRUM-33, UC-72, UC-73, UC-74, UC-75, [contract](17-du-thao-bien-ban.md#duyệt-và-ban-hành--scrum-33)); `MSG456` không liền dải vì được thêm theo review PR #279 sau khi `MSG435`–`MSG455` đã cấp. `MSG444`–`MSG446` đã triển khai cho tìm giờ họp (SCRUM-137, UC-81a, UC-81b, [contract](24-tim-gio-hop.md)), theo [đặc tả sơ bộ](../notes/NOTE-dac-ta-so-bo-scrum-137-142.md); UC-81b dùng lại `MSG29`, `MSG31`, `MSG35`, `MSG277` của UC-13. `MSG415`–`MSG422` đã triển khai cho ghi chú thư ký (SCRUM-30, UC-28, [contract](19-ghi-chu-cuoc-hop.md)), `MSG423` do FE hiển thị, theo [đặc tả sơ bộ](../notes/NOTE-dac-ta-so-bo-scrum-30.md). `MSG414` cấp cho giới hạn số lần thử đăng nhập và đặt lại mật khẩu (SCRUM-132, 429). `MSG408`–`MSG413` cấp cho màn Cấu hình AI của quản trị: chọn máy AI local hay API cho dự thảo của cuộc họp Thường ([ADR-0056](../05-decisions/0056-ai-du-thao-qua-api-cho-hop-thuong.md)); ngừng dùng từ 27/11/2026 khi bỏ màn này ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)), cùng lúc `MSG394` bỏ vế "Liên hệ quản trị hệ thống". `MSG407` cấp cho đổi người nói của riêng một câu gỡ băng (SCRUM-35, như "chỉ câu này" của AI-eCabinet; người không hợp lệ dùng lại `MSG317`). `MSG406` cấp cho định dạng tải biên bản không hỗ trợ (`?format=`, SCRUM-32: biên bản tải về dạng Word hoặc PDF dựng trên server). `MSG384`–`MSG394` cấp cho dự thảo AI (SCRUM-36), `MSG395`–`MSG405` cho bản nháp biên bản (SCRUM-32), [ADR-0054](../05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md). `MSG382` cấp cho tệp tài liệu đã mất hẳn khỏi kho (410, thay cho `MSG158`/`MSG160` "thử lại" ở tình huống này) và `MSG383` (FE) cho trình duyệt không vẽ được tệp, sau lượt test E2E tài liệu 02/11/2026 (SCRUM-21). `MSG381` cấp cho Khách đổi tên tự khai sau khi đã khai (SCRUM-116, PO 01/11/2026). `MSG380` cấp cho Khách vào phòng họp trực tuyến mà chưa xác nhận thông báo ghi âm (SCRUM-59), dùng lại khi micro của Khách gửi câu mà phiên chưa xác nhận thông báo đó (SCRUM-129). `MSG379` cấp cho giới hạn 20 mã OTP mỗi 24 giờ của UC-04 (SCRUM-116, chốt 31/10/2026). `MSG371`–`MSG378` cấp cho truy cập Khách UC-04 (SCRUM-116, [contract](16-truy-cap-khach-uc04.md)); `MSG368`–`MSG370` đã lên `main` cùng ADR-0043 rồi bị hoàn tác, giữ lại cho lần làm lại, không cấp cho việc khác. `MSG366`–`MSG367` cấp cho xoá một lượt ghi của bản ghi phòng (SCRUM-29, PO 29/10/2026; AI-eCabinet không có). `MSG359`–`MSG365` cấp cho mic phòng ghi từng lượt, đẩy lên từng phần trong khi ghi (ADR-0041). `MSG358` cấp cho bản ghi phòng của cuộc họp trực tuyến (ADR-0040: cách ghi suy ra từ hình thức họp; `MSG324`–`MSG327` của endpoint đổi cách ghi âm và `MSG344` của ghi âm cả cuộc gọi ngừng dùng). `MSG351`–`MSG354` cấp cho loại câu khỏi bản ghi theo micro (SCRUM-109), `MSG355`–`MSG357` cho tải bản ghi và xuất bản gỡ băng (SCRUM-29, SCRUM-31), cả hai bê từ AI-eCabinet. `MSG346`–`MSG348` đã cấp cho kho tài liệu cá nhân và góp ý tài liệu (SCRUM-58, SCRUM-23, PR #169), chưa lên `main`. Cuộc họp đã huỷ là trạng thái cuối (BR-028): thay đổi bị từ chối bằng `MSG349` (tải tài liệu lên; gắn/gỡ tài liệu và góp ý trên cuộc họp đã huỷ dùng lại mã này), phòng họp trực tuyến báo `MSG350` (FE). Huỷ cuộc họp (SCRUM-99, UC-22) dùng `MSG261`–`MSG264` đã dành sẵn và `MSG345` (lý do quá dài). Thông báo FE của phòng họp trực tuyến (SCRUM-41) dùng `MSG328`–`MSG344`; `MSG119`–`MSG122`, `MSG125` ngừng dùng, không tái cấp. Bản ghi cuộc họp (SCRUM-29) dùng `MSG290`–`MSG298`; gỡ băng (SCRUM-31) dùng `MSG299`–`MSG304`; Voice ID (SCRUM-35) dùng `MSG305`–`MSG317`; ghi âm theo micro từng người (SCRUM-109) dùng `MSG318`–`MSG327`. `MSG288` (UC-36a EX-8, giới hạn 10 tệp / 200 MB mỗi lần tải, PO 22/10/2026; họp 19/11/2026 hạ còn 100 MB, 10 MB mỗi tệp) đã triển khai cùng `MSG161`, `MSG162`, `MSG164`, `MSG166`, `MSG172`, `MSG174` trong SCRUM-107. SCRUM-105 dùng `MSG287` (FE). Phòng họp trực tuyến (SCRUM-39/41) dùng `MSG117`, `MSG118`, `MSG123`, `MSG124` đã dành sẵn và `MSG280`–`MSG284`. SCRUM-20 đã triển khai `MSG95`–`MSG109`, `MSG154`, `MSG256`/`MSG257`/`MSG259`, `MSG275`–`MSG277`, `MSG285`/`MSG286`; `MSG278` và `MSG289` thuộc SCRUM-26; `MSG279` chưa cấp. `MSG258`/`MSG260` đã triển khai trong SCRUM-97; trong dải `MSG252`–`MSG274`, `MSG252`–`MSG255` và `MSG265`–`MSG270` (thay đổi Report 3 ngày 18/10/2026: UC-65, UC-42, UC-68) đã triển khai trong SCRUM-96. `MSG238`–`MSG249` và `MSG251` dành sẵn, chưa triển khai, cho ADR-0020; `MSG250` ngừng dùng. `MSG163`, `MSG168`, `MSG173`, `MSG237` ngừng dùng, không tái cấp. `MSG205`–`MSG236` của FE-11 (UC-62a, UC-62b, UC-63–UC-67) đã triển khai trong SCRUM-28, trừ `MSG207` do FE hiển thị. `MSG156`–`MSG204` dành sẵn cho toàn bộ UC FE-07 trong Report 3; trong dải này SCRUM-107 đã triển khai `MSG161`, `MSG162`, `MSG164`, `MSG166`, `MSG172`, `MSG174`, SCRUM-21 đã triển khai `MSG156`–`MSG160`, phần còn lại chưa triển khai. `MSG140` dành cho UC-17 EX-5; `MSG145`/`MSG146` dành cho thay đổi FE-06 trong Report 3; `MSG147`–`MSG151` đã triển khai trong SCRUM-26; `MSG152`/`MSG153` ngừng dùng, không tái cấp. Agenda đã triển khai `MSG60`–`MSG76`, `MSG128`, `MSG142`–`MSG143`, `MSG271`–`MSG274` theo bảng contract phía trên. Workflow SCRUM-19 dùng `MSG41`–`MSG47`, `MSG78`–`MSG89` và `MSG130`–`MSG137`; dời lịch cuộc họp dùng `MSG138`. `MSG90`–`MSG91`, `MSG139`, `MSG155` ngừng dùng, không tái cấp. `MSG95`–`MSG126` dành cho participant, room và các màn đọc liên quan theo từng dòng bên dưới; các mã Meeting Session (`MSG48`–`MSG59`, `MSG77`, `MSG113`, `MSG127`) ngừng dùng theo [ADR-0013](../05-decisions/0013-mot-cuoc-hop-la-mot-buoi-hop.md). Đặt lại mật khẩu UC-07 dùng `MSG92`–`MSG94` và `MSG129` (FE).

## Danh mục

Trạng thái: **BE** = backend trả trong body JSON · **FE** = FE tự hiển thị, không qua API ·
**Dành sẵn** = đã có trong đặc tả/sơ đồ, chưa có code.

### Xác thực — UC-01, UC-02, UC-03 (`/api/auth`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG01` | 401 | `POST /login` | Email không tồn tại, sai mật khẩu, hoặc bỏ trống | `Email hoặc mật khẩu không đúng.` | BE |
| `MSG01` | 401 | `POST /refresh` | Refresh token hết hạn, bị thu hồi, hoặc không có cookie | `Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.` | BE |
| `MSG02` | 401 | `POST /login`, `POST /google`, `POST /refresh` | Tài khoản bị vô hiệu hoá | `Tài khoản không khả dụng. Vui lòng liên hệ quản trị viên.` | BE |
| `MSG03` | 401 | `POST /google` | ID token Google không verify được (thiếu, sai định dạng, hết hạn, sai audience, sai chữ ký, email chưa xác minh) | `Đăng nhập bằng Google không thành công.` | BE |
| `MSG03` | — | — (FE, trước khi gọi `/google`) | Google báo lỗi hoặc người dùng huỷ đăng nhập Google — không có ID token để gửi | `Đăng nhập bằng Google không thành công.` | FE |
| `MSG04` | — | `POST /google` | Không xác minh được thông tin Google trả về | *Unable to verify your Google account. Please try again.* | Dành sẵn — verifier chưa tách được khỏi `MSG03` |
| `MSG05` | 401 | `POST /google` | Google xác thực OK nhưng không có tài khoản nội bộ nào liên kết/tự liên kết được | `Tài khoản Google này chưa được cấp quyền truy cập hệ thống.` | BE |
| `MSG06` | — | — (FE, sau `POST /logout`) | `/logout` không tới được server, phiên được giữ nguyên | `Không thể đăng xuất. Vui lòng thử lại.` | FE |
| `MSG414` | 429 | `POST /login`, `POST /google`, `POST /password-reset` | Vượt giới hạn số lần thử: theo IP (chung ba endpoint) hoặc theo email (`/login`), kèm header `Retry-After` (SCRUM-132) | `Bạn đã thử quá nhiều lần. Vui lòng thử lại sau ít phút.` | BE |

### Đặt lại mật khẩu qua liên kết — nửa sau của UC-07 (`/api/auth/password-reset`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG92` | 200 | `POST /api/auth/password-reset` | Đặt mật khẩu mới thành công | `Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới.` | BE |
| `MSG93` | 400 | `POST /api/auth/password-reset` | Liên kết không hợp lệ, hết hạn, đã dùng, đã bị liên kết mới hơn thay thế, hoặc tài khoản đã bị vô hiệu hoá / không có mật khẩu | `Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn. Vui lòng liên hệ quản trị viên.` | BE |
| `MSG94` | 400 | `POST /api/auth/password-reset` | Mật khẩu mới không hợp lệ — kèm `errors.newPassword` | `Mật khẩu mới không hợp lệ.` | BE |
| `MSG129` | — | — (FE, trang `/reset-password` không có `#token=`) | Trang không có token: liên kết thiếu token, hoặc tải lại / mở lại thẻ sau khi FE đã xoá token khỏi URL. **Khác `MSG93`**: liên kết có thể vẫn dùng được, nên không gọi API và không bảo "hết hạn" | `Không tìm thấy mã đặt lại mật khẩu. Hãy bấm lại liên kết trong email.` | FE |

Bốn mã này là của nửa "người dùng mở liên kết". Đặc tả UC-07 đã có đủ (EX-4 → EX-6); sequence diagram
vẫn chỉ vẽ nửa "quản trị viên gửi liên kết".

`MSG01` dùng chung cho `/login` và `/refresh` có chủ ý: cùng tình huống "không xác thực được",
chỉ khác câu chữ. Nhánh "không có quyền truy cập hệ thống" đã bỏ từ `SCRUM-63`
([ADR-0008](../05-decisions/0008-vai-tro-la-du-lieu.md)) và **không có mã**.

### Quản lý người dùng — UC-05 … UC-07 (`/api/users`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG07` | 201 | `POST /api/users` | Tạo tài khoản thành công | `Tạo tài khoản thành công.` | BE |
| `MSG08` | 409 | `POST /api/users`, `PUT /api/users/{id}` | Email đã được dùng | `Email đã được sử dụng.` | BE |
| `MSG09` | 400 | `POST`, `PUT /api/users/{id}`, `PUT /api/users/{id}/status` | Thông tin không hợp lệ — kèm `errors` theo field | `Thông tin tài khoản không hợp lệ.` | BE |
| `MSG10` | 200 | `PUT /api/users/{id}` | Cập nhật tài khoản thành công | `Cập nhật tài khoản thành công.` | BE |
| `MSG11` | 200 | `PUT /api/users/{id}/status` | Vô hiệu hoá / kích hoạt lại thành công | `Đổi trạng thái tài khoản thành công.` | BE |
| `MSG12` | 409 | `PUT /api/users/{id}`, `PUT /api/users/{id}/status` | Không được đổi trạng thái / hạ vai trò (tự khoá, quản trị viên cuối cùng) | `Không thể đổi trạng thái tài khoản này.` | BE |
| `MSG13` | 200 | `POST /api/users/{id}/password-reset` | Đã gửi email đặt lại mật khẩu | `Đã gửi email đặt lại mật khẩu.` | BE |
| `MSG14` | 409 | `POST /api/users/{id}/password-reset` | Tài khoản không dùng được chức năng đặt lại mật khẩu (đã bị vô hiệu hoá, hoặc chưa có mật khẩu — chỉ đăng nhập bằng Google) | `Tài khoản này không dùng được chức năng đặt lại mật khẩu.` | BE |
| `MSG15` | 503 | `POST /api/users/{id}/password-reset` | Không gửi được email đặt lại mật khẩu (SMTP tắt, không kết nối được, hoặc từ chối) | `Không gửi được email đặt lại mật khẩu. Vui lòng thử lại.` | BE |

### Ma trận phân quyền — UC-09, UC-10 (`/api/roles/capabilities`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG16` | 200 | `PUT /api/roles/capabilities` | Cập nhật phân quyền thành công (kể cả không đổi gì) | `Cập nhật phân quyền thành công.` | BE |
| `MSG17` | 400 | `PUT /api/roles/capabilities` | Cấu hình không hợp lệ — kèm `errors` (`roleId`, `capabilities`, `adminUsers`) | `Cấu hình phân quyền không hợp lệ.` | BE |
| `MSG18` | 500 | `PUT /api/roles/capabilities` | Database từ chối ghi | `Không thể cập nhật phân quyền. Vui lòng thử lại.` | BE |
| `MSG287` | — | — (FE, sự kiện hub `capabilitiesChanged`) | Quản trị viên vừa đổi vai trò của tài khoản, hoặc đổi quyền của vai trò tài khoản đang giữ; phiên giữ nguyên, menu và nút đổi theo ngay (SCRUM-105) | `Quyền truy cập của bạn vừa được cập nhật.` | FE |

### Quản lý vai trò — UC-11a, UC-11b, UC-11c (`/api/roles`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG19` | 201 | `POST /api/roles` | Tạo vai trò thành công | `Tạo vai trò thành công.` | BE |
| `MSG20` | 400 | `POST /api/roles`, `PUT /api/roles/{id}` | Thông tin vai trò không hợp lệ — kèm `errors` | `Thông tin vai trò không hợp lệ.` | BE |
| `MSG21` | 409 | `POST /api/roles`, `PUT /api/roles/{id}` | Trùng tên vai trò | `Đã có vai trò dùng tên này. Hãy đặt một tên khác.` | BE |
| `MSG22` | 200 | `PUT /api/roles/{id}` | Cập nhật vai trò thành công (kể cả không đổi gì) | `Cập nhật vai trò thành công.` | BE |
| `MSG23` | 200 | `DELETE /api/roles/{id}` | Xoá vai trò thành công | `Xoá vai trò thành công.` | BE |
| `MSG24` | 409 | `PUT /api/roles/{id}`, `DELETE /api/roles/{id}` | Đổi tên hoặc xoá vai trò mặc định | `Đây là vai trò mặc định của hệ thống, không đổi tên hoặc xoá được. Bạn vẫn sửa được quyền của nó.` | BE |
| `MSG25` | 409 | `DELETE /api/roles/{id}` | Vai trò còn tài khoản mang — kèm `userCount` | `Vai trò này vẫn còn {n} tài khoản mang. Hãy chuyển họ sang vai trò khác trước khi xoá.` | BE |
| `MSG26` | 500 | `POST /api/roles` | Database từ chối khi tạo | `Không thể tạo vai trò. Vui lòng thử lại.` | BE |
| `MSG27` | 500 | `PUT /api/roles/{id}` | Database từ chối khi sửa | `Không thể cập nhật vai trò. Vui lòng thử lại.` | BE |
| `MSG28` | 500 | `DELETE /api/roles/{id}` | Database từ chối khi xoá | `Không thể xoá vai trò. Vui lòng thử lại.` | BE |

### Quản lý cuộc họp — UC-13 … UC-16 (`/api/meetings`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG29` | 201 | `POST /api/meetings` | Tạo cuộc họp nháp thành công | `Tạo cuộc họp thành công.` | BE |
| `MSG30` | 200 | `PUT /api/meetings/{id}` | Cập nhật cuộc họp thành công | `Cập nhật cuộc họp thành công.` | BE |
| `MSG31` | 400 | `POST /api/meetings`, `PUT /api/meetings/{id}` | Thông tin không hợp lệ — kèm `errors` (link họp trực tuyến chỉ nhận địa chỉ `http`/`https`); JSON sai cú pháp thì không có `errors` | `Thông tin cuộc họp không hợp lệ.` / `Nội dung JSON không hợp lệ.` | BE |
| `MSG32` | 400 | `GET /api/meetings` | Tiêu chí hiển thị danh sách cuộc họp không hợp lệ — kèm `errors` | `Tiêu chí danh sách cuộc họp không hợp lệ.` | BE |
| `MSG33` | 409 | `PUT /api/meetings/{id}` | Cuộc họp không còn ở trạng thái sửa được | `Cuộc họp này không thể chỉnh sửa được nữa.` | BE |
| `MSG34` | 415 | `POST /api/meetings`, `PUT /api/meetings/{id}`, `POST /api/calendar/slots`, `…/slots/draft` | Lỗi kỹ thuật khi request không được gửi dưới dạng JSON — ngoài luồng nghiệp vụ UC-13, UC-14, UC-81a, UC-81b | `Content-Type phải là application/json.` | BE — phản hồi API kỹ thuật hiện hành |
| `MSG35` | 500 | `POST /api/meetings` | Không lưu được khi tạo | `Không thể tạo cuộc họp. Vui lòng thử lại.` | BE |
| `MSG36` | 500 | `PUT /api/meetings/{id}` | Không lưu được khi sửa | `Không thể cập nhật cuộc họp. Vui lòng thử lại.` | BE |
| `MSG37` | 500 | `GET /api/meetings/{id}`, `PUT /api/meetings/{id}` | Không tải được chi tiết cuộc họp. Ở `GET` gồm cả lỗi khi kiểm tra tài khoản đang hoạt động; ở `PUT` chỉ khi bước kiểm tra trạng thái không đọc được cuộc họp | `Không thể tải thông tin cuộc họp. Vui lòng thử lại.` | BE |
| `MSG38` | 500 | `GET /api/meetings` | Không tải được danh sách (kể cả lỗi khi kiểm tra tài khoản đang hoạt động) | `Không thể tải danh sách cuộc họp. Vui lòng thử lại.` | BE |

"Không tìm thấy cuộc họp" và "không có quyền xem cuộc họp" **không có mã**: API trả `404` không
body để không lộ sự tồn tại của cuộc họp (AGENTS.md, mục *403 hay 404*).

### Thông báo trong ứng dụng — UC-76 … UC-78 (`/api/notifications`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG39` | 400 | `GET /api/notifications` | Không thể hiển thị phần danh sách thông báo được yêu cầu — kèm `errors` | `Trang thông báo được yêu cầu không khả dụng.` | BE |
| `MSG40` | 500 | mọi endpoint `/api/notifications/*` | Lỗi database khi kiểm tra tài khoản đang hoạt động | `Không thể tải thông báo. Vui lòng thử lại.` | BE |

### Luồng cuộc họp — UC-17, UC-18, UC-19 (`/api/meetings`)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG41` | 409 | GET readiness, POST SubmitForApproval | Cuộc họp không còn ở Draft hoặc Rejected nên không thể gửi duyệt | `Cuộc họp không còn ở trạng thái Draft hoặc Rejected.` | BE |
| `MSG42` | 503 | POST SubmitForApproval | Không lưu được yêu cầu gửi duyệt | `Không thể chuyển trạng thái cuộc họp. Vui lòng thử lại.` | BE |
| `MSG43` | 200 | POST Approve | Duyệt cuộc họp thành công | `Đã duyệt cuộc họp.` | BE |
| `MSG44` | 200 | POST Reject | Từ chối cuộc họp thành công | `Đã từ chối cuộc họp.` | BE |
| `MSG45` | 200 | POST Publish | Công bố cuộc họp thành công | `Đã công bố cuộc họp.` | BE |
| `MSG46` | 403 | POST Publish | Organizer còn đọc được meeting nhưng mất `MeetingCreator` | `Cuộc họp này không còn có thể công bố.` | BE |
| `MSG46` | 409 | POST Publish | Meeting không còn Approved | `Cuộc họp này không còn có thể công bố.` | BE |
| `MSG47` | 503 | POST Publish | Không lưu được yêu cầu công bố | `Không thể chuyển trạng thái cuộc họp. Vui lòng thử lại.` | BE |
| `MSG78` | 200 | POST SubmitForApproval | Gửi duyệt cuộc họp thành công | `Đã gửi cuộc họp để duyệt.` | BE |
| `MSG79` | 200 | POST ReturnToDraft | Đưa cuộc họp về Draft thành công | `Đã đưa cuộc họp về bản nháp.` | BE |
| `MSG80` | 400 | POST transitions | JSON, action, GUID hoặc field không hợp lệ | `Yêu cầu chuyển trạng thái không hợp lệ.` | BE |
| `MSG81` | 400 | POST SubmitForApproval | Thông tin cấp cuộc họp chưa sẵn sàng — kèm `errors`, kể cả `plannedStartTime` khi giờ bắt đầu đã qua | `Cuộc họp chưa đủ thông tin để gửi duyệt.` | BE |
| `MSG82` | 400 | POST SubmitForApproval | Người duyệt inactive, thiếu `MeetingApprover` hoặc trùng Organizer | `Người duyệt không hợp lệ hoặc không còn quyền duyệt cuộc họp.` | BE |
| `MSG83` | 400 | POST Reject | Lý do từ chối bị thiếu hoặc chỉ có khoảng trắng | `Cần nhập lý do từ chối.` | BE |
| `MSG84` | 400 | POST Reject | Lý do từ chối dài hơn 1.000 ký tự sau khi trim | `Lý do từ chối không được vượt quá 1.000 ký tự.` | BE |
| `MSG85` | 403 | GET readiness, POST transitions, participant mutations/editor-options | Caller không có quyền thực hiện action — kể cả POST Cancel của người không (còn) là Organizer (SCRUM-150) | `Bạn không có quyền thực hiện thao tác này.` | BE |
| `MSG86` | 400 | GET history | Query phân trang history không hợp lệ | `Tham số truy vấn không hợp lệ.` | BE |
| `MSG87` | 413 | POST transitions, PUT meeting, POST meeting, `POST /api/calendar/slots`, `…/slots/draft` | Body JSON vượt quá 64 KiB | `Nội dung JSON vượt quá 64 KiB.` | BE |
| `MSG88` | 503 | POST Approve, Reject, ReturnToDraft, TransferOrganizer | Không lưu được transition | `Không thể chuyển trạng thái cuộc họp. Vui lòng thử lại.` | BE |
| `MSG89` | 200 | POST TransferOrganizer | Chuyển meeting Approved từ Organizer inactive sang Organizer mới thành công | `Đã chuyển cuộc họp cho người tổ chức mới.` | BE |
| `MSG130` | 503 | GET approvers | Không tải được danh sách người duyệt hoặc không kiểm tra được quyền truy cập | `Không thể tải danh sách người duyệt. Vui lòng thử lại.` | BE |
| `MSG131` | 503 | GET readiness, POST transitions, GET history | Không kiểm tra được trạng thái active của tài khoản | `Không thể kiểm tra tài khoản để thực hiện thao tác cuộc họp. Vui lòng thử lại.` | BE |
| `MSG132` | 409 | POST Approve, Reject | Approval cycle không còn chờ quyết định | `Trạng thái cuộc họp đã thay đổi hoặc không cho phép thao tác này.` | BE |
| `MSG133` | 409 | POST ReturnToDraft | Trạng thái không cho về Draft hoặc approver đang chờ vẫn hợp lệ | `Trạng thái cuộc họp đã thay đổi hoặc không cho phép thao tác này.` | BE |
| `MSG134` | 400 | POST TransferOrganizer | Organizer mới không hợp lệ, inactive, thiếu MeetingCreator hoặc là Assigned Approver | `Người tổ chức mới không hợp lệ hoặc không còn quyền tạo cuộc họp.` | BE |
| `MSG135` | 409 | POST TransferOrganizer | Meeting không còn Approved hoặc Organizer hiện tại vẫn active | `Trạng thái cuộc họp đã thay đổi hoặc không cho phép thao tác này.` | BE |
| `MSG136` | 503 | GET readiness, GET history | Không tải được readiness/history | `Không thể tải dữ liệu quy trình cuộc họp. Vui lòng thử lại.` | BE |
| `MSG137` | 409 | POST Publish | Không có đúng một Chair active hoặc không có Secretary active | `Cuộc họp cần có đúng một Chủ toạ đang hoạt động và ít nhất một Thư ký đang hoạt động trước khi công bố.` | BE |
| `MSG138` | 200 | `PUT /api/meetings/{id}` | Organizer dời lịch cuộc họp `Published` (UC-14 AF-1): thời gian hoặc địa điểm đã đổi và người được mời đã có thông báo. PUT không đổi gì vẫn trả `MSG30` | `Đã dời lịch cuộc họp. Người được mời sẽ nhận thông báo.` | BE |
| `MSG261` | 200 | POST Cancel | Organizer huỷ cuộc họp trước khi bắt đầu (UC-22, SCRUM-99) | `Đã huỷ cuộc họp.` | BE |
| `MSG262` | 400 | POST Cancel | Thiếu lý do huỷ, `null` hoặc chỉ có khoảng trắng (UC-22 EX-1) | `Cần nhập lý do huỷ cuộc họp.` | BE |
| `MSG263` | 409 | POST Cancel | Cuộc họp đã bắt đầu, đã kết thúc hoặc đã huỷ (UC-22 EX-2) | `Cuộc họp này không còn có thể huỷ.` | BE |
| `MSG263` | 403 | ~~POST Cancel~~ | **Ngừng dùng ở 403** (SCRUM-150): người đọc được cuộc họp nhưng không (còn) là Organizer nay nhận `MSG85`, vì câu của `MSG263` nói về trạng thái chứ không về quyền. `409/MSG263` giữ nguyên | ~~`Cuộc họp này không còn có thể huỷ.`~~ | — |
| `MSG264` | 503 | POST Cancel | Không lưu được trạng thái và lịch sử huỷ (UC-22 EX-3) | `Không thể huỷ cuộc họp. Vui lòng thử lại.` | BE |
| `MSG345` | 400 | POST Cancel | Lý do huỷ quá 1.000 ký tự. Không có trong đặc tả UC-22, thêm cho tương ứng với `MSG84` của Reject | `Lý do huỷ không được vượt quá 1.000 ký tự.` | BE |
| `MSG496` | 409 | POST Approve, Publish | Giờ bắt đầu dự kiến của cuộc họp đã qua (bằng hoặc trước lúc này): không duyệt, không công bố; trạng thái và lịch sử giữ nguyên | `Cuộc họp đã qua giờ bắt đầu, không thể duyệt hoặc công bố.` | BE |

### Phòng họp trực tuyến — SCRUM-39, SCRUM-41 (`/api/meetings/{id}/call`)

Dùng các mã UC-43, UC-47 đã dành sẵn ở bảng dưới khi tình huống khớp; tình huống chưa có mã thì lấy
mã mới.

Các câu phòng họp tự hiện (không có response từ server) dùng `MSG328`–`MSG344`, khai báo một chỗ trong
`roomMessage` ở `frontend/src/features/calls/room/roomSupport.ts`. Màn chờ đọc trạng thái phòng từ
`GET …/call`: trạng thái `NotStarted`, `InPersonOnly` và phòng chưa cấu hình LiveKit là đúng tình huống
`POST …/call/join` từ chối, nên dùng lại `MSG117`, `MSG280`, `MSG281`; trạng thái `Ended` dùng `MSG331`, `Cancelled` dùng
`MSG350`.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG117` | 409 | `POST …/call/join`, `POST …/call/participants/{identity}/mute`, mọi thao tác ghi của `…/speaking-requests` (UC-50 EX-1) | Cuộc họp không ở trạng thái `InProgress` | `Phòng họp chỉ mở khi cuộc họp đang diễn ra.` | BE |
| `MSG118` | 500 | `POST …/call/join` | Lỗi database khi kiểm quyền vào phòng | `Không thể vào phòng họp. Vui lòng thử lại.` | BE |
| `MSG123` | 403 | `POST …/call/participants/{identity}/mute` | Người gọi được mời nhưng không phải chủ toạ | `Chỉ chủ toạ mới tắt được micro của người khác.` | BE |
| `MSG124` | 502 | `POST …/call/participants/{identity}/mute` | LiveKit không phản hồi hoặc từ chối | `Máy chủ phòng họp không phản hồi. Vui lòng thử lại.` | BE |
| `MSG280` | 409 | `POST …/call/join` | Cuộc họp hình thức `InPerson` — không có phòng trực tuyến | `Cuộc họp này họp trực tiếp nên không có phòng họp trực tuyến.` | BE |
| `MSG281` | 503 | `POST …/call/join`, `POST …/mute` | Máy chủ chưa cấu hình LiveKit | `Phòng họp trực tuyến chưa sẵn sàng. Vui lòng liên hệ quản trị viên.` | BE |
| `MSG282` | 409 | `POST …/call/participants/{identity}/mute` | Người bị tắt mic không còn trong phòng hoặc không có micro | `Người này không còn trong phòng hoặc chưa bật micro.` | BE |
| `MSG283` | 500 | `GET …/call` | Lỗi database khi tải trạng thái phòng | `Không thể tải trạng thái phòng họp. Vui lòng thử lại.` | BE |
| `MSG284` | 500 | `POST …/call/participants/{identity}/mute` | Lỗi database khi kiểm quyền tắt mic | `Không thể tắt micro. Vui lòng thử lại.` | BE |
| `MSG380` | 400 | `POST …/call/join`, `PUT …/speech-clips/{clientId}` | Khách (SCRUM-59) xin vào phòng mà chưa xác nhận đã đọc thông báo ghi âm (`recordingNoticeAcknowledged` khác JSON `true`, kể cả body không đọc được); hoặc micro của Khách gửi câu nói khi phiên Khách chưa từng xác nhận thông báo đó (SCRUM-129, ADR-0051) | `Vui lòng xác nhận đã đọc thông báo ghi âm trước khi vào phòng họp.` | BE |
| `MSG328` | — | — (FE, phòng ngắt kết nối) | Tab này tự ngắt khỏi phòng mà không qua nút Rời phòng | `Bạn đã rời phòng họp.` | FE |
| `MSG329` | — | — (FE, phòng ngắt kết nối) | Cùng tài khoản vừa vào phòng từ tab hoặc thiết bị khác (mỗi tài khoản một kết nối); có nút Vào lại | `Bạn đã vào phòng này từ tab hoặc thiết bị khác. Tab này đã rời phòng.` | FE |
| `MSG330` | — | — (FE, phòng ngắt kết nối) | Người dự bị gỡ khỏi thành phần tham dự trong lúc ở trong phòng; không có nút Vào lại | `Bạn không còn trong danh sách tham dự phòng họp này.` | FE |
| `MSG331` | — | — (FE, phòng ngắt kết nối; màn chờ khi `GET …/call` trả `Ended`) | Cuộc họp đã kết thúc: phòng bị đóng khi đang ở trong, hoặc mở link sau khi kết thúc; không có nút Vào lại | `Cuộc họp đã kết thúc, phòng họp đã đóng.` | FE |
| `MSG332` | — | — (FE, phòng ngắt kết nối) | Mất kết nối và kết nối lại không thành; có nút Vào lại | `Mất kết nối tới phòng họp.` | FE |
| `MSG333` | — | — (FE, dải báo trong phòng) | Đang mất kết nối, trình duyệt tự kết nối lại | `Mất kết nối, đang kết nối lại…` | FE |
| `MSG334` | — | — (FE, màn chờ và trong phòng) | Trình duyệt chặn quyền micro hoặc camera; `{thiết bị}` là micro, camera, hoặc "micro và camera" khi cả hai bị chặn (màn chờ báo một lần) | `Trình duyệt đang chặn {thiết bị}. Bấm biểu tượng ổ khoá cạnh thanh địa chỉ, chọn Cho phép rồi tải lại trang. Bạn vẫn có thể vào phòng để nghe.` — câu cuối bỏ khi chỉ có camera | FE |
| `MSG335` | — | — (FE, màn chờ và trong phòng) | Máy không có micro hoặc camera (hoặc cả hai) | `Không tìm thấy {thiết bị} trên máy này.` | FE |
| `MSG336` | — | — (FE, màn chờ và trong phòng) | Micro hoặc camera (hoặc cả hai) đang bị ứng dụng khác giữ | `{Thiết bị} đang được ứng dụng khác dùng (Zoom, Teams…). Đóng ứng dụng đó rồi thử lại.` | FE |
| `MSG337` | — | — (FE, màn chờ và trong phòng) | Không mở được micro hoặc camera (hoặc cả hai) vì lý do khác | `Không mở được {thiết bị}. Kiểm tra quyền ở biểu tượng ổ khoá cạnh thanh địa chỉ. Bạn vẫn có thể vào phòng để nghe.` — câu cuối bỏ khi chỉ có camera | FE |
| `MSG338` | — | — (FE, dải báo trong phòng) | Trình duyệt chặn tự phát âm thanh cho tới khi người dùng bấm vào trang; kèm nút Bấm để nghe mọi người | `Trình duyệt đang chặn phát âm thanh.` | FE |
| `MSG339` | — | — (FE, người bị tắt mic) | Chủ toạ vừa tắt micro của mình (`MSG123`/`MSG282` là phía Chủ toạ) | `Chủ toạ đã tắt micro của bạn. Bạn có thể bật lại khi cần phát biểu.` | FE |
| `MSG340` | — | — (FE, đang chia sẻ màn hình) | Người khác bắt đầu trình bày nên phần chia sẻ của mình tự dừng | `{Tên} bắt đầu trình bày, phần chia sẻ của bạn đã dừng.` | FE |
| `MSG341` | — | — (FE, nút Chia sẻ màn hình) | Không chia sẻ được màn hình (không tính khi người dùng tự huỷ hộp chọn) | `Không chia sẻ được màn hình. Vui lòng thử lại.` | FE |
| `MSG342` | — | — (FE, sau `POST …/call/participants/{identity}/mute` thành công) | Chủ toạ tắt micro người khác thành công; endpoint trả `204` không body | `Đã tắt micro của {tên}.` | FE |
| `MSG343` | — | — (FE, chat trong phòng) | Gửi tin nhắn chat qua LiveKit không thành; nội dung đang soạn được giữ | `Không gửi được tin nhắn. Vui lòng thử lại.` | FE |
| `MSG344` | — | ~~— (FE, hộp thoại Rời phòng)~~ | **Ngừng dùng** — ADR-0040: họp trực tuyến ghi theo micro từng người, phòng gọi không còn ghi âm cả cuộc gọi (SCRUM-44). Không tái cấp. | ~~`Bạn đang ghi âm cuộc họp. Bấm Dừng và lưu ở panel Bản ghi trước khi rời phòng.`~~ | — |
| `MSG350` | — | — (FE, màn chờ khi `GET …/call` trả `Cancelled`) | Mở link phòng họp của một cuộc họp đã huỷ; không có nút Vào | `Cuộc họp đã huỷ nên phòng họp không mở.` | FE |

Người không được mời vào phòng **không có mã**: API trả `404` không body, như cuộc họp không tồn
tại.

### Bản ghi cuộc họp — SCRUM-29, ADR-0041 (`/api/meetings/{id}/recordings`, `/api/recordings/{id}`)

Chi tiết: [`12-ban-ghi-cuoc-hop.md`](12-ban-ghi-cuoc-hop.md). Người không đọc được cuộc họp, hoặc
đọc được nhưng không có trong danh sách thành phần (người tạo, người duyệt), nhận `404` không body:
bản ghi là dữ liệu cá nhân của người phát biểu. Link phát (`…/audio?expires=…&signature=…`) sai
hoặc hết hạn cũng là `404` không body.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG290` | 201 | `POST …/recordings` | Thư ký lưu bản ghi (đã xác nhận đồng ý, có mục đích và hạn lưu trữ) | `Đã lưu bản ghi.` | BE |
| `MSG291` | 400 | `POST …/recordings`, `POST …/recordings/takes` | Không phải multipart, thiếu tệp, chưa xác nhận đồng ý (với mic phòng: chỉ hỏi trước lượt đầu của cuộc họp), nguồn sai, thời lượng ngoài 1 ms–24 giờ, tên tệp rỗng/quá 300 ký tự/có ký tự ẩn, trường lặp | `Thông tin bản ghi không hợp lệ.` (hoặc câu cụ thể hơn) | BE |
| `MSG292` | 415 | `POST …/recordings` | Tệp không phải mp3, m4a, aac, wav, webm, ogg, hoặc mấy byte đầu không đúng định dạng đã khai (tệp khác đổi đuôi) | `Định dạng âm thanh không được hỗ trợ. Dùng mp3, m4a, wav, webm hoặc ogg.` (byte đầu sai: `Nội dung tệp không đúng định dạng âm thanh. Dùng mp3, m4a, wav, webm hoặc ogg.`) | BE |
| `MSG293` | 413 | `POST …/recordings`, `PUT /api/recordings/{id}/parts/{n}` | Tệp, hoặc lượt ghi của mic phòng, vượt giới hạn (`Recordings:MaxUploadMegabytes`, mặc định 300 MB). FE kiểm trước khi gửi theo `maxUploadBytes` của danh sách bản ghi và hiện cùng câu | `Bản ghi vượt quá 300 MB.` | BE, FE |
| `MSG294` | 409 | `POST …/recordings` | Cuộc họp chưa diễn ra (khác `InProgress`, `Ended`) | `Chỉ lưu bản ghi khi cuộc họp đang diễn ra hoặc đã kết thúc.` | BE |
| `MSG358` | 409 | `POST …/recordings` | Cuộc họp trực tuyến (`Online`): ghi theo micro từng người, không có bản ghi phòng (ADR-0040) | `Cuộc họp trực tuyến ghi theo micro từng người, không có bản ghi phòng.` | BE |
| `MSG478` | 409 | `POST /api/meetings/{id}/recordings` | Tải tệp ghi âm lên cuộc họp kết hợp: phòng chỉ ghi trực tiếp bằng mic phòng để có giờ thực, xếp chung dòng thời gian với câu của người trực tuyến (ADR-0061) | `Họp kết hợp ghi trực tiếp bằng mic phòng để khớp giờ với lời người họp trực tuyến, không tải tệp ghi âm lên.` | BE |
| `MSG479` | 409 | `POST /api/recordings/{id}/transcribe` | Chuyển chữ bản ghi tổng hợp của họp kết hợp: chỉ để nghe, lời đã gỡ băng từ mic phòng và mic từng người ([ADR-0061](../05-decisions/0061-hop-ket-hop-mot-dong-thoi-gian.md) điểm 5) | `Bản ghi tổng hợp chỉ để nghe lại. Lời nói đã được gỡ băng từ mic phòng và mic của từng người.` | BE |
| `MSG480` | — | — (FE, màn chờ phòng họp) | Bấm Vào phòng nhưng không kết nối được tới máy chủ phòng họp (chưa từng vào, khác `MSG332`); ở lại màn chờ, bấm Vào phòng để thử lại | `Không kết nối được tới phòng họp. Vui lòng thử lại.` | FE |
| `MSG359` | 409 | `POST …/recordings/takes` | Bật mic phòng khi cuộc họp không còn đang diễn ra (ADR-0041) | `Chỉ bật mic phòng khi cuộc họp đang diễn ra.` | BE |
| `MSG360` | 409 | `POST …/recordings/takes` | Mic phòng đang ghi một lượt khác (máy khác hoặc tab khác): mỗi cuộc họp chỉ một lượt mở | `Mic phòng đang ghi ở một máy khác.` | BE |
| `MSG361` | 400 | `PUT /api/recordings/{id}/parts/{n}` | Phần gửi sai thứ tự (để lại khoảng trống, hoặc sau phần cuối), sai kích thước, hoặc phần 1 không mở đầu bằng WAV 16 kHz mono 16-bit | `Phần âm thanh gửi lên không hợp lệ.` | BE |
| `MSG362` | 409 | `PUT /api/recordings/{id}/parts/{n}` | Lượt ghi đã được lưu (tắt mic, Thư ký khác đóng hộ, hoặc server tự lưu lượt bỏ dở) nên không nhận thêm phần | `Lượt ghi này đã được lưu, không thêm tiếng vào được nữa.` | BE |
| `MSG363` | 200 | `POST /api/recordings/{id}/complete` | Tắt mic: lượt được lưu, nối vào bản ghi phòng của cuộc họp (hoặc thành bản ghi đầu tiên) và cả bản được chuyển chữ lại. Gọi lại trên lượt đã lưu vẫn trả mã này | `Đã lưu lượt ghi.` | BE |
| `MSG364` | 409 | `DELETE /api/recordings/{id}` | Xoá một lượt mic phòng còn đang ghi | `Mic phòng đang ghi lượt này. Tắt mic để lưu rồi mới xoá được.` | BE |
| `MSG365` | 200 | `POST /api/recordings/{id}/complete` | Tắt mic khi lượt chưa thu được tiếng nào: lượt bị bỏ, không lưu gì | `Mic chưa thu được tiếng nào nên lượt này không được lưu.` | BE |
| `MSG366` | 200 | `DELETE /api/recordings/{id}/takes/{take}` | Thư ký xoá một lượt ghi của bản ghi phòng: tiếng và câu của lượt đó bị cắt, câu sau dời lên, chữ sửa và tên đã gán giữ nguyên | `Đã xoá lượt ghi.` | BE |
| `MSG367` | 409 | `DELETE /api/recordings/{id}/takes/{take}` | Bản ghi chỉ còn một lượt: xoá lượt đó là xoá cả bản ghi, dùng `DELETE /api/recordings/{id}` | `Bản ghi chỉ còn một lượt ghi. Xoá cả bản ghi nếu muốn bỏ lượt này.` | BE |
| `MSG295` | 403 | `POST …/recordings`, `POST …/recordings/takes`, `POST /api/recordings/{id}/complete`, `DELETE /api/recordings/{id}` | Người trong cuộc họp nhưng không phải Thư ký hiện tại (đóng hộ một lượt mic phòng cũng chỉ Thư ký) | `Chỉ Thư ký cuộc họp được quản lý bản ghi.` | BE |
| `MSG296` | 200 | `DELETE /api/recordings/{id}` | Đã xoá audio và transcript; dòng bản ghi giữ lại làm bằng chứng. Gọi lại trên bản đã xoá vẫn trả mã này | `Đã xoá bản ghi.` | BE |
| `MSG297` | 500 | `GET …/recordings`, `GET /api/recordings/{id}/playback`, `GET /api/speech-clips/{id}/playback` | Lỗi database khi đọc; với `…/playback` của cuộc họp Mật, cả khi không ghi được `recording.played` (SCRUM-290) | `Không tải được danh sách bản ghi.` | BE |
| `MSG298` | 503 | `POST …/recordings`, `DELETE /api/recordings/{id}`, các endpoint mic phòng | Lỗi database hoặc đĩa khi lưu; tệp vừa tải lên bị xoá theo, phần mic phòng chưa nhận thì trình duyệt gửi lại | `Không lưu được thay đổi bản ghi. Vui lòng thử lại.` | BE |

### Gỡ băng — SCRUM-31 (`/api/recordings/{id}/transcript`, `/api/transcript-segments/{id}`)

Cùng quy tắc `404` như bản ghi. Người trong cuộc họp mà không phải Thư ký sửa hoặc chạy lại thì nhận
lại `MSG295` — cùng tình huống "không phải Thư ký mà quản lý bản ghi".

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG299` | 500 | `GET …/transcript` | Lỗi database khi đọc bản gỡ băng | `Không tải được bản gỡ băng.` | BE |
| `MSG300` | 202 | `POST /api/recordings/{id}/transcribe` | Đưa bản ghi (chưa có bản gỡ băng, lần trước lỗi, hoặc làm lại bản đã xong) vào hàng chờ | `Đã đưa bản ghi vào hàng chờ chuyển thành chữ.` | BE |
| `MSG301` | 409 | `POST /api/recordings/{id}/transcribe` | Bản gỡ băng đang chờ hoặc đang chạy | `Bản ghi đang chờ hoặc đang được chuyển thành chữ, chưa chạy lại được.` | BE |
| `MSG355` | 403 | `GET /api/recordings/{id}/download`, `GET …/transcript.txt`, `GET /api/meetings/{id}/speech-clips.txt` | Người trong cuộc họp nhưng không phải Chủ toạ hay Thư ký tải bản ghi hoặc bản gỡ băng về | `Chỉ Chủ toạ hoặc Thư ký được tải bản ghi và bản gỡ băng về.` | BE |
| `MSG356` | 403 | như `MSG355` | Cuộc họp Mật: không ai tải bản ghi hay bản gỡ băng về | `Bản ghi và bản gỡ băng của cuộc họp Mật không được tải về.` | BE |
| `MSG357` | 409 | `GET /api/recordings/{id}/transcript.txt` | Bản gỡ băng chưa xong (chưa có, đang chờ, đang chạy hoặc lỗi) | `Bản gỡ băng chưa xong nên chưa tải về được.` | BE |
| `MSG482` | 503 | `GET /api/recordings/{id}/download`, `GET /api/recordings/{id}/audio?download=1` | Bản ghi tải về dạng MP3 ([ADR-0069](../05-decisions/0069-ban-ghi-tong-hop-hop-truc-tuyen-tai-mp3.md)) mà server chưa chuyển được: không có ffmpeg (từ chối ngay khi xin link, không ghi nhật ký tải), hoặc ffmpeg lỗi trước byte đầu tiên | `Chưa chuyển được bản ghi sang MP3. Vui lòng thử lại sau.` | BE |
| `MSG302` | 200 | `PUT /api/transcript-segments/{id}` | Thư ký sửa chữ một đoạn; ghi người sửa và lúc sửa | `Đã lưu đoạn gỡ băng.` | BE |
| `MSG303` | 400 | `PUT /api/transcript-segments/{id}` | Nội dung rỗng hoặc quá 8000 ký tự | `Nội dung đoạn gỡ băng không hợp lệ.` | BE |
| `MSG304` | 503 | `POST …/transcribe`, `PUT /api/transcript-segments/{id}` | Lỗi database khi lưu | `Không lưu được thay đổi bản gỡ băng. Vui lòng thử lại.` | BE |
| `MSG316` | 200 | `PUT /api/recordings/{id}/speakers/{label}` | Thư ký gán (hoặc bỏ gán, `userId` và `guestId` cùng `null`) tên thật cho một giọng: người dùng hoặc Khách của cuộc họp — SCRUM-35 | `Đã gán người nói.` | BE |
| `MSG317` | 400 | `PUT /api/recordings/{id}/speakers/{label}`, `PUT /api/transcript-segments/{id}/speaker` | Người được gán không có trong danh sách thành phần hiện tại của cuộc họp, Khách không có lời mời còn hiệu lực của cuộc họp, hoặc gửi cả `userId` lẫn `guestId` (đổi người nói một câu: không gửi đúng một trong `userId`, `guestId`, `label`) | `Người được gán phải có trong danh sách cuộc họp.` | BE |

### Voice ID của chính mình — SCRUM-35 (`/api/me/voice`)

Chi tiết: [`13-nhan-dien-giong-noi.md`](13-nhan-dien-giong-noi.md). Không có route nào nhận id của người
khác. Xoá giọng mẫu của người khác (hoặc id không tồn tại) là `404` không body.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG292` | 415 | `POST /api/me/voice/samples` | Cùng tình huống như bản ghi: định dạng âm thanh không hỗ trợ | `Định dạng âm thanh không được hỗ trợ. Dùng mp3, m4a, wav, webm hoặc ogg.` | BE |
| `MSG305` | 200 | `POST /api/me/voice/consent` | Đồng ý Voice ID (gọi lại khi đã đồng ý vẫn trả mã này, không tạo dòng mới) | `Đã bật nhận diện giọng nói cho tài khoản của bạn.` | BE |
| `MSG306` | 200 | `DELETE /api/me/voice/consent` | Rút đồng ý: xoá mọi giọng mẫu và mọi gợi ý trỏ tới người này | `Đã tắt nhận diện giọng nói và xoá toàn bộ giọng mẫu.` | BE |
| `MSG307` | 201 | `POST /api/me/voice/samples` | Lưu giọng mẫu (chỉ vector đã mã hoá) | `Đã lưu giọng mẫu.` | BE |
| `MSG308` | 409 | `POST /api/me/voice/samples` | Chưa đồng ý, đã rút đồng ý, hoặc đồng ý do người thu hộ ghi nhận thay mà chưa tự xác nhận ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)) | `Cần đồng ý nhận diện giọng nói trước khi ghi giọng mẫu.` | BE |
| `MSG309` | 422 | `POST /api/me/voice/samples` | Giọng mẫu không đạt; `reason`: `too_short`, `too_quiet`, `clipped`, `multiple_speakers`, `too_long`, `unreadable_audio` — câu `message` theo từng lý do | `Giọng mẫu quá ngắn — cần ít nhất 6 giây có tiếng nói. Hãy đọc hết đoạn văn mẫu.` (ví dụ) | BE |
| `MSG310` | 409 | `POST /api/me/voice/samples` | Đã đủ 5 giọng mẫu | `Đã đủ 5 giọng mẫu. Xoá bớt rồi ghi lại.` | BE |
| `MSG311` | 200 | `DELETE /api/me/voice/samples/{id}` | Xoá một giọng mẫu của mình | `Đã xoá giọng mẫu.` | BE |
| `MSG312` | 503 | `POST /api/me/voice/samples` | Worker nhận dạng giọng nói không chạy / chưa cấu hình | `Máy chủ nhận dạng giọng nói chưa sẵn sàng. Vui lòng thử lại sau.` | BE |
| `MSG313` | 400 | `POST /api/me/voice/consent`, `POST /api/me/voice/samples` | Phiên bản thông báo không khớp (`errors.noticeVersion`), hoặc không có tệp / không phải multipart | `Thông tin gửi lên không hợp lệ.` | BE |
| `MSG314` | 500 | `GET /api/me/voice` | Lỗi database khi đọc | `Không tải được thông tin giọng nói.` | BE |
| `MSG315` | 503 | `POST`/`DELETE …/consent`, `POST`/`DELETE …/samples` | Lỗi database khi lưu | `Không lưu được thay đổi. Vui lòng thử lại.` | BE |

### Thu Voice ID hộ — ADR-0060, ADR-0071, ADR-0075 (`/api/users/{userId}/voice-collection`)

Chi tiết: [`13-nhan-dien-giong-noi.md`](13-nhan-dien-giong-noi.md#thu-giọng-mẫu-hộ--adr-0071-adr-0074). Từ
[ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md) chỉ người có quyền `VoiceCollector` thu hộ, theo người, không cần cuộc họp; đường của Thư ký cuộc họp
(`/api/meetings/{id}/voice-collection`) đã bỏ. Thiếu quyền là `403`; người không tồn tại, đã vô hiệu hoá, hay mẫu không
phải mẫu thu hộ của người đó là `404` không body. Dùng lại mã của Voice ID
cho cùng tình huống: `MSG292` (định dạng), `MSG309` (mẫu không đạt), `MSG312` (worker), `MSG313` (sai phiên bản thông báo,
thiếu tệp), `MSG314` (lỗi đọc), `MSG315` (lỗi lưu).

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG471` | — | ~~`POST /api/me/voice/proxy-consent`~~ | **Ngừng dùng** ([ADR-0060](../05-decisions/0060-thu-ky-thu-voice-id-ho.md)): không còn đồng ý thu hộ riêng, một lần đồng ý Voice ID (`MSG305`) gồm cả Thư ký thu hộ. Không tái cấp | ~~`Đã cho phép Thư ký cuộc họp thu giọng mẫu hộ bạn.`~~ | — |
| `MSG472` | — | ~~`DELETE /api/me/voice/proxy-consent`~~ | **Ngừng dùng** ([ADR-0060](../05-decisions/0060-thu-ky-thu-voice-id-ho.md)): rút đồng ý Voice ID (`MSG306`) xoá cả hai bộ mẫu. Không tái cấp | ~~`Đã rút đồng ý thu hộ và xoá mọi giọng mẫu Thư ký đã thu.`~~ | — |
| `MSG473` | 201 | `POST /api/users/{userId}/voice-collection/samples` (trước [ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md) cả `POST /api/meetings/{id}/voice-collection/{userId}/samples`) | Người có quyền Thu giọng mẫu hộ lưu một giọng mẫu thu hộ | `Đã lưu giọng mẫu thu hộ.` | BE |
| `MSG474` | 200 | `DELETE /api/users/{userId}/voice-collection/samples/{sampleId}` (trước [ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md) cả đường theo cuộc họp) | Người có quyền Thu giọng mẫu hộ xoá một mẫu thu hộ của người đó | `Đã xoá giọng mẫu thu hộ.` | BE |
| `MSG475` | 409 | `POST /api/users/{userId}/voice-collection/samples` | Người được thu đã từng có đồng ý Voice ID mà nay không dùng được cho thu hộ: đồng ý theo điều khoản trước 1.4, đã rút, hoặc kết thúc khi bị vô hiệu hoá tài khoản; chỉ họ đồng ý lại. Từ 10/12/2026 ([ADR-0104](../05-decisions/0104-nguoi-thu-ho-dong-y-dieu-khoan-thay.md)) người **chưa từng** đồng ý không còn ở đây: người thu đồng ý thay được ([ADR-0073](../05-decisions/0073-hoi-y-nguoi-duoc-thu-moi-lan-thu-ho.md) trước đó gồm cả họ) | `Người này đã từng dùng Voice ID nên cần tự đồng ý điều khoản mới ở trang Giọng nói của tôi.` | BE |
| `MSG476` | 409 | `POST /api/users/{userId}/voice-collection/samples` | Người được thu đã đủ 5 mẫu thu hộ (từ 23/11/2026, trước là 50) (tính cả mẫu Thư ký thu trong cuộc họp trước [ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md); giới hạn 5 mẫu mỗi người thu đã bỏ) | `Đã đủ 5 giọng mẫu thu hộ cho người này. Xoá bớt rồi thu lại.` | BE |
| `MSG477` | — | ~~`POST /api/meetings/{id}/voice-collection/{userId}/samples`~~ | **Ngừng dùng** ([ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md)): Thư ký cuộc họp không còn thu hộ, đường thu theo cuộc họp đã bỏ. Không tái cấp | ~~`Chỉ thu giọng mẫu hộ khi cuộc họp đã công bố hoặc đang họp.`~~ | — |
| `MSG483` | 400 | `POST /api/users/{userId}/voice-collection/samples` (cả `POST /api/meetings/{id}/voice-collection/{userId}/samples` tới khi ADR-0075 bỏ đường đó) | Mẫu thu hộ gửi lên mà không có `personAgreed=true`: người thu chưa xác nhận đã hỏi và người được thu đồng ý cho lần thu này ([ADR-0073](../05-decisions/0073-hoi-y-nguoi-duoc-thu-moi-lan-thu-ho.md)). `errors.personAgreed` | `Hãy hỏi ý người được thu và xác nhận họ đồng ý cho lần thu này trước khi lưu giọng mẫu.` | BE |
| `MSG489` | 200 | `POST /api/me/voice/confirmation` | Người được thu hộ tự xác nhận đồng ý Voice ID mà người thu đã ghi nhận thay họ ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md), PO 12/12/2026); từ đây giọng mẫu được dùng để so giọng. Phiên bản thông báo không khớp dùng lại `MSG313` | `Đã xác nhận đồng ý Voice ID. Giọng mẫu của bạn được dùng để nhận ra bạn.` | BE |
| `MSG490` | 200 | `DELETE /api/me/voice/confirmation` | Người được thu hộ từ chối đồng ý người thu đã ghi nhận thay: kết thúc như rút đồng ý, xoá mọi giọng mẫu ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)) | `Đã từ chối Voice ID và xoá toàn bộ giọng mẫu người khác thu hộ bạn.` | BE |
| `MSG491` | 409 | `POST /api/me/voice/confirmation`, `DELETE /api/me/voice/confirmation` | Không có đồng ý thu hộ nào đang chờ người gọi xác nhận: chưa từng có, tự đồng ý, đã xác nhận, đã từ chối, hoặc quá hạn 30 ngày ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)) | `Không có đồng ý Voice ID nào đang chờ bạn xác nhận.` | BE |
| `MSG492` | 200 | `PUT /api/ai-prompts/{key}` | Quản trị lưu lời dặn AI đã sửa ([ADR-0115](../05-decisions/0115-quan-tri-sua-loi-dan-ai.md)) | `Đã lưu quy tắc AI. Dự thảo tạo từ giờ dùng quy tắc mới.` | BE |
| `MSG493` | 400 | `PUT /api/ai-prompts/{key}` | Lời dặn AI không hợp lệ: để trống, dài quá 8000 ký tự, hoặc lời dặn mục tiêu/kết luận/nhiệm vụ thiếu một trong ba nhãn `MỤC TIÊU:`, `KẾT LUẬN:`, `NHIỆM VỤ:`; lý do cụ thể ở `errors.text` | `Quy tắc AI không hợp lệ.` | BE |
| `MSG494` | 500 | `PUT /api/ai-prompts/{key}`, `DELETE /api/ai-prompts/{key}` | Không lưu được lời dặn AI (cơ sở dữ liệu từ chối hoặc mất kết nối) | `Không lưu được quy tắc AI. Vui lòng thử lại.` | BE |
| `MSG495` | 200 | `DELETE /api/ai-prompts/{key}` | Quản trị khôi phục lời dặn AI về bản mặc định của hệ thống | `Đã khôi phục quy tắc mặc định.` | BE |


### Ghi âm theo micro từng người — SCRUM-109 (`/api/meetings/{id}/speech-clips`, `/api/speech-clips/{id}`, `/api/meetings/{id}/capture-mode`)

Chi tiết: [`12-ban-ghi-cuoc-hop.md`](12-ban-ghi-cuoc-hop.md#ghi-âm-theo-micro-từng-người-scrum-109). Cùng
quy tắc `404` như bản ghi: chỉ người trong danh sách cuộc họp đọc và gửi được. Dùng lại mã của gỡ băng
cho cùng tình huống: `MSG295` (sửa chữ mà không phải Thư ký), `MSG299` (lỗi đọc), `MSG302`/`MSG303`/`MSG304`
(sửa chữ một câu), và `MSG312` của Voice ID (worker chưa sẵn sàng). Câu toàn im lặng trả `204`, không body.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG295` | 403 | `PUT /api/speech-clips/{id}/text` | Người trong cuộc họp nhưng không phải Thư ký sửa chữ một câu | `Chỉ Thư ký cuộc họp được quản lý bản ghi.` | BE |
| `MSG299` | 500 | `GET …/speech-clips` | Lỗi database khi đọc | `Không tải được bản gỡ băng.` | BE |
| `MSG302` | 200 | `PUT /api/speech-clips/{id}/text` | Thư ký sửa chữ một câu; ghi người sửa và lúc sửa | `Đã lưu đoạn gỡ băng.` | BE |
| `MSG303` | 400 | `PUT /api/speech-clips/{id}/text` | Nội dung rỗng hoặc quá 8000 ký tự | `Nội dung đoạn gỡ băng không hợp lệ.` | BE |
| `MSG304` | 503 | `PUT …/speech-clips/{clientId}`, `PUT …/text`, `DELETE /api/speech-clips/{id}`, `PUT …/capture-mode` | Lỗi database khi lưu | `Không lưu được thay đổi bản gỡ băng. Vui lòng thử lại.` | BE |
| `MSG312` | 503 | `PUT …/speech-clips/{clientId}` | Worker nhận dạng giọng nói không chạy, chưa cấu hình, hoặc bận quá 30 giây; trình duyệt giữ câu và gửi lại | `Máy chủ nhận dạng giọng nói chưa sẵn sàng. Vui lòng thử lại sau.` | BE |
| `MSG318` | 200 | `PUT …/speech-clips/{clientId}` | Đã chuyển câu thành chữ và lưu (gửi lại cùng `clientId` trả lại câu đã lưu, không gỡ băng lại) | `Đã ghi câu nói.` | BE |
| `MSG319` | 400 | `PUT …/speech-clips/{clientId}` | Thân không phải âm thanh wav/webm/ogg, thiếu hoặc sai `startedAt`/`durationMs`, thời lượng ngoài 1 ms–60 giây | `Câu nói gửi lên không hợp lệ.` (hoặc câu cụ thể hơn) | BE |
| `MSG320` | 409 | `PUT …/speech-clips/{clientId}` | Cuộc họp trực tiếp (`InPerson`, ghi bằng mic phòng — ADR-0040), chưa bắt đầu, hoặc đã kết thúc quá 7 ngày (câu giữ trên máy được gửi muộn trong 7 ngày). Khách (ADR-0051): cuộc họp không đang diễn ra | `Cuộc họp trực tiếp không ghi theo micro từng người, hoặc cuộc họp không còn đang diễn ra.` | BE |
| `MSG321` | 413 | `PUT …/speech-clips/{clientId}` | Âm thanh một câu quá 3 MB | `Một câu nói tối đa 60 giây.` | BE |
| `MSG322` | 200 | `DELETE /api/speech-clips/{id}` | Người nói (thành viên hoặc Khách — ADR-0051) rút lại câu của mình, hoặc Thư ký xoá một câu | `Đã xoá câu nói.` | BE |
| `MSG323` | 403 | `DELETE /api/speech-clips/{id}` | Không phải người nói, cũng không phải Thư ký | `Chỉ người nói hoặc Thư ký được xoá câu này.` | BE |
| `MSG324` | — | ~~`PUT …/capture-mode`~~ | **Ngừng dùng** — ADR-0040: cách ghi suy ra từ hình thức họp, endpoint đã bỏ. Không tái cấp. | ~~`Đã đổi cách ghi âm.`~~ | — |
| `MSG325` | — | ~~`PUT …/capture-mode`~~ | **Ngừng dùng** — ADR-0040: cách ghi suy ra từ hình thức họp, endpoint đã bỏ. Không tái cấp. | ~~`Cuộc họp đã bắt đầu nên không đổi được cách ghi âm.`~~ | — |
| `MSG326` | — | ~~`PUT …/capture-mode`~~ | **Ngừng dùng** — ADR-0040: cách ghi suy ra từ hình thức họp, endpoint đã bỏ. Không tái cấp. | ~~`Cách ghi âm không hợp lệ.`~~ | — |
| `MSG327` | — | ~~`PUT …/capture-mode`~~ | **Ngừng dùng** — ADR-0040: cách ghi suy ra từ hình thức họp, endpoint đã bỏ. Không tái cấp. | ~~`Chỉ Chủ toạ hoặc Thư ký được đổi cách ghi âm.`~~ | — |
| `MSG351` | 200 | `PUT /api/speech-clips/{id}/exclusion` | Chủ toạ hoặc Thư ký loại một câu khỏi bản ghi (lọt tiếng hoặc lý do khác); câu không bị xoá | `Đã loại câu khỏi bản ghi.` | BE |
| `MSG352` | 200 | `PUT /api/speech-clips/{id}/exclusion` | Chủ toạ hoặc Thư ký đưa câu đã loại trở lại bản ghi | `Đã đưa câu trở lại bản ghi.` | BE |
| `MSG353` | 403 | `PUT /api/speech-clips/{id}/exclusion` | Người trong cuộc họp nhưng không phải Chủ toạ hay Thư ký | `Chỉ Chủ toạ hoặc Thư ký được loại câu khỏi bản ghi.` | BE |
| `MSG354` | 400 | `PUT /api/speech-clips/{id}/exclusion` | `reason` khác `Leak`, `Other` khi loại câu | `Lý do loại câu không hợp lệ.` | BE |


### Dự thảo AI — SCRUM-36 (`/api/meetings/{id}/summary`) · [contract](17-du-thao-bien-ban.md)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG384` | 202 | `POST /api/meetings/{id}/summary` | Chủ toạ hoặc Thư ký yêu cầu dự thảo (lần đầu hoặc tạo lại); vào hàng chờ của máy AI | `Đã gửi yêu cầu. Dự thảo sẽ tự hiện khi AI viết xong.` | BE |
| `MSG385` | 403 | `POST …/summary`, `PUT …/summary`, `POST …/summary/review` | Người trong cuộc họp nhưng không phải Chủ toạ hay Thư ký | `Chỉ Chủ toạ hoặc Thư ký được tạo, sửa và duyệt dự thảo.` | BE |
| `MSG386` | 409 | `POST …/summary` | Cuộc họp chưa kết thúc (kể cả đang diễn ra) hoặc đã huỷ — Khánh 19/11/2026, trước đó cho tạo từ lúc bắt đầu | `Chỉ tạo dự thảo khi cuộc họp đã kết thúc.` | BE |
| `MSG387` | 409 | `POST …/summary`, `PUT …/summary`, `POST …/summary/review` | Dự thảo đang chờ hoặc AI đang viết (tạo lại, sửa hay duyệt đều phải chờ) | `AI đang viết dự thảo, vui lòng chờ.` | BE |
| `MSG388` | 200 | `PUT …/summary` | Lưu phần sửa 3 mục của dự thảo; dự thảo về trạng thái chưa duyệt | `Đã lưu dự thảo.` | BE |
| `MSG389` | 400 | `PUT …/summary` | Mục trống hoặc quá dài (I: 2.000, II: 12.000, III: 8.000 ký tự) | `Nội dung dự thảo không hợp lệ.` | BE |
| `MSG390` | 409 | `PUT …/summary`, `POST …/summary/review` | Chưa có dự thảo nào viết xong | `Chưa có dự thảo để sửa hoặc duyệt.` | BE |
| `MSG391` | 200 | `POST …/summary/review` | Chủ toạ hoặc Thư ký duyệt dự thảo; từ đây người dự họp khác đọc được | `Đã duyệt dự thảo.` | BE |
| `MSG392` | 500 | `GET …/summary` | Lỗi database khi đọc dự thảo | `Không tải được dự thảo.` | BE |
| `MSG393` | 503 | `POST …/summary`, `PUT …/summary`, `POST …/summary/review` | Lỗi database khi lưu | `Không lưu được dự thảo. Vui lòng thử lại.` | BE |
| `MSG394` | 503 | `POST …/summary` | Server chưa cấu hình máy AI (`Ai:BaseUrl`, `Ai:Model`); câu báo không còn bảo liên hệ quản trị vì quản trị không có màn nào để sửa ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)) | `Máy AI chưa sẵn sàng. Vui lòng thử lại sau.` | BE |
| `MSG481` | 409 | `POST …/summary` | Cuộc họp đã kết thúc nhưng không có câu nói nào (câu micro còn giữ, dòng gỡ băng đã xong — `readiness.sentences` = 0): chỉ có chương trình và biểu quyết thì AI tự bịa phần còn lại | `Cuộc họp chưa có lời thoại nào để AI tóm tắt.` | BE |

### Biên bản — SCRUM-32 (`/api/meetings/{id}/minutes`, `/api/minutes/{id}`) · [contract](17-du-thao-bien-ban.md)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG395` | 201 | `POST /api/meetings/{id}/minutes` | Tạo (hoặc tạo lại, `rebuild: true`) bản nháp từ mẫu và dự thảo hiện có | `Đã tạo bản nháp biên bản.` | BE |
| `MSG396` | 200 | `PUT /api/minutes/{id}` | Lưu bản nháp | `Đã lưu biên bản.` | BE |
| `MSG397` | 403 | `POST …/minutes`, `PUT /api/minutes/{id}`, `POST /api/minutes/{id}/corrections` | Không phải Chủ toạ hay Thư ký, với bản người đó đọc được (đã ban hành hoặc đã thay thế); bản nháp, chờ duyệt thì `404`. Tải về không còn dùng mã này: bản đã ban hành ai đọc được cũng tải được (PO 08/11/2026) | `Chỉ Chủ toạ hoặc Thư ký được soạn biên bản.` | BE |
| `MSG398` | 409 | `POST …/minutes` | Cuộc họp chưa kết thúc (kể cả đang diễn ra) hoặc đã huỷ — Khánh 19/11/2026, trước đó cho tạo từ lúc bắt đầu | `Chỉ soạn biên bản khi cuộc họp đã kết thúc.` | BE |
| `MSG399` | 409 | `POST …/minutes` | Đã có bản nháp mà không gửi `rebuild: true` | `Cuộc họp đã có bản nháp biên bản.` | BE |
| `MSG400` | 409 | `POST …/minutes`, `PUT /api/minutes/{id}`, `POST /api/minutes/{id}/submit` | Biên bản đã gửi duyệt hoặc đã ban hành (SCRUM-33); bản bị trả lại thì sửa và gửi lại được | `Biên bản đã gửi duyệt hoặc đã ban hành, không sửa được nữa.` | BE |
| `MSG401` | 409 | `PUT /api/minutes/{id}`, `POST /api/minutes/{id}/submit`, `…/approve`, `…/reject` | `updatedAt` gửi lên khác bản trên server: có người vừa lưu hoặc vừa đổi trạng thái | `Biên bản vừa được người khác sửa. Tải lại để xem bản mới nhất.` | BE |
| `MSG402` | 400 | `PUT /api/minutes/{id}`, `POST /api/meetings/{id}/minutes` | Nội dung trống (không còn chữ sau khi lọc HTML), quá 300.000 ký tự (kể cả bản dựng từ mẫu khi tạo), hoặc thẻ lồng sâu quá 64 tầng | `Nội dung biên bản không hợp lệ.` | BE |
| `MSG403` | 500 | `GET …/minutes`, `GET /api/minutes/{id}`, `GET /api/minutes/{id}/export` | Lỗi database khi đọc hoặc dựng file, hoặc không ghi được nhật ký `minutes.downloaded` của cuộc họp `Internal` (SCRUM-282) | `Không tải được biên bản.` | BE |
| `MSG404` | 503 | `POST …/minutes`, `PUT /api/minutes/{id}`, `POST /api/minutes/{id}/submit`, `…/approve`, `…/reject`, `…/corrections` | Lỗi database khi lưu; trạng thái không đổi, không ai nhận thông báo | `Không lưu được biên bản. Vui lòng thử lại.` | BE |
| `MSG405` | 403 | `GET /api/minutes/{id}/export` | Cuộc họp Mật: biên bản chỉ xem trên màn hình, kể cả Chủ toạ, Thư ký | `Biên bản của cuộc họp Mật không được tải về.` | BE |
| `MSG406` | 400 | `GET /api/minutes/{id}/export` | `format` không phải `docx` hay `pdf` | `Chỉ tải biên bản dạng Word (docx) hoặc PDF.` | BE |
| `MSG407` | 200 | `PUT /api/transcript-segments/{id}/speaker` | Thư ký đổi người nói của riêng một câu: câu chuyển sang giọng của người đó (giọng mới nếu chưa có) hoặc về một giọng của bản ghi theo `label`; các câu khác giữ giọng của mình — SCRUM-35 | `Đã đổi người nói của câu này.` | BE |
| `MSG408` | — | ~~`PUT /api/admin/ai`~~ | **Ngừng dùng** ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)): bỏ màn Cấu hình AI, mọi dự thảo do máy AI của nhóm viết. Không tái cấp | ~~`Đã lưu cấu hình AI.`~~ | — |
| `MSG409` | — | ~~`PUT /api/admin/ai`, `POST /api/admin/ai/test`~~ | **Ngừng dùng** ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)): bỏ màn Cấu hình AI, mọi dự thảo do máy AI của nhóm viết. Không tái cấp | ~~`Cấu hình AI không hợp lệ.`~~ | — |
| `MSG410` | — | ~~`GET /api/admin/ai`~~ | **Ngừng dùng** ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)): bỏ màn Cấu hình AI, mọi dự thảo do máy AI của nhóm viết. Không tái cấp | ~~`Không tải được cấu hình AI.`~~ | — |
| `MSG411` | — | ~~`PUT /api/admin/ai`~~ | **Ngừng dùng** ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)): bỏ màn Cấu hình AI, mọi dự thảo do máy AI của nhóm viết. Không tái cấp | ~~`Không lưu được cấu hình AI. Vui lòng thử lại.`~~ | — |
| `MSG412` | — | ~~`POST /api/admin/ai/test`~~ | **Ngừng dùng** ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)): bỏ màn Cấu hình AI, mọi dự thảo do máy AI của nhóm viết. Không tái cấp | ~~`Kết nối được {model}.`~~ | — |
| `MSG413` | — | ~~`POST /api/admin/ai/test`~~ | **Ngừng dùng** ([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)): bỏ màn Cấu hình AI, mọi dự thảo do máy AI của nhóm viết. Không tái cấp | ~~*(lý do cụ thể)*~~ | — |

### Duyệt và ban hành biên bản — SCRUM-33 (`/api/minutes/{id}/submit`, `…/approve`, `…/reject`, `…/corrections`) · [contract](17-du-thao-bien-ban.md#duyệt-và-ban-hành--scrum-33)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG424` | 200 | `POST /api/minutes/{id}/submit` | Thư ký gửi bản nháp hoặc bản bị trả lại cho Chủ toạ duyệt (UC-72) | `Đã gửi biên bản cho Chủ toạ duyệt.` | BE |
| `MSG425` | 403 | `POST /api/minutes/{id}/submit` | Chủ toạ bấm gửi duyệt: chỉ Thư ký gửi (BR-135, BR-136); người không phải Chủ toạ, Thư ký nhận `404` | `Chỉ Thư ký được gửi duyệt biên bản.` | BE |
| `MSG426` | 409 | `POST /api/minutes/{id}/submit`, `…/approve` | Cuộc họp chưa kết thúc: chưa gửi duyệt, chưa ban hành được (BR-135, BR-136; ADR-0106) | `Chỉ gửi duyệt hoặc ban hành biên bản sau khi cuộc họp kết thúc.` | BE |
| `MSG427` | 200 | `POST /api/minutes/{id}/approve` | Chủ toạ duyệt: ban hành ngay, khoá; bản bị đính chính thành `Superseded` (UC-73) | `Đã duyệt và ban hành biên bản.` | BE |
| `MSG428` | 403 | `POST /api/minutes/{id}/approve`, `…/reject` | Thư ký bấm duyệt hoặc trả lại: chỉ Chủ toạ làm (BR-135, BR-136); người không phải Chủ toạ, Thư ký nhận `404` | `Chỉ Chủ toạ được duyệt hoặc trả lại biên bản.` | BE |
| `MSG429` | 409 | `POST /api/minutes/{id}/approve`, `…/reject` | Trả lại một bản không chờ duyệt, hoặc duyệt một bản đã ban hành hay đã bị thay (bản nháp, bản bị trả lại Chủ toạ duyệt thẳng được, ADR-0106) | `Biên bản không ở trạng thái chờ duyệt.` | BE |
| `MSG430` | 200 | `POST /api/minutes/{id}/reject` | Chủ toạ trả lại kèm lý do (UC-74) | `Đã trả lại biên bản cho Thư ký.` | BE |
| `MSG431` | 400 | `POST /api/minutes/{id}/reject` | Lý do trống (sau khi bỏ khoảng trắng) hoặc quá 2.000 ký tự (BR-135, BR-136) | `Nhập lý do trả lại, tối đa 2.000 ký tự.` | BE |
| `MSG432` | 201 | `POST /api/minutes/{id}/corrections` | Tạo bản đính chính từ bản đã ban hành (UC-75) | `Đã tạo bản đính chính.` | BE |
| `MSG433` | 409 | `POST /api/minutes/{id}/corrections` | Bản được chọn không phải bản đang ban hành (nháp, chờ duyệt, bị trả lại, đã thay thế) | `Chỉ đính chính được biên bản đã ban hành.` | BE |
| `MSG434` | 409 | `POST /api/minutes/{id}/corrections` | Bản đã ban hành đã có bản đính chính chưa ban hành (BR-137, BR-138) | `Biên bản đang có một bản đính chính chưa ban hành.` | BE |
| `MSG456` | 409 | `POST /api/meetings/{id}/minutes` | `rebuild: true` khi bản mới nhất là bản đính chính (BR-137, BR-138) | `Bản đính chính không tạo lại từ mẫu được, hãy sửa trực tiếp.` | BE |
| `MSG486` | 400 | `POST …/summary/review`, `POST /api/minutes/{id}/approve` | Người duyệt chưa xác nhận đã đọc nội dung (`confirmed` khác `true`): Chủ toạ, Thư ký duyệt dự thảo AI, hoặc Chủ toạ duyệt biên bản — Lộc 30/11/2026. Kiểm tra sau quyền và trạng thái, trước khi ghi; không ghi gì, không ghi audit | `Xác nhận đã đọc nội dung trước khi duyệt.` | BE |

### Ghi chú cuộc họp — SCRUM-30 (`/api/meetings/{id}/notes`) · [contract](19-ghi-chu-cuoc-hop.md)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG415` | 200 | `PUT …/notes` | Lưu ghi chú (UC-28 Main Flow) | `Đã lưu ghi chú.` | BE |
| `MSG416` | 403 | `PUT …/notes` | Người đọc được cuộc họp nhưng không phải Thư ký hiện tại ghi chú: Chủ toạ, hoặc Thư ký vừa bị thay (EX-1). `GET` của người không phải Chủ toạ/Thư ký vẫn là `404`, không mã (EX-8) | `Chỉ Thư ký được ghi chú cuộc họp.` | BE |
| `MSG417` | 409 | `PUT …/notes` | Cuộc họp chưa bắt đầu, đã huỷ, hoặc đã kết thúc và đã có bản nháp biên bản (EX-2, BR-134) | `Chỉ ghi chú khi cuộc họp đang diễn ra, hoặc sau khi kết thúc mà chưa tạo bản nháp biên bản.` | BE |
| `MSG418` | 409 | `PUT …/notes` | `updatedAt` gửi lên không khớp ghi chú trên server: đã lưu ở cửa sổ khác, hoặc ghi chú đã có/chưa có (EX-3, UC-28) | `Ghi chú vừa được sửa ở cửa sổ khác. Tải lại để xem bản mới nhất.` | BE |
| `MSG419` | 400 | `PUT …/notes` | Quá 20.000 ký tự (EX-4, UC-28) | `Ghi chú quá dài, tối đa 20.000 ký tự.` | BE |
| `MSG420` | 409 | `PUT …/notes` | `agendaItemId` không thuộc cuộc họp hoặc mục đã bị xoá (EX-5) | `Mục nghị sự này không còn trong cuộc họp.` | BE |
| `MSG421` | 500 | `GET …/notes` | Lỗi database khi đọc (EX-6) | `Không tải được ghi chú.` | BE |
| `MSG422` | 503 | `PUT …/notes` | Lỗi database khi lưu (EX-7); FE giữ nội dung trên máy và gửi lại | `Không lưu được ghi chú. Nội dung vẫn giữ trên máy này và sẽ gửi lại.` | BE |
| `MSG423` | — | — (FE) | Mất kết nối khi đang ghi chú (AF-3, UC-28) | `Mất kết nối. Ghi chú vẫn giữ trên máy này và sẽ lưu khi có mạng lại.` | FE |

### Đăng ký phát biểu — SCRUM-27 (`/api/meetings/{id}/speaking-requests`) · [contract](20-dang-ky-phat-bieu.md)

UC-50 EX-1 (cuộc họp không `InProgress`) dùng lại `MSG117`. Người không đọc được cuộc họp, yêu cầu không thuộc cuộc họp, hoặc
thao tác của chủ yêu cầu do người khác gọi: `404`, không mã. Thành công trả hàng đợi, không mã.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG457` | 403 | `POST …/{requestId}/invite`, `/decline`, `/move-up`, `/move-down`, `/finish` (của người khác) | Người không phải Chủ toạ hiện hành gọi thao tác của Chủ toạ, kể cả Chủ toạ vừa bàn giao qua UC-34 (EX-4, BR-104–BR-106) | `Chỉ Chủ toạ hiện hành được điều hành lượt phát biểu.` | BE |
| `MSG458` | 409 | `POST …`, `DELETE …/{requestId}`, `POST …/{requestId}/start`, `/finish` (của chính mình) | Người gọi không đang kết nối phòng họp trực tuyến (UC-50 bước 2) | `Bạn cần đang ở trong phòng họp để đăng ký phát biểu.` | BE |
| `MSG459` | 409 | `POST …/{requestId}/invite` | Đã có người được mời hoặc đang phát biểu (BR-104–BR-106) | `Đang có người được mời hoặc đang phát biểu. Hãy kết thúc lượt đó trước.` | BE |
| `MSG460` | 409 | mọi thao tác trên một yêu cầu | Yêu cầu không ở trạng thái thao tác đó áp dụng (đã hạ tay, đã kết thúc, chưa được mời…) | `Yêu cầu phát biểu này đã thay đổi. Hãy tải lại danh sách.` | BE |
| `MSG461` | 500 | `GET …/speaking-requests` | Lỗi database khi đọc hàng đợi | `Không tải được danh sách phát biểu. Vui lòng thử lại.` | BE |
| `MSG462` | 503 | mọi thao tác ghi | Lỗi database khi lưu; không có gì thay đổi | `Không lưu được thay đổi lượt phát biểu. Vui lòng thử lại.` | BE |

### Nhật ký hệ thống — SCRUM-16 (`/api/audit-log`) · [contract](21-nhat-ky-kiem-toan.md)

Thiếu quyền *Quản trị người dùng* trả `403` không mã, như mọi endpoint sau `AdminUsers`. Không có dòng nào khớp (AF-3)
là `200` với danh sách rỗng, không mã — màn hình tự hiện câu.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG469` | 400 | `GET /api/audit-log` | UC-12 EX-1: `from` sau `to`, thời điểm sai định dạng, `actor`/`action` không hợp lệ, `q` quá 100 ký tự, `page`/`pageSize` ngoài khoảng, tham số lạ hoặc gửi hai lần; kèm `errors` theo tên tham số | `Bộ lọc nhật ký không hợp lệ. Kiểm tra khoảng thời gian và các giá trị đã chọn.` | BE |
| `MSG470` | 500 | `GET /api/audit-log`, `GET /api/audit-log/{id}/ai-input` | UC-12 EX-2: lỗi database khi đọc nhật ký, kể cả khi mở hồ sơ đầu vào AI của một dòng *Tạo dự thảo AI* (Lộc 12/12/2026, [ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)) | `Không tải được nhật ký hệ thống. Vui lòng thử lại.` | BE |

### Chia sẻ lịch — SCRUM-142 (`/api/calendar/shares`, `/api/calendar/share-candidates`, `/api/calendar/shared-week`) · [contract](23-chia-se-lich.md)

Người không phải một trong hai bên của chia sẻ, chủ lịch là chính mình / không tồn tại / bị vô hiệu hoá (UC-80a EX-4), và bên gửi
gọi `accept`/`decline` trên yêu cầu của chính mình (UC-80c EX-1): `404`, không mã. Query `share-candidates` sai, `week` sai định
dạng: `400`, không mã. Danh sách và tuần đọc được trả `200`, không mã.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG435` | 201 | `POST /api/calendar/shares` | Gửi yêu cầu xem lịch (UC-80a) | `Đã gửi yêu cầu xem lịch.` | BE |
| `MSG441` | 201 | `POST /api/calendar/shares/direct` | Chủ lịch tự chia sẻ, Mốc 1, chờ bên nhận (UC-80b) | `Đã chia sẻ lịch. Đang chờ bên nhận đồng ý.` | BE |
| `MSG436` | 200 | `POST …/{id}/accept` | Chấp nhận yêu cầu hoặc chia sẻ (UC-80c) | `Đã chấp nhận chia sẻ lịch.` | BE |
| `MSG442` | 200 | `POST …/{id}/accept`, `PATCH …/{id}` | Duyệt thay đổi đang chờ (UC-80c AF-1) hoặc chủ lịch đổi ngay (UC-80d AF-1) | `Đã cập nhật chia sẻ lịch.` | BE |
| `MSG437` | 200 | `POST …/{id}/decline` | Từ chối yêu cầu hoặc chia sẻ (UC-80c) | `Đã từ chối yêu cầu chia sẻ.` | BE |
| `MSG452` | 200 | `POST …/{id}/decline` | Từ chối thay đổi đang chờ (UC-80c AF-1) | `Đã từ chối thay đổi chia sẻ.` | BE |
| `MSG454` | 201 | `PATCH …/{id}` | Bên xem xin nâng mốc hoặc gia hạn (UC-80d) | `Đã gửi yêu cầu thay đổi chia sẻ.` | BE |
| `MSG438` | 200 | `POST …/{id}/withdraw` | Bên gửi rút yêu cầu hoặc thay đổi đang chờ (UC-80e) | `Đã rút yêu cầu chia sẻ lịch.` | BE |
| `MSG451` | 200 | `POST …/{id}/end` | Một trong hai bên ngừng chia sẻ (UC-80e AF-1) | `Đã ngừng chia sẻ lịch.` | BE |
| `MSG443` | 400 | `POST /api/calendar/shares`, `…/direct`, `…/{id}/accept`, `PATCH …/{id}` | Mốc hoặc khoảng ngày không hợp lệ (BR-140, BR-141, UC-80a): thiếu, sai, quá 365 ngày, bắt đầu trong quá khứ, rộng hơn khi chấp nhận, bên xem hạ mốc, đổi mà không đổi gì | `Khoảng ngày không đúng.` | BE |
| `MSG455` | 400 | `POST …/direct` | Bên nhận là chính mình, không tồn tại, bị vô hiệu hoá hoặc không có quyền tạo cuộc họp (UC-80b EX-1) | `Người này không nhận được chia sẻ lịch.` | BE |
| `MSG498` | 400 | `GET …/shared-week` | `week` đúng định dạng nhưng ngoài khoảng 01/01/2000 – 31/12/2100 (UC-81c); trước đây ngày ở hai đầu lịch (`0001-01-01`, `9999-12-31`) làm server lỗi `500` | `Tuần cần xem phải nằm trong khoảng 01/01/2000 – 31/12/2100.` | BE |
| `MSG448` | 403 | `POST /api/calendar/shares`, `GET …/share-candidates?purpose=request`, `GET …/shared-week` | Người gọi không có quyền tạo cuộc họp (BR-140, BR-141) | `Bạn cần quyền tạo cuộc họp để thực hiện thao tác này.` | BE |
| `MSG449` | 409 | `POST /api/calendar/shares`, `…/direct` | Đã có chia sẻ Chờ đồng ý hoặc Đang hiệu lực cùng chiều (BR-142, BR-143), kể cả hai yêu cầu cùng lúc | `Đã có chia sẻ chờ hoặc hiệu lực với người này.` | BE |
| `MSG450` | 409 | `POST …/{id}/accept`, `/decline`, `/withdraw`, `/end`, `PATCH …/{id}` | Thao tác không hợp trạng thái: đã đóng, đã qua ngày kết thúc (BR-142, BR-143), đã dừng (BR-142, BR-143), không có gì đang chờ, đã có thay đổi chờ, duyệt một thay đổi chờ không còn hợp với khoảng hiện tại (UC-80c AF-1, chủ lịch đã dời ngày) | `Không thể thực hiện ở trạng thái hiện tại của chia sẻ.` | BE |
| `MSG468` | 409 | `POST …/{id}/accept` | Tài khoản người gửi lời mời đã bị vô hiệu hoá; chỉ Từ chối được (UC-80c EX-5) | `Tài khoản người gửi đã bị vô hiệu hoá nên không chấp nhận được.` | BE |
| `MSG453` | 500 | `GET /api/calendar/shares`, `GET …/shared-week` | Lỗi database khi đọc chia sẻ hoặc tuần (UC-80f EX-1, UC-81c EX-1) | `Không tải được dữ liệu chia sẻ lịch. Vui lòng thử lại.` | BE |
| `MSG467` | 500 | `GET /api/calendar/share-candidates` | Lỗi database khi đọc danh sách người (UC-80a, UC-80b EX-6) | `Không tải được danh sách người.` | BE |
| `MSG447` | 503 | mọi `POST`/`PATCH` của `/api/calendar/shares` | Lỗi database khi lưu; không ai được báo | `Không lưu được dữ liệu chia sẻ lịch. Vui lòng thử lại.` | BE |
| `MSG439` | — | — (FE) | Nhãn "Đã dừng" của một chia sẻ `status = Stopped` (UC-80f, UC-81c); BE chỉ trả `status` | `Chia sẻ lịch đã dừng vì người xem không còn quyền tạo cuộc họp hoặc tài khoản bị vô hiệu hoá. Hãy xin chia sẻ mới.` | FE |

### Tìm giờ họp — SCRUM-137 (`/api/calendar/slots`) · [contract](24-tim-gio-hop.md)

Không đăng nhập: `401`, không mã. Body không phải JSON: `415`/`MSG34`; vượt 64 KiB: `413`/`MSG87`; JSON hỏng hoặc sai kiểu: `400`/`MSG444` khi tìm, `400`/`MSG31` khi tạo nháp (không kèm `errors`). Kết quả tìm đọc được trả `200`; chỉ khi
không có khung hợp với tất cả mới kèm `MSG445`. UC-81b dùng lại các mã của UC-13 (`MSG29`, `MSG31`, `MSG35`, `MSG277`) vì đi qua
bước 5–6 của UC-13; không cấp mã mới.

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG445` | 200 | `POST /api/calendar/slots` | Không khung nào hợp với mọi người được tính; trả các khung nhiều người rảnh nhất kèm ai bận / chưa biết (UC-81a AF-1) | `Không có khung giờ nào hợp với tất cả. Đang hiện các khung nhiều người dự được nhất.` | BE |
| `MSG444` | 400 | `POST /api/calendar/slots` | Tham số tìm sai UC-81a (số người, người không tồn tại/bị vô hiệu hoá, thời lượng, khoảng ngày, thứ, giờ làm việc, nghỉ trưa, đệm, bước), kèm `errors` theo tên trường (UC-81a EX-1) | `Thông tin tìm giờ họp không hợp lệ. Kiểm tra các trường được đánh dấu.` | BE |
| `MSG448` | 403 | `POST /api/calendar/slots`, `…/slots/draft` | Người gọi không có quyền tạo cuộc họp (UC-81a EX-2, UC-81b EX-2, BR-140, BR-141) | `Bạn cần quyền tạo cuộc họp để thực hiện thao tác này.` | BE |
| `MSG453` | 500 | `POST /api/calendar/slots`, `…/slots/draft` | Lỗi database khi đọc tài khoản, chia sẻ hoặc cuộc họp (UC-81a EX-3, UC-81b EX-3) | `Không tải được dữ liệu chia sẻ lịch. Vui lòng thử lại.` | BE |
| `MSG29` | 201 | `POST /api/calendar/slots/draft` | Tạo cuộc họp Nháp từ khung giờ (UC-81b) | `Tạo cuộc họp thành công.` | BE |
| `MSG446` | 409 | `POST /api/calendar/slots/draft` | Có người được tính nay bận hoặc chưa biết mà lúc tìm không như vậy (`acceptedBusyUserIds`); câu giống nhau dù có họp không được tiết lộ hay không (UC-81b EX-1, BR-148) | `Khung giờ này không còn trống. Hãy chọn khung khác.` | BE |
| `MSG31` | 400 | `POST /api/calendar/slots/draft` | Giá trị cuộc họp sai (UC-13 EX-1, kể cả giờ bắt đầu đã qua kể từ lúc tìm) hoặc giờ/đệm/`acceptedBusyUserIds` sai, kèm `errors` | `Thông tin cuộc họp không hợp lệ.` | BE |
| `MSG277` | 400 | `POST /api/calendar/slots/draft` | Danh sách người mời sai: không 1–10 người, trùng, có chính mình, hoặc người không tồn tại / bị vô hiệu hoá (UC-13 EX-3), kèm `errors` | `Danh sách thành phần tham dự không hợp lệ.` | BE |
| `MSG35` | 500 | `POST /api/calendar/slots/draft` | Không lưu được cuộc họp (UC-81b EX-4) | `Không thể tạo cuộc họp. Vui lòng thử lại.` | BE |

### Báo cáo và thống kê — SCRUM-38 (`/api/reports/meetings`, `/api/reports/query`) · [contract](22-bao-cao-thong-ke.md)

| Mã | HTTP | Endpoint | Tình huống | `message` | Trạng thái |
|---|---|---|---|---|---|
| `MSG463` | 400 | `GET /api/reports/meetings`, `GET /api/reports/query`, và `…/export` của cả hai | `from`/`to` sai dạng `yyyy-MM`, chỉ gửi một trong hai, tháng bắt đầu sau tháng kết thúc, hoặc quá 24 tháng (UC-79a EX-1, UC-79b EX-1) | `Khoảng thời gian không hợp lệ. Chọn tối đa 24 tháng, tháng bắt đầu không sau tháng kết thúc.` | BE |
| `MSG464` | 500 | `GET /api/reports/meetings`, `GET /api/reports/query` | Lỗi database khi đọc số liệu (UC-79a EX-2) | `Không tải được báo cáo. Vui lòng thử lại.` | BE |
| `MSG465` | 500 | `GET /api/reports/meetings/export`, `GET /api/reports/query/export` | Lỗi database khi đọc số liệu, dựng tệp hoặc ghi audit; không trả tệp (UC-79b EX-2, BR-009–BR-011) | `Không xuất được báo cáo. Vui lòng thử lại.` | BE |
| `MSG466` | — | — (FE) | Không có cuộc họp nào người xem đọc được trong khoảng (`total = 0`, UC-79a AF-2) | `Không có cuộc họp nào bạn xem được trong khoảng này.` | FE (đã làm) |
| `MSG484` | 400 | `GET /api/reports/query`, `GET …/export` | Tham số truy vấn báo cáo không có: `entity`, `groupBy`, `sort`, `top` (1–500) hoặc giá trị một bộ lọc mà bảng đó không có. Không đọc gì, không ghi audit | `Tham số báo cáo không hợp lệ. Chọn lại dữ liệu, cách nhóm hoặc bộ lọc.` | BE |

### Dành sẵn, chưa có code

Bảng nguồn phân bổ trong sequence diagram: các mã Agenda đã có endpoint và contract tiếng Việt ở mục Agenda phía trên; các mã còn lại chưa triển khai hoặc đã ngừng dùng như ghi chú từng dòng. Cột *Use case* theo danh mục 70 UC (10/10/2026); mã Meeting Session ghi số UC cũ. Người làm các use case còn lại dùng đúng các mã dưới đây.

| Mã | Use case | Tình huống (theo sơ đồ) |
|---|---|---|
| `MSG48` | ADR-0013 · Create Meeting Session (UC-26 cũ, đã bỏ) | *Meeting session created successfully.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG49` | ADR-0013 · Update Meeting Session (UC-27 cũ, đã bỏ) | *Meeting session updated successfully.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG50` | ADR-0013 · Cancel Meeting Session (UC-28 cũ, đã bỏ) | *Meeting session cancelled successfully.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG51` | ADR-0013 · Start Meeting Session (UC-29 cũ, đã bỏ) | *Meeting session started successfully.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG52` | ADR-0013 · End Meeting Session (UC-30 cũ, đã bỏ) | *Meeting session ended successfully.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG53` | ADR-0013 · Create / Update Meeting Session (UC-26 / UC-27 cũ, đã bỏ) | *Invalid meeting session information.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG54` | ADR-0013 · Create Meeting Session (UC-26 cũ, đã bỏ) | *Meeting sessions can no longer be added to this meeting.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG55` | ADR-0013 · Update Meeting Session (UC-27 cũ, đã bỏ) | *This meeting session can no longer be edited.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG56` | ADR-0013 · Cancel Meeting Session (UC-28 cũ, đã bỏ) | *This meeting session can no longer be cancelled.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG57` | ADR-0013 · Start Meeting Session (UC-29 cũ, đã bỏ) | *Another meeting session is already in progress. End it before starting another session.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG58` | ADR-0013 · Start Meeting Session (UC-29 cũ, đã bỏ) | *This meeting session cannot be started.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG59` | ADR-0013 · End Meeting Session (UC-30 cũ, đã bỏ) | *This meeting session cannot be ended.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG60` | UC-23a Create Agenda Item | *Agenda item created successfully.* |
| `MSG61` | UC-23b Update Agenda Item | *Agenda item updated successfully.* |
| `MSG62` | UC-23c Delete Agenda Item | *Agenda item deleted successfully.* |
| `MSG63` | UC-23d Reorder Agenda Items | *Agenda order updated successfully.* |
| `MSG64` | UC-24 Set Current Agenda Item | *Current agenda item updated successfully.* |
| `MSG65` | UC-25 Complete Agenda Item | *Agenda item completed successfully.* |
| `MSG66` | UC-23a / UC-23b | *Invalid agenda item information.* (Các lỗi trường: *Agenda item title is required.*, *One or more selected documents are not available to this meeting.*) |
| `MSG67` | UC-23a / UC-23b / UC-23c / UC-23d | *The agenda for this meeting can no longer be modified.* |
| `MSG68` | UC-23a | *Unable to create the agenda item. Please try again.* |
| `MSG69` | UC-23b | *Unable to update the agenda item. Please try again.* |
| `MSG70` | UC-23c | *Unable to delete the agenda item. Please try again.* |
| `MSG71` | UC-23d | *Unable to update the agenda order. Please try again.* |
| `MSG72` | UC-24 | *Another agenda item is already in progress. Complete it before starting another agenda item.* |
| `MSG73` | UC-24 | *This agenda item cannot be set as current.* |
| `MSG74` | UC-25 | *This agenda item cannot be completed.* |
| `MSG75` | UC-24 | *Unable to set the current agenda item. Please try again.* |
| `MSG76` | UC-25 | *Unable to complete the agenda item. Please try again.* |
| `MSG77` | ADR-0013 · Cancel Meeting Session (UC-28 cũ, đã bỏ) | *The last planned meeting session of a published meeting cannot be cancelled.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG90` | UC-19 Công bố cuộc họp | *At least one valid planned Meeting Session is required before publication.* — **Ngừng dùng**; Report 3 source-of-truth xác định Meeting Sessions là tùy chọn. Không tái sử dụng mã. |
| `MSG91` | SCRUM-19 | Mã từng được giữ cho workflow nhưng không còn tình huống backend — **Ngừng dùng**, không tái sử dụng. |
| `MSG95` | UC-29 / UC-32 | *Unable to load meeting participants. Please try again.* |
| `MSG96` | UC-30a Add Meeting Participant | *Meeting participant added successfully.* |
| `MSG97` | UC-30a | *Invalid meeting participant information.* (Lỗi: *The selected user is not available.*, *This user is already a meeting participant.*, *A valid meeting role is required.*, *The Meeting Organizer may only assign a missing Secretary during preparation.*, *Guest name and email are required.*, *Guest email is invalid.*, *This guest email is already invited to the meeting.*, *This email is already represented by an internal meeting participant.*) |
| `MSG98` | UC-30a / UC-30b / UC-30c | *The meeting participant list cannot be modified in its current status.* |
| `MSG99` | UC-30a | *Unable to add the meeting participant. Please try again.* |
| `MSG100` | UC-30b Manage Meeting Role | *Meeting role updated successfully.* |
| `MSG101` | UC-30b | *A valid meeting role is required.* |
| `MSG102` | UC-30b, UC-34 / EX-3 | *Unable to update the meeting role. Please try again.* |
| `MSG103` | UC-30c Remove Meeting Participant | *Meeting participant removed successfully.* |
| `MSG104` | UC-30c | *Unable to remove the meeting participant. Please try again.* |
| `MSG105` | UC-31 Respond to Meeting Invitation | *Meeting invitation response recorded successfully.* |
| `MSG106` | UC-31 | *Invalid meeting invitation response.* |
| `MSG107` | UC-31 | *This meeting invitation can no longer be answered.* |
| `MSG108` | UC-31 | *Unable to save the meeting invitation response. Please try again.* |
| `MSG285` | UC-31 / EX-4 · Đã triển khai SCRUM-20 | *You have already answered this invitation. Your answer cannot be changed.* |
| `MSG286` | UC-31 / EX-5 · Đã triển khai SCRUM-20 | *The Chair runs the Meeting, so no attendance confirmation is needed.* |
| `MSG109` | UC-30b / UC-30c | *The meeting must retain its required Chair and Secretary. Assign a replacement first.* |
| `MSG145` | UC-30a / Validation chi tiết · Dành sẵn | *One or more selected participants are invalid. No participants were added.* |
| `MSG146` | UC-30b / Mã dành sẵn, UC tinh gọn dùng MSG102 | *Unable to replace the Chair. Meeting roles remain unchanged.* |
| `MSG147` | UC-33 / Main Flow · Đã triển khai SCRUM-26 | *Meeting attendance saved successfully.* |
| `MSG148` | UC-33 / EX-1 · Đã triển khai SCRUM-26 | *Select Present or Absent for each submitted participant or Guest.* |
| `MSG149` | UC-33 / EX-2 · Đã triển khai SCRUM-26 | *Attendance can only be recorded while the meeting is in progress.* |
| `MSG150` | UC-33 / EX-5 · Đã triển khai SCRUM-26 | *Unable to confirm the attendance save result. Please reload the data before trying again.* |
| `MSG151` | UC-33 / EX-4, UC-33 · Đã triển khai SCRUM-26 | *The participant or attendance data has changed. Please reload and review before saving.* |
| `MSG152` | UC-30a / EX-1; UC-30b / EX-1 · Ngừng dùng — PO 20/10/2026 | *One or more selected meeting permissions are not allowed.* |
| `MSG153` | UC-30b / Main Flow · Ngừng dùng — PO 20/10/2026 | *Meeting permissions updated successfully.* |
| `MSG154` | UC-30b / Trạng thái UI không có thay đổi, không có EX riêng; UC-31 / AF-1 gửi lại đúng câu trả lời đã ghi | *No changes to save.* |
| `MSG277` | UC-13 / EX-3 · Đã triển khai SCRUM-20 | *The meeting participant list is not valid.* |
| `MSG155` | UC-21 / EX-3 cũ · Ngừng dùng 13/10/2026 | Bỏ điều kiện điểm danh đủ trước khi kết thúc theo quyết định PO; không tái sử dụng mã. |
| `MSG110` | UC-20 Start Meeting | *Meeting started successfully.* — **Đã triển khai SCRUM-69**, xem HTTP contract phía trên. |
| `MSG111` | UC-21 End Meeting | *Meeting ended successfully.* — **Đã triển khai SCRUM-69**, xem HTTP contract phía trên. |
| `MSG112` | UC-20 | *This meeting cannot be started.* — **Đã triển khai SCRUM-69**, xem HTTP contract phía trên. |
| `MSG113` | ADR-0013 · End Meeting khi còn phiên (UC-44 cũ, đã bỏ) | *Complete or cancel all unfinished meeting sessions before ending the meeting.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG114` | UC-21 | *This meeting cannot be ended.* — **Đã triển khai SCRUM-69**, xem HTTP contract phía trên. |
| `MSG115` | UC-20 | *Unable to start the meeting. Please try again.* — **Đã triển khai SCRUM-69**, xem HTTP contract phía trên. |
| `MSG116` | UC-21 | *Unable to end the meeting. Please try again.* — **Đã triển khai SCRUM-69**, xem HTTP contract phía trên. |
| `MSG117` | UC-43 Join Meeting Room · Đã triển khai SCRUM-39 | *The meeting room opens only while the meeting is in progress.* — Phòng họp chỉ mở khi cuộc họp đang diễn ra. |
| `MSG118` | UC-43 · Đã triển khai SCRUM-39 | *Unable to join the meeting room. Please try again.* |
| `MSG119` | UC-45a Manage Microphone · Ngừng dùng 29/10/2026 | **Ngừng dùng:** thay bằng `MSG334` (FE, micro và camera dùng chung một câu). Không tái cấp mã. |
| `MSG120` | UC-45b Manage Camera · Ngừng dùng 29/10/2026 | **Ngừng dùng:** thay bằng `MSG334`. Không tái cấp mã. |
| `MSG121` | UC-45c Manage Screen Sharing · Ngừng dùng 29/10/2026 | **Ngừng dùng:** thay bằng `MSG341`. Không tái cấp mã. |
| `MSG122` | UC-46 View Meeting Room Participants · Ngừng dùng 29/10/2026 | **Ngừng dùng:** bảng Người dự đọc trực tiếp từ phòng họp nên không còn dữ liệu phải tải. Không tái cấp mã. |
| `MSG123` | UC-47 Moderate Meeting Room · Đã triển khai SCRUM-39 | *You are not allowed to moderate this meeting room.* |
| `MSG124` | UC-47 · Đã triển khai SCRUM-39 | *Unable to apply the room moderation action.* |
| `MSG125` | UC-48 Use In-room Chat · Ngừng dùng 29/10/2026 | **Ngừng dùng:** thay bằng `MSG343`. Không tái cấp mã. |
| `MSG126` | UC-04 / EX-2 | *Unable to verify the guest invitation. Check the code and try again.* — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG368` | ADR-0043 · Đã hoàn tác | Đã lên `main` ở commit `a745089` rồi bị hoàn tác (`f0b5195`). Giữ cho lần làm lại ADR-0043, không cấp cho việc khác. |
| `MSG369` | ADR-0043 · Đã hoàn tác | Như `MSG368`. |
| `MSG370` | ADR-0043 · Đã hoàn tác | Như `MSG368`. |
| `MSG371` | UC-04 / EX-1 · SCRUM-116 | *The guest invitation is no longer valid.* — `Lời mời không còn hiệu lực. Vui lòng liên hệ Thư ký cuộc họp.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG372` | UC-04 / EX-4 · SCRUM-116 | *Too many incorrect codes. Request a new code.* — `Bạn đã nhập sai quá số lần cho phép. Vui lòng gửi lại mã mới.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG373` | UC-04 / EX-5 · SCRUM-116 | *Wait before requesting another code.* — `Vui lòng chờ trước khi gửi lại mã.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG374` | UC-04 / EX-3 · SCRUM-116 | *Verification could not be completed.* — `Không thể xác minh lúc này. Vui lòng thử lại sau.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG375` | UC-04 / AF-2 · SCRUM-116 | *A verification code was sent to the invited email.* — `Đã gửi mã xác minh tới email được mời.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG376` | UC-04 bước 5 · SCRUM-116 | *Display information saved.* — `Đã lưu thông tin hiển thị.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG377` | UC-04 / EX-7 · SCRUM-116 | *Invalid display information.* — `Thông tin hiển thị không hợp lệ.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG378` | UC-04 / EX-8 · SCRUM-116 | *The guest session has ended.* — `Phiên truy cập đã kết thúc. Vui lòng mở lại liên kết trong email.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. FE cũng hiện câu này khi token Khách quá hạn (`401` không body). |
| `MSG379` | UC-04 / EX-6 · SCRUM-116 | *Too many codes requested. Try again later or contact the Meeting Secretary.* — `Bạn đã yêu cầu quá số mã cho phép trong 24 giờ. Vui lòng thử lại sau hoặc liên hệ Thư ký cuộc họp.` — **Đã triển khai SCRUM-116**, xem HTTP contract phía trên. |
| `MSG380` | UC-43 · SCRUM-59 | *Please confirm that you have read the recording notice before joining.* — `Vui lòng xác nhận đã đọc thông báo ghi âm trước khi vào phòng họp.` — **Đã triển khai SCRUM-59**, xem mục Phòng họp trực tuyến phía trên. |
| `MSG381` | UC-04 / EX-9 · SCRUM-116 | *The display name was already declared.* — `Tên hiển thị đã được khai cho lời mời này và không thể đổi.` — **Đã triển khai** (PO 01/11/2026), xem HTTP contract phía trên. |
| `MSG382` | UC-35b, UC-39 · SCRUM-21 | *The file of this document is no longer in storage and cannot be opened. Please contact the administrator.* — `Tệp của tài liệu này không còn trên kho lưu trữ nên không mở được. Hãy báo quản trị viên.` — **Đã triển khai** (E2E 02/11/2026), xem mục Xem tài liệu cuộc họp phía trên. |
| `MSG383` | UC-35b · SCRUM-21 (FE) | *The browser cannot display this file. It may be damaged or in an unsupported format.* — `Trình duyệt không hiển thị được tệp này. Tệp có thể bị hỏng hoặc dùng định dạng chưa hỗ trợ.` — **Đã triển khai** (FE, E2E 02/11/2026). |
| `MSG127` | ADR-0013 · View Meeting Sessions (UC-53 cũ, đã bỏ) | *Unable to load meeting sessions. Please try again.* — **Ngừng dùng** theo ADR-0013 (bỏ Meeting Session). Không tái sử dụng mã. |
| `MSG128` | UC-26 View Meeting Agenda | *Unable to load the meeting agenda. Please try again.* |
| `MSG139` | UC-22 cũ · Ngừng dùng 13/10/2026 | Không còn gate đóng Vote trước End Meeting; không tái cấp mã. |
| `MSG140` | UC-17 Submit Meeting for Approval · EX-5 — Dành sẵn | *No eligible meeting approver is available. Please contact the administrator.* — `Chưa có người duyệt đủ điều kiện. Vui lòng liên hệ quản trị viên.` |
| `MSG141` | Ngừng dùng từ SCRUM-98 | Quy tắc cũ đã bỏ theo PO; không tái cấp mã. |
| `MSG142` | UC-23c / EX-2 · Đã triển khai SCRUM-25 | *Only Pending agenda items can be deleted.* — Chỉ được xoá mục nghị sự chưa bắt đầu. |
| `MSG143` | UC-23d / EX-2 · Đã triển khai SCRUM-25 | *The agenda order is invalid or out of date. Refresh the agenda and try again.* — Thứ tự chương trình nghị sự không hợp lệ hoặc đã cũ. Vui lòng tải lại và thử lại. Câu chữ đổi 18/10/2026 (PO 16/10/2026: sắp xếp mục ở mọi trạng thái); cùng tình huống, giữ mã. |
| `MSG144` | Ngừng dùng từ SCRUM-98 | Quy tắc cũ đã bỏ theo PO; không tái cấp mã. |
| `MSG415` | UC-28 Take Meeting Notes · Main Flow · Đã triển khai SCRUM-30 | *Note saved.* — Đã lưu ghi chú. |
| `MSG416` | UC-28 Take Meeting Notes · EX-1 · Đã triển khai SCRUM-30 | *Only the Secretary may write meeting notes.* — Chỉ Thư ký được ghi chú cuộc họp. |
| `MSG417` | UC-28 Take Meeting Notes · EX-2 · Đã triển khai SCRUM-30 | *Notes can be written only while the meeting is in progress, or after it has ended until the minutes draft is created.* — Chỉ ghi chú khi cuộc họp đang diễn ra, hoặc sau khi kết thúc mà chưa tạo bản nháp biên bản. |
| `MSG418` | UC-28 Take Meeting Notes · EX-3 · Đã triển khai SCRUM-30 | *This note was changed in another window. Reload to see the latest version.* — Ghi chú vừa được sửa ở cửa sổ khác. Tải lại để xem bản mới nhất. |
| `MSG419` | UC-28 Take Meeting Notes · EX-4 · Đã triển khai SCRUM-30 | *The note is too long. A note can hold up to 20,000 characters.* — Ghi chú quá dài, tối đa 20.000 ký tự. |
| `MSG420` | UC-28 Take Meeting Notes · EX-5 · Đã triển khai SCRUM-30 | *The selected agenda item is no longer part of this meeting.* — Mục nghị sự này không còn trong cuộc họp. |
| `MSG421` | UC-28 Take Meeting Notes · EX-6 · Đã triển khai SCRUM-30 | *Unable to load the meeting notes.* — Không tải được ghi chú. |
| `MSG422` | UC-28 Take Meeting Notes · EX-7 · Đã triển khai SCRUM-30 | *Unable to save the note. It is kept on this device and will be sent again.* — Không lưu được ghi chú. Nội dung vẫn giữ trên máy này và sẽ gửi lại. |
| `MSG423` | UC-28 Take Meeting Notes · AF-3 · Đã triển khai SCRUM-30 (FE) | *You are offline. The note is kept on this device and will be saved when the connection returns.* — Mất kết nối. Ghi chú vẫn giữ trên máy này và sẽ lưu khi có mạng lại. FE tự hiển thị. |
| `MSG424` | UC-72 Submit Meeting Minutes for Approval · Main Flow · Đã triển khai SCRUM-33 | *Minutes submitted to the Chair for approval.* — Đã gửi biên bản cho Chủ toạ duyệt. HTTP dự kiến 200. |
| `MSG425` | UC-72 Submit Meeting Minutes for Approval · EX-1 · Đã triển khai SCRUM-33 | *Only the Secretary may submit the minutes for approval.* — Chỉ Thư ký được gửi duyệt biên bản. HTTP dự kiến 403. |
| `MSG426` | UC-72 Submit Meeting Minutes for Approval · EX-2; UC-73 Approve and Issue Meeting Minutes · EX-5 · Đã triển khai SCRUM-33 | *The minutes can be submitted or issued only after the meeting has ended.* — Chỉ gửi duyệt hoặc ban hành biên bản sau khi cuộc họp kết thúc. HTTP dự kiến 409. |
| `MSG427` | UC-73 Approve and Issue Meeting Minutes · Main Flow · Đã triển khai SCRUM-33 | *Minutes approved and issued.* — Đã duyệt và ban hành biên bản. HTTP dự kiến 200. |
| `MSG428` | UC-73 / UC-74 · EX-1 · Đã triển khai SCRUM-33 | *Only the Chair may approve or return the minutes.* — Chỉ Chủ toạ được duyệt hoặc trả lại biên bản. HTTP dự kiến 403. |
| `MSG429` | UC-73 / UC-74 · EX-2 · Đã triển khai SCRUM-33 | *These minutes are not waiting for approval.* — Biên bản không ở trạng thái chờ duyệt. HTTP dự kiến 409. |
| `MSG430` | UC-74 Return Meeting Minutes for Revision · Main Flow · Đã triển khai SCRUM-33 | *Minutes returned to the Secretary.* — Đã trả lại biên bản cho Thư ký. HTTP dự kiến 200. |
| `MSG431` | UC-74 Return Meeting Minutes for Revision · EX-3 · Đã triển khai SCRUM-33 | *Enter a reason for returning the minutes, up to 2,000 characters.* — Nhập lý do trả lại, tối đa 2.000 ký tự. HTTP dự kiến 400. |
| `MSG432` | UC-75 Correct Issued Meeting Minutes · Main Flow · Đã triển khai SCRUM-33 | *Correction draft created.* — Đã tạo bản đính chính. HTTP dự kiến 201. |
| `MSG433` | UC-75 Correct Issued Meeting Minutes · EX-2 · Đã triển khai SCRUM-33 | *Only issued minutes can be corrected.* — Chỉ đính chính được biên bản đã ban hành. HTTP dự kiến 409. |
| `MSG434` | UC-75 Correct Issued Meeting Minutes · EX-3 · Đã triển khai SCRUM-33 | *A correction of these minutes is already in progress.* — Biên bản đang có một bản đính chính chưa ban hành. HTTP dự kiến 409. |
| `MSG435` | UC-80a Request Calendar Share · Main Flow · Đã triển khai SCRUM-142 (BE) | *Calendar share request sent.* — Đã gửi yêu cầu xem lịch. HTTP dự kiến 201. |
| `MSG436` | UC-80c Respond · Normal Flow · Đã triển khai SCRUM-142 (BE) | *Calendar share accepted.* — Đã chấp nhận chia sẻ lịch. HTTP dự kiến 200. |
| `MSG437` | UC-80c Respond · Normal Flow · Đã triển khai SCRUM-142 (BE) | *Calendar share request declined.* — Đã từ chối yêu cầu chia sẻ. HTTP dự kiến 200. |
| `MSG438` | UC-80e (Withdraw) · Đã triển khai SCRUM-142 (BE) | *Calendar share request withdrawn.* — Đã rút yêu cầu chia sẻ lịch. HTTP dự kiến 200. |
| `MSG439` | UC-80f (danh sách), UC-81c Normal Flow · Đã triển khai SCRUM-142 (FE hiển thị) | *This calendar share was stopped because the viewer is no longer a Member or an account was deactivated. Ask for a new share.* — Chia sẻ lịch đã dừng vì người xem không còn quyền tạo cuộc họp hoặc tài khoản bị vô hiệu hoá. Hãy xin chia sẻ mới. Câu hiện cho bên xem (nhãn ở UC-81c và danh sách chia sẻ UC-80f); nội dung thông báo gửi chủ lịch do BE đặt. Chỉ tài khoản bị vô hiệu hoá mới dừng; khoá tạm do sai mật khẩu không tính (PO 09/11/2026). |
| `MSG440` | UC-80f (danh sách), UC-81c Normal Flow — Ngừng dùng 09/11/2026 (SCRUM-142) | *This calendar share has expired. Ask for a new share.* — Chia sẻ lịch này đã hết hạn. Hãy xin chia sẻ mới. — **Ngừng dùng** theo PO 09/11/2026: hết hạn tính lúc đọc, không có trạng thái Expired, không báo. Không tái cấp. |
| `MSG441` | UC-80b Share Calendar Directly · Main Flow · Đã triển khai SCRUM-142 (BE) | *Calendar shared. Waiting for acceptance.* — Đã chia sẻ lịch. Đang chờ bên nhận đồng ý. HTTP dự kiến 201. |
| `MSG442` | UC-80d AF-1, UC-80c AF-1 · Đã triển khai SCRUM-142 (BE) | *Calendar share updated.* — Đã cập nhật chia sẻ lịch. HTTP dự kiến 200. |
| `MSG443` | UC-80a EX-3, UC-80b EX-3, UC-80c EX-3, UC-80d EX-3 · Đã triển khai SCRUM-142 (BE) | *The date range is invalid.* — Khoảng ngày không đúng. HTTP dự kiến 400. |
| `MSG444` | UC-81a Find Meeting Time Slots · EX-1 · Đã triển khai SCRUM-137 (BE) | *The meeting-time search is invalid. Check the highlighted fields.* — Thông tin tìm giờ họp không hợp lệ. Kiểm tra các trường được đánh dấu. HTTP dự kiến 400. |
| `MSG445` | UC-81a Find Meeting Time Slots · AF-1 · Đã triển khai SCRUM-137 (BE) | *No time slot fits everyone. Showing the slots with the most people free.* — Không có khung giờ nào hợp với tất cả. Đang hiện các khung nhiều người dự được nhất. HTTP dự kiến 200. |
| `MSG446` | UC-81b Create Draft · EX-1 · Đã triển khai SCRUM-137 (BE) | *This time slot is no longer free. Please choose another slot.* — Khung giờ này không còn trống. Hãy chọn khung khác. HTTP dự kiến 409. |
| `MSG447` | UC-80a EX-5, UC-80b EX-4, UC-80c EX-4, UC-80d EX-4, UC-80e EX-3 · Đã triển khai SCRUM-142 (BE) | *Unable to save the calendar sharing data. Please try again.* — Không lưu được dữ liệu chia sẻ lịch. Vui lòng thử lại. HTTP dự kiến 503. |
| `MSG448` | UC-80a EX-1, UC-81a EX-2, UC-81b EX-2, UC-81c EX-2 · Đã triển khai SCRUM-142 (BE), SCRUM-137 (BE) dùng lại | *Only a Member can do this.* — Bạn cần quyền tạo cuộc họp để thực hiện thao tác này. HTTP dự kiến 403. |
| `MSG449` | UC-80a EX-2, UC-80b EX-2 · Đã triển khai SCRUM-142 (BE) | *There is already a pending or effective share with this person.* — Đã có chia sẻ chờ hoặc hiệu lực với người này. HTTP dự kiến 409. |
| `MSG450` | UC-80c EX-2, UC-80d EX-2, UC-80e EX-2 · Đã triển khai SCRUM-142 (BE) | *This action is not allowed in the current state of the share.* — Không thể thực hiện ở trạng thái hiện tại của chia sẻ. HTTP dự kiến 409. |
| `MSG451` | UC-80e (End) · Đã triển khai SCRUM-142 (BE) | *Calendar sharing ended.* — Đã ngừng chia sẻ lịch. HTTP dự kiến 200. |
| `MSG452` | UC-80c Respond · AF-1 · Đã triển khai SCRUM-142 (BE) | *Calendar share change declined.* — Đã từ chối thay đổi chia sẻ. HTTP dự kiến 200. |
| `MSG453` | UC-80f EX-1, UC-81a EX-3, UC-81b EX-3, UC-81c EX-1 · Đã triển khai SCRUM-142 (BE), SCRUM-137 (BE) dùng lại | *Unable to load the calendar sharing data. Please try again.* — Không tải được dữ liệu chia sẻ lịch. Vui lòng thử lại. HTTP dự kiến 500. |
| `MSG454` | UC-80d Change Calendar Share · Main Flow · Đã triển khai SCRUM-142 (BE) | *Calendar share change request sent.* — Đã gửi yêu cầu thay đổi chia sẻ. HTTP dự kiến 201. |
| `MSG455` | UC-80b Share Calendar Directly · EX-1 · Đã triển khai SCRUM-142 (BE) | *This person cannot receive a calendar share.* — Người này không nhận được chia sẻ lịch. HTTP dự kiến 400. Mã mới. |
| `MSG456` | UC-70 Generate Meeting Minutes · EX mới (tạo lại bản đính chính) · Đã triển khai SCRUM-33 | *A correction cannot be rebuilt from the template. Correct it by hand.* — Bản đính chính không tạo lại từ mẫu được, hãy sửa trực tiếp. HTTP dự kiến 409. |
| `MSG457` | UC-50 Register to Speak · EX-4 · Đã triển khai SCRUM-27 | *Only the current Chair may run the speaking turns.* — Chỉ Chủ toạ hiện hành được điều hành lượt phát biểu. Mã mới. |
| `MSG458` | UC-50 Register to Speak · bước 2 · Đã triển khai SCRUM-27 | *You must be in the meeting room to register to speak.* — Bạn cần đang ở trong phòng họp để đăng ký phát biểu. Mã mới. |
| `MSG459` | UC-50 Register to Speak · bước 4 (BR-104–BR-106) · Đã triển khai SCRUM-27 | *Someone is already invited or speaking. Close that turn first.* — Đang có người được mời hoặc đang phát biểu. Mã mới. |
| `MSG460` | UC-50 Register to Speak · mọi bước trên một yêu cầu · Đã triển khai SCRUM-27 | *This speaking request has changed. Reload the list.* — Yêu cầu phát biểu này đã thay đổi. Mã mới. |
| `MSG461` | UC-50 Register to Speak · bước 3 · Đã triển khai SCRUM-27 | *Unable to load the speaking queue. Please try again.* — Không tải được danh sách phát biểu. Mã mới. |
| `MSG462` | UC-50 Register to Speak · EX-5 (lỗi lưu) · Đã triển khai SCRUM-27 | *Unable to save the speaking turn change. Please try again.* — Không lưu được thay đổi lượt phát biểu. Mã mới. |
| `MSG463` | UC-79a View Reports & Statistics · EX-1, UC-79b Export Report · EX-1 · Đã triển khai SCRUM-38 | *The report period is invalid. Choose up to 24 months, with the start month not after the end month.* — Khoảng thời gian không hợp lệ. Chọn tối đa 24 tháng, tháng bắt đầu không sau tháng kết thúc. HTTP dự kiến 400. Mã mới. |
| `MSG464` | UC-79a View Reports & Statistics · EX-2 · Đã triển khai SCRUM-38 | *Unable to load the report. Please try again.* — Không tải được báo cáo. Vui lòng thử lại. HTTP dự kiến 500. Mã mới. |
| `MSG465` | UC-79b Export Report · EX-2 · Đã triển khai SCRUM-38 | *Unable to export the report. Please try again.* — Không xuất được báo cáo. Vui lòng thử lại. HTTP dự kiến 500. Mã mới. |
| `MSG484` | UC-79a View Reports & Statistics · EX mới (truy vấn báo cáo, góp ý 22/11/2026) · Đã triển khai | *The report parameters are invalid. Choose the data, grouping or filter again.* — Tham số báo cáo không hợp lệ. Chọn lại dữ liệu, cách nhóm hoặc bộ lọc. HTTP 400. Mã mới. |
| `MSG466` | UC-79a View Reports & Statistics · AF-2 — Dành sẵn (SCRUM-38) | *There are no meetings you can view in this period.* — Không có cuộc họp nào bạn xem được trong khoảng này. FE hiển thị. Mã mới. |
| `MSG467` | UC-80a EX-6, UC-80b EX-6 · Đã triển khai SCRUM-142 (BE) | *Unable to load the candidate list.* — Không tải được danh sách người. HTTP dự kiến 500. Mã mới (PR #295). |
| `MSG468` | UC-80c EX-5 · Đã triển khai SCRUM-142 (BE) | *The sender's account has been deactivated. You cannot accept this share.* — Tài khoản người gửi đã bị vô hiệu hoá nên không chấp nhận được. HTTP dự kiến 409. Mã mới (PO 09/11/2026, PR #295). |

`MSG83` và `MSG84` đã được workflow SCRUM-19 dùng. `MSG90` và `MSG91` chỉ được giữ để không tái cấp.


## Bảng đổi mã cũ → mới

### Trong code, test và tài liệu API

| Mã cũ | Nơi dùng | Mã mới |
|---|---|---|
| `MSG01` | `/login`, `/refresh` | `MSG01` (giữ nguyên) |
| `MSG03` | `/login`, `/refresh` — tài khoản bị vô hiệu hoá | `MSG02` |
| `MSG01` | `/google` — token không verify được | `MSG03` |
| `MSG03` | `/google` — chưa liên kết | `MSG05` |
| `MSG04` | `/google` — tài khoản bị vô hiệu hoá | `MSG02` |
| `MSG01` | FE — không đăng xuất được (UC-03) | `MSG06` |
| `MSG18` | `POST /api/roles` — lỗi lưu | `MSG26` |
| `MSG18` | `PUT /api/roles/{id}` — lỗi lưu | `MSG27` |
| `MSG18` | `DELETE /api/roles/{id}` — lỗi lưu | `MSG28` |
| `MEETING_CREATED` | | `MSG29` |
| `MEETING_UPDATED` | | `MSG30` |
| `MEETING_INVALID_INFORMATION` | | `MSG31` |
| `MEETING_INVALID_QUERY` | | `MSG32` |
| `MEETING_NOT_EDITABLE` | | `MSG33` |
| `MEETING_UNSUPPORTED_CONTENT_TYPE` | | `MSG34` |
| `MEETING_CREATE_FAILED` | | `MSG35` |
| `MEETING_UPDATE_FAILED` | | `MSG36` |
| `MEETING_LOAD_FAILED` | | `MSG37` |
| `MEETING_LIST_FAILED` | | `MSG38` |
| `NOTIFICATION_INVALID_QUERY` | | `MSG39` |
| `NOTIFICATION_LOAD_FAILED` | | `MSG40` |
| `MEETING_TRANSITION_COMPLETED` | | `MSG43`, `MSG44`, `MSG45`, `MSG78`, `MSG79` theo action |
| `MEETING_STATUS_CONFLICT` | | `MSG41`, `MSG46`, `MSG132`, `MSG133` theo action |
| `MEETING_INVALID_TRANSITION_REQUEST` | | `MSG80` |
| `MEETING_SUBMISSION_NOT_READY` | | `MSG81` |
| `MEETING_APPROVER_INVALID` | | `MSG82` |
| `MEETING_REJECTION_REASON_REQUIRED` | | `MSG83` |
| `MEETING_REJECTION_REASON_TOO_LONG` | | `MSG84` |
| `MEETING_ACTION_FORBIDDEN` | | `MSG85` |
| `MEETING_INVALID_QUERY` | GET history | `MSG86` |
| `MEETING_BODY_TOO_LARGE` | | `MSG87` |
| `MEETING_WORKFLOW_FAILED` | | `MSG42`, `MSG47`, `MSG88` theo action |
| `MEETING_LOAD_FAILED` | workflow | `MSG130`, `MSG131`, `MSG136` theo endpoint |

`MSG07`–`MSG17`, `MSG19`–`MSG25` và `MSG18` của ma trận phân quyền không đổi.

### Trong đặc tả use case và sequence diagram

Dùng để vẽ lại sơ đồ. Đặc tả UC-01, UC-02, UC-03 trong
[05-use-case-specifications.md](../01-requirements/05-use-case-specifications.md) đã được sửa theo
bảng này; **các file PNG trong `docs/06-sequencediagram/` vẫn mang số mã và số UC cũ**. Cột đầu ghi số UC mới.

| Sơ đồ / đặc tả | Mã cũ | Tình huống | Mã mới |
|---|---|---|---|
| UC-01 SignIn | `MSG01` | Sai email hoặc mật khẩu | `MSG01` |
| UC-01 SignIn | `MSG03` | Tài khoản không khả dụng | `MSG02` |
| UC-01 SignIn | `MSG04` | Không có quyền truy cập hệ thống | bỏ, không có mã |
| UC-02 SignInWithGoogle | `MSG01` | Đăng nhập Google không thành công | `MSG03` |
| UC-02 SignInWithGoogle | `MSG02` | Không xác minh được tài khoản Google | `MSG04` |
| UC-02 SignInWithGoogle | `MSG03` | Tài khoản Google chưa được cấp quyền | `MSG05` |
| UC-02 SignInWithGoogle | `MSG04` | Tài khoản không khả dụng | `MSG02` |
| UC-02 SignInWithGoogle | `MSG05` | Không có quyền truy cập hệ thống | bỏ, không có mã |
| UC-03 SignOut | `MSG01` | Không thể đăng xuất | `MSG06` |
| CreateRole / UpdateRole / DeleteRole | *(không mã)* | Unable to create / update / delete role | `MSG26` / `MSG27` / `MSG28` |
| UC-13 CreateMeeting | *(không mã)* | Meeting created successfully | `MSG29` |
| UC-13 CreateMeeting | `MSG01` | Unable to create the meeting | `MSG35` |
| UC-13, UC-14 | *(không mã)* | Validation errors | `MSG31` |
| UC-14 UpdateMeeting | `MSG02` | Meeting updated successfully | `MSG30` |
| UC-14 UpdateMeeting | `MSG03` | This meeting can no longer be edited | `MSG33` |
| UC-14 UpdateMeeting | `MSG04` | Unable to update the meeting | `MSG36` |
| UC-15 ViewMeetingDetails | `MSG05` | Meeting not found | không mã — `404` không body |
| UC-15 ViewMeetingDetails | *(không mã)* | You do not have permission to view this meeting | không mã — `404` không body |
| UC-15 ViewMeetingDetails | `MSG06` | Unable to load meeting details | `MSG37` |
| UC-16 ViewMeetingList | `MSG08` | Unable to load meetings | `MSG38` |
| UC-17 SubmitMeetingForApproval | `MSG11` | This meeting can no longer be submitted | `MSG41` |
| UC-17 SubmitMeetingForApproval | `MSG12` | Unable to submit the meeting | `MSG42` |
| UC-18 ReviewMeetingApproval | `MSG13` | Meeting approved successfully | `MSG43` |
| UC-18 ReviewMeetingApproval | `MSG14` | Meeting rejected successfully | `MSG44` |
| UC-19 PublishMeeting | `MSG18` | Meeting published successfully | `MSG45` |
| UC-19 PublishMeeting | `MSG19` | This meeting can no longer be published | `MSG46` |
| UC-19 PublishMeeting | `MSG20` | Unable to publish the meeting | `MSG47` |
| UC-76 ViewNotifications | *(không mã)* | Notifications cannot be loaded | `MSG40` — hiện BE chỉ trả mã này khi lỗi ở bước kiểm tra tài khoản; lỗi đọc danh sách vẫn là `500` không body |

Sơ đồ thông báo UC-77a, UC-77b, UC-78 không ghi mã, và các nhánh lỗi lưu "đã đọc" của chúng chưa có mã
riêng trong code: mark-read trả `404` không body khi không thấy thông báo.

**ADR đã chấp nhận không được sửa**, nên
[ADR-0008](../05-decisions/0008-vai-tro-la-du-lieu.md) và
[ADR-0009](../05-decisions/0009-tu-lien-ket-google-lan-dau-theo-email.md) vẫn ghi số cũ
(`MSG03`/`MSG04`/`MSG05` của UC-01, UC-02) — tra bảng trên khi đọc.

### Tài liệu — FE-07 (UC-35, UC-36, UC-37, UC-38, UC-39, UC-40, UC-41)

Các mã dưới đây cấp cho đặc tả ngày 14/10/2026; trạng thái theo từng dòng. Mã đã triển khai có contract HTTP và câu tiếng Việt ở các bảng contract phía trên.

| Mã | Tình huống / trạng thái | Thông điệp |
|---|---|---|
| `MSG156` | UC-35a / EX-1; UC-35b / EX-1; UC-38 / EX-2 · Đã triển khai SCRUM-21, SCRUM-23, SCRUM-123 | Meeting documents are not accessible. |
| `MSG157` | UC-35a / EX-2 · Dành sẵn | Unable to load the document list. Please try again. |
| `MSG158` | UC-35b / EX-2; UC-37a / EX-3 · Dành sẵn | Unable to display the document. Please try again. |
| `MSG159` | UC-35b / EX-3 · Đã triển khai SCRUM-21 (`403`) | Secret Meeting documents can only be viewed online and cannot be downloaded. |
| `MSG160` | UC-35b / EX-4 · Dành sẵn | Unable to download the document. Please try again. |
| `MSG161` | UC-36a / Normal Flow · Đã triển khai SCRUM-107 | Documents added to the Meeting successfully. |
| `MSG162` | UC-36a / EX-1 · Đã triển khai SCRUM-107 | You no longer have permission to add documents to this Meeting. |
| `MSG163` | ADR-0020 · Ngừng dùng | Retired: document addition and Agenda Item linking are separate operations under ADR-0020. Do not reuse. |
| `MSG164` | UC-36a / EX-3 (also no file or an invalid request); UC-39 / EX-1 · Đã triển khai SCRUM-107 | Select valid PDF, DOCX or XLSX files, each no larger than 10 MB. |
| `MSG165` | UC-36a / EX-4 · Đã triển khai SCRUM-112 | One or more selected documents are already attached to the Meeting. |
| `MSG166` | UC-36a / EX-5 · Đã triển khai SCRUM-107 | Unable to add the documents. No documents were added. Please try again. |
| `MSG167` | UC-36c / Normal Flow · Đã triển khai SCRUM-112 | Document removed from the Meeting successfully. |
| `MSG168` | ADR-0020 · Ngừng dùng | Retired: Meeting Minutes no longer lock document removal under ADR-0020. Do not reuse. |
| `MSG169` | UC-36c / EX-2 · Đã triển khai SCRUM-112 | You no longer have permission to remove documents from this Meeting. |
| `MSG170` | UC-36b, UC-36d / EX-2; UC-36c / EX-3 · Đã triển khai SCRUM-112 | This document is no longer attached to the Meeting. Refresh the document list. |
| `MSG171` | UC-36c / EX-4 · Đã triển khai SCRUM-112 | Unable to remove the document. It remains attached to the Meeting. Please try again. |
| `MSG172` | UC-36a / EX-6 · Đã triển khai SCRUM-107 | Documents cannot be added after the Meeting has ended. |
| `MSG173` | ADR-0020 · Ngừng dùng | Retired: Agenda Item status no longer locks document links under ADR-0020. Do not reuse. |
| `MSG174` | UC-36a / EX-7 và UC-27 / EX-4, UC-36b / EX-7, UC-36c / EX-5, UC-36d / EX-7 · Đã triển khai SCRUM-107, SCRUM-98, SCRUM-112 | This Meeting is not accessible. |
| `MSG175` | UC-37 / EX-2; UC-40a / EX-1; UC-40b / EX-1; UC-40c / EX-1; UC-41b / EX-1; UC-41c / EX-1; UC-41d / EX-1; UC-37a / EX-1 · Đã triển khai SCRUM-111 | This personal-library item is not available. |
| `MSG176` | UC-37 / EX-1; UC-37a / EX-2 · Đã triển khai SCRUM-111 | Unable to load your personal document library. Please try again. |
| `MSG177` | UC-39 / Normal Flow · Đã triển khai SCRUM-111 | Documents uploaded to your personal library successfully. |
| `MSG178` | UC-39 / EX-3 · Đã triển khai SCRUM-111 | Unable to upload the files. No documents were added. Please try again. |
| `MSG179` | UC-39 / EX-2; UC-40c / EX-2; UC-41a / EX-2; UC-41c / EX-2 · Đã triển khai SCRUM-111 | The selected destination folder is not available in your personal library. |
| `MSG180` | UC-40a / Normal Flow · Đã triển khai SCRUM-111 | Document deleted from your personal library successfully. |
| `MSG181` | UC-40a / EX-2 · Đã triển khai SCRUM-111 | Unable to delete the document. Your personal library remains unchanged. |
| `MSG182` | Retired — document-name constraint removed · Ngừng dùng | Retired: no document-name validation is specified under this code. Do not reuse. |
| `MSG183` | UC-40b / Normal Flow · Đã triển khai SCRUM-111 | Document renamed successfully. |
| `MSG184` | UC-40b / EX-2 · Đã triển khai SCRUM-111 | Unable to rename the document. Its name remains unchanged. |
| `MSG185` | UC-40c / Normal Flow · Đã triển khai SCRUM-111 | Document moved successfully. |
| `MSG186` | UC-40c / EX-3 · Đã triển khai SCRUM-111 | Unable to move the document. Its location remains unchanged. |
| `MSG187` | UC-41a / Normal Flow · Đã triển khai SCRUM-110 | Folder created successfully. |
| `MSG188` | UC-41a / EX-1; UC-41b / EX-2 · Đã triển khai SCRUM-110 | Enter a folder name. |
| `MSG189` | UC-41a / EX-3; UC-41c / EX-4 · Đã triển khai SCRUM-110 | Folders cannot be nested more than five levels deep. |
| `MSG190` | UC-41a / EX-4 · Đã triển khai SCRUM-110 | Unable to create the folder. No folder was created. |
| `MSG191` | UC-41b / Normal Flow · Đã triển khai SCRUM-110 | Folder renamed successfully. |
| `MSG192` | UC-41b / EX-3 · Đã triển khai SCRUM-110 | Unable to rename the folder. Its name remains unchanged. |
| `MSG193` | UC-41c / EX-3 · Đã triển khai SCRUM-110 | A folder cannot be moved into itself or one of its descendants. |
| `MSG194` | UC-41c / Normal Flow · Đã triển khai SCRUM-110 | Folder moved successfully. |
| `MSG195` | UC-41c / EX-5 · Đã triển khai SCRUM-110 | Unable to move the folder. Its location remains unchanged. |
| `MSG196` | UC-41d / EX-2 · Đã triển khai SCRUM-110 | Only an empty folder can be deleted. |
| `MSG197` | UC-41d / Normal Flow · Đã triển khai SCRUM-110 | Folder deleted successfully. |
| `MSG198` | UC-41d / EX-3 · Đã triển khai SCRUM-110 | Unable to delete the folder. The folder remains unchanged. |
| `MSG199` | UC-38 / Normal Flow · Đã triển khai SCRUM-23 | Comment added successfully. |
| `MSG200` | UC-38 / EX-1 · Đã triển khai SCRUM-23 | Enter a comment. |
| `MSG201` | Retired — no separate commenting permission · Ngừng dùng | Retired: document-viewing access also permits commenting. Do not reuse. |
| `MSG202` | UC-38 / EX-3 · Đã triển khai SCRUM-23 | Unable to add the comment. No comment was saved. Please try again. |
| `MSG203` | Retired — mandatory PDF page reference removed · Ngừng dùng | Retired: a PDF comment does not require a page reference. Do not reuse. |
| `MSG204` | UC-38 / EX-4 · Đã triển khai SCRUM-23 | Unable to load the document comments. Please try again. |
| `MSG346` | UC-36a, UC-36b, UC-39, PO 27/10/2026 (hạn mức của cả hệ thống, ADR-0034; 250 GB từ 24/11/2026, ADR-0084) · Đã triển khai SCRUM-111; đặc tả đã bổ sung (BA 27/10/2026) | The system's document storage is full. No documents were uploaded. Please contact an administrator. |
| `MSG347` | UC-40b (tên phải giữ phần đuôi của tệp) · Đã triển khai SCRUM-111; đặc tả đã bổ sung (BA 27/10/2026) | The document name is not valid. It must not be blank and must keep the .pdf, .docx or .xlsx extension of the file. |
| `MSG348` | UC-41a, UC-41b, UC-38 (độ dài tối đa) · Đã triển khai SCRUM-110, SCRUM-23 | The text is longer than allowed. |


### Biểu quyết — FE-11 (UC-62a, UC-62b, UC-63–UC-67)

Các mã dưới đây được dành sẵn cho đặc tả nghiệp vụ trong Report 3 ngày 14/10/2026 và đã triển khai Backend trong SCRUM-28; HTTP của từng mã ở [bảng contract biểu quyết](#biểu-quyết--contract-backend-scrum-28).

| Mã | Nguồn / tình huống | Thông báo chuẩn |
|---|---|---|
| `MSG205` | UC-62a, UC-62b / EX-1; UC-63, UC-64 / EX-6; UC-65 / EX-7; UC-66 / EX-3; UC-67 / EX-5 · Đã triển khai SCRUM-28 | Meeting votes are not accessible. |
| `MSG206` | UC-62a / EX-2 · Đã triển khai SCRUM-28 | Unable to load the meeting votes. Please try again. |
| `MSG207` | UC-62a / AF-1 · FE hiển thị (SCRUM-28) | No votes to display. |
| `MSG208` | UC-62b / EX-2 · Đã triển khai SCRUM-28 | Unable to load the vote status or result. Please try again. |
| `MSG209` | UC-63, UC-64 / Invalid configuration · Đã triển khai SCRUM-28 | Invalid vote information. Check the highlighted fields. |
| `MSG210` | UC-63 / Normal Flow · Đã triển khai SCRUM-28 | Vote draft created successfully. |
| `MSG211` | UC-63 / AF-1 · Đã triển khai SCRUM-28 | Vote draft updated successfully. |
| `MSG212` | UC-63 / AF-2 · Đã triển khai SCRUM-28 | Vote draft deleted successfully. |
| `MSG213` | UC-63 / EX-2; UC-68a, UC-68b / EX-1 · Đã triển khai SCRUM-28 | Only Draft votes may be managed by the current Chair or Secretary while the meeting is Approved, Published or InProgress. |
| `MSG214` | UC-63 / EX-3 · Đã triển khai SCRUM-28 | Unable to create the vote draft. No draft was created. Please try again. |
| `MSG215` | UC-63 / EX-4 · Đã triển khai SCRUM-28 | Unable to update the vote draft. The draft remains unchanged. Please try again. |
| `MSG216` | UC-63 / EX-5 · Đã triển khai SCRUM-28 | Unable to delete the vote draft. The draft remains unchanged. Please try again. |
| `MSG217` | UC-64 / Normal Flow · Đã triển khai SCRUM-28 | Voting opened successfully. |
| `MSG218` | UC-64 / EX-2 · Đã triển khai SCRUM-28 | Only the current Chair can open a Draft vote while the meeting is InProgress. |
| `MSG219` | UC-64 / EX-3 · Đã triển khai SCRUM-28 | Another vote is already open in this meeting. Close it before opening this vote. |
| `MSG220` | UC-64 / EX-4 · Đã triển khai SCRUM-28 | No eligible voters are available for the selected roles. Voting was not opened. |
| `MSG221` | UC-64 / EX-5 · Đã triển khai SCRUM-28 | Unable to open voting. Voting was not opened. Please try again. |
| `MSG222` | UC-65 / EX-1 · Đã triển khai SCRUM-28 | Select one option before submitting your ballot. |
| `MSG223` | UC-65 / EX-2 · Đã triển khai SCRUM-28 | The selected option is not available for this vote. |
| `MSG224` | UC-65 / EX-3 · Đã triển khai SCRUM-28 | You are not eligible to cast a ballot in this vote. |
| `MSG225` | UC-65 / EX-4 · Đã triển khai SCRUM-28 | This vote is no longer accepting ballots. |
| `MSG226` | UC-65 / EX-5 · Đã triển khai SCRUM-28 | Your ballot has already been recorded. It cannot be changed or withdrawn. |
| `MSG227` | UC-65 / Normal Flow · Đã triển khai SCRUM-28 | Your ballot has been recorded. |
| `MSG228` | UC-65 / EX-6 · Đã triển khai SCRUM-28 | Unable to record your ballot. No ballot was recorded. Please try again. |
| `MSG229` | UC-66 / Normal Flow · Đã triển khai SCRUM-28 | Voting closed. The result is available. |
| `MSG230` | UC-66 / EX-1 · Đã triển khai SCRUM-28 | Only the current Chair can close an Open vote while the meeting is InProgress or Ended. |
| `MSG231` | UC-66 / EX-2 · Đã triển khai SCRUM-28 | Unable to close voting. The vote and saved ballots remain unchanged. Please try again. |
| `MSG232` | UC-67 / EX-1 · Đã triển khai SCRUM-28 | Select Passed, NotPassed or Deferred. |
| `MSG233` | UC-67 / EX-2 · Đã triển khai SCRUM-28 | The vote conclusion has already been recorded and cannot be changed. |
| `MSG234` | UC-67 / EX-3 · Đã triển khai SCRUM-28 | Only the current Chair can record a conclusion for a Closed vote while the meeting is InProgress or Ended. |
| `MSG235` | UC-67 / Normal Flow · Đã triển khai SCRUM-28 | Vote conclusion recorded successfully. |
| `MSG236` | UC-67 / EX-4 · Đã triển khai SCRUM-28 | Unable to record the vote conclusion. No conclusion was recorded. Please try again. |
| `MSG237` | FE-11 · Ngừng dùng | Retired: closing or cancelling the UI does not require a system message. Do not reuse. |

### Tài liệu và liên kết mục nghị sự — ADR-0020 (15/10/2026)

Bảng nguồn đặc tả dưới đây giữ thông điệp tiếng Anh để truy vết. Trạng thái triển khai theo từng dòng; riêng MSG256–MSG260 đã có Backend, contract HTTP và thông điệp tiếng Việt ở bảng phía trên.

| Mã | Nguồn / tình huống | Thông báo chuẩn |
|---|---|---|
| `MSG238` | UC-36b / Normal Flow · Đã triển khai SCRUM-112 | Documents attached to the Agenda Item successfully. |
| `MSG239` | UC-36d / Normal Flow · Đã triển khai SCRUM-112 | Document detached from the Agenda Item successfully. |
| `MSG240` | UC-36b / EX-1 · Đã triển khai SCRUM-112 | You no longer have permission to link documents in this Meeting. |
| `MSG241` | UC-36d / EX-1 · Đã triển khai SCRUM-112 | You no longer have permission to unlink documents in this Meeting. |
| `MSG242` | UC-36b, UC-36d / EX-3 · Đã triển khai SCRUM-112 | Select an available Agenda Item in this Meeting. |
| `MSG243` | UC-36b / EX-4 · Đã triển khai SCRUM-112 | One or more selected documents are already attached to the Agenda Item. |
| `MSG244` | UC-36b / EX-5 · Đã triển khai SCRUM-112 | Unable to link the document. No links were changed. Please try again. |
| `MSG245` | UC-36d / EX-5 · Đã triển khai SCRUM-112 | Unable to unlink the document. No links were changed. Please try again. |
| `MSG246` | UC-36d / EX-4 · Đã triển khai SCRUM-112 | This document is no longer linked to the selected Agenda Item. Refresh the document list. |
| `MSG247` | UC-36b, UC-36d / EX-6 · Đã triển khai SCRUM-112 | Document links cannot be changed after the Meeting has ended. |
| `MSG248` | UC-36c / EX-1 · Đã triển khai SCRUM-112 | Documents cannot be removed after the Meeting has ended. |
| `MSG249` | UC-36a / EX-2 · Đã triển khai SCRUM-112 | Select one or more available documents from your personal library. |
| `MSG250` | UC-23b / EX-4 (cũ) · **Ngừng dùng** 18/10/2026 | *Planned Duration and Presenter cannot be changed after an agenda item has started.* — Ngừng dùng theo PO 16/10/2026: mục nghị sự không còn Planned Duration. Không tái sử dụng mã. |
| `MSG251` | UC-38 / EX-5 · Đã triển khai SCRUM-23 | Comments are read-only after the Meeting has ended. |
| `MSG252` | UC-65 / EX-8 · Đã triển khai SCRUM-96 | Confirm that you have read all vote documents before casting your ballot. |
| `MSG253` | UC-42 / Main Flow · Đã triển khai SCRUM-96 | Document read confirmed. |
| `MSG254` | UC-42 / EX-1 · Đã triển khai SCRUM-96 | Scroll to the last page of the document before confirming that you have read it. |
| `MSG255` | UC-42 / EX-3 · Đã triển khai SCRUM-96 | Unable to confirm document reading. Please try again. |
| `MSG256` | UC-30b / EX-5 · Đã triển khai trong SCRUM-20 / SCRUM-97 | From publication onward, only the current Chair can hand over the Chair role while the Chair’s account is active. |
| `MSG257` | UC-34 / Main Flow · Đã triển khai trong SCRUM-20 / SCRUM-97 | Chair role handed over successfully. |
| `MSG258` | UC-34 / AF-1 · Đã triển khai trong SCRUM-97 (API trả 200, UI không hiển thị) | No participant can receive the Chair role. Add an internal participant first. |
| `MSG259` | UC-34 / EX-1 · Đã triển khai trong SCRUM-20 / SCRUM-97 | The selected participant can no longer receive the Chair role. Select another participant. |
| `MSG260` | UC-34 / EX-2 · Đã triển khai trong SCRUM-97 | You can no longer hand over the Chair role for this meeting. |
| `MSG261` | UC-22 / Main Flow · Đã triển khai trong SCRUM-99 | Meeting cancelled successfully. |
| `MSG262` | UC-22 / EX-1 · Đã triển khai trong SCRUM-99 | Enter a reason for cancelling the meeting. |
| `MSG263` | UC-22 / EX-2 · Đã triển khai trong SCRUM-99 | This meeting can no longer be cancelled. |
| `MSG264` | UC-22 / EX-3 · Đã triển khai trong SCRUM-99 | Unable to cancel the meeting. Please try again. |
| `MSG265` | UC-68a / Main Flow · Đã triển khai SCRUM-96 | Documents attached to the vote successfully. |
| `MSG266` | UC-68a / EX-3 · Đã triển khai SCRUM-96 | One or more selected documents are already attached to the vote. |
| `MSG267` | UC-68a / EX-4 · Đã triển khai SCRUM-96 | Unable to attach the documents. No documents were attached. Please try again. |
| `MSG268` | UC-68b / Main Flow · Đã triển khai SCRUM-96 | Document detached from the vote successfully. |
| `MSG269` | UC-68b / EX-2 · Đã triển khai SCRUM-96 | This document is no longer attached to the vote. Refresh the list. |
| `MSG270` | UC-68b / EX-3 · Đã triển khai SCRUM-96 | Unable to detach the document. No changes were made. Please try again. |
| `MSG271` | UC-27 / Main Flow · Đã triển khai SCRUM-98 | Agenda item conclusion saved. |
| `MSG272` | UC-27 / EX-1 · Đã triển khai SCRUM-98 | Enter a conclusion of up to 2,000 characters. |
| `MSG273` | UC-27 / EX-2 · Đã triển khai SCRUM-98 | The conclusion of this agenda item can no longer be changed. |
| `MSG274` | UC-27 / EX-3 · Đã triển khai SCRUM-98 | Unable to save the agenda item conclusion. Please try again. |
| `MSG288` | UC-36a / EX-8, UC-36a, UC-36b, UC-39; cũng UC-36b / AF-1 và UC-39 / EX-4 (PO 27/10/2026) · Đã triển khai SCRUM-107 (PO 22/10/2026) | Upload up to 10 files at a time, no larger than 100 MB in total. |
| `MSG289` | UC-33 / EX-6 · Đã triển khai SCRUM-26 | Unable to load attendance data. |

## Ghi chú: mã dùng chung có chủ ý

Các mã sau mang nhiều câu chữ hoặc nhiều nguyên nhân nhưng vẫn **một tình huống** — đúng quy tắc 2:

- `MSG01` — sai thông tin đăng nhập (`/login`) và phiên hết hạn (`/refresh`): cùng là "không xác
  thực được", khác câu chữ.
- `MSG09`, `MSG17`, `MSG20`, `MSG31`, `MSG32`, `MSG39`, `MSG94` — lỗi validation; nguyên nhân cụ thể nằm
  trong `errors` theo key.
- `MSG93` — sáu nguyên nhân (không tồn tại, hết hạn, đã dùng, bị thay thế, tài khoản bị vô hiệu
  hoá, tài khoản không có mật khẩu) gộp một mã có chủ ý: endpoint ẩn danh, phân biệt chúng chỉ giúp người dò liên kết.
- `MSG12` — ba nguyên nhân, xem [02-quan-ly-nguoi-dung-note-cho-fe.md](02-quan-ly-nguoi-dung-note-cho-fe.md).
- `MSG31` — thêm biến thể "Nội dung JSON không hợp lệ." khi PUT gửi JSON sai cú pháp (không có `errors`).

## SCRUM-98 — UC-27

MSG174 cũng áp dụng UC-27 cho cùng tình huống tài nguyên không truy cập được. MSG141, MSG144 và MSG250 ngừng dùng; không cấp lại.

| Mã | HTTP | Tình huống | Thông báo |
|---|---|---|---|
| `MSG271` | 200 | Lưu kết luận | Lưu kết luận mục nghị sự thành công. |
| `MSG272` | 400 | Kết luận/body không hợp lệ | Nhập kết luận tối đa 2.000 ký tự. |
| `MSG273` | 403 | Thiếu Chair/Secretary | Bạn không có quyền thực hiện thao tác này. |
| `MSG273` | 409 | Trạng thái hoặc biên bản khóa kết luận | Không thể sửa kết luận của mục nghị sự này nữa. |
| `MSG274` | 503 | Persistence kết luận thất bại | Không lưu được thao tác nghị sự. Vui lòng thử lại. |

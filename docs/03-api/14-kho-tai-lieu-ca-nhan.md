# Kho tài liệu cá nhân — thư mục (SCRUM-110), tài liệu (SCRUM-111)

Thuộc SCRUM-58. UC-41a–d *Manage Library Folders*; UC-37 *View Personal Document Library*, UC-39 *Upload Document to
Personal Library*, UC-40a–c *Manage Personal Documents*. Mô hình theo [ADR-0006](../05-decisions/0006-kho-tai-lieu-ca-nhan-va-quyen-doc.md)
và [ADR-0018](../05-decisions/0018-tai-lieu-khong-phien-ban-chi-giu-tham-chieu.md): dòng kho (`Document`) chỉ tham chiếu
`StoredFile` bất biến, không phiên bản, không chép byte. Sequence: `docs/06-sequencediagram/document-management/UC34_…`,
`UC36_…`, `UC71a–c_…`, `UC72a–d_…` (nhánh `docs/scrum-91-92-fe07-kho-tai-lieu`). Mã thông báo:
[danh mục](00-danh-muc-ma-thong-bao.md#kho-tài-liệu-cá-nhân--contract-backend-scrum-110-scrum-111-scrum-58).

Gắn tài liệu trong kho vào cuộc họp, gỡ, gắn mục nghị sự: [11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#scrum-58--gắn-và-gỡ-tài-liệu-của-cuộc-họp).

## Quyền

- Mọi endpoint cần bearer token của tài khoản đang hoạt động (`401`/`403` body rỗng nếu không).
- Kho **chỉ chủ sở hữu** đọc và sửa. Thư mục hay tài liệu của người khác trả **`404 MSG175`, cùng body với mục không tồn
  tại** (BR-083); thư mục đích của người khác trả `404 MSG179`.
- Khách không có kho (BR-055): mọi endpoint ở đây chỉ nhận token của tài khoản nội bộ, token Khách của UC-04 bị từ chối.
- **Quản trị viên đọc kho của tài khoản đã khoá** (PO 27/10/2026), xem [mục cuối](#quản-trị-viên-đọc-kho-của-tài-khoản-đã-khoá).

Mọi thao tác ghi trên kho của một người chạy trong một transaction có khoá theo chủ kho (`pg_advisory_xact_lock`), nên
hai lần chuyển thư mục cùng lúc không tạo được vòng lặp hay cấp thứ 6. Hạn mức dung lượng là **của cả hệ thống**, không
theo người ([ADR-0034](../05-decisions/0034-han-muc-luu-tru-toan-he-thong.md)): kiểm dưới một khoá chung lúc ghi dòng
`StoredFile`, nên hai lần tải cùng lúc không cùng lọt. Tải từ máy vào cuộc họp cũng lấy khoá này (sau khoá cuộc họp), nên thư mục tải lên của cuộc họp không bị xoá
hay chuyển đi giữa lúc đang ghi vào.

## Xem kho — `GET /api/documents?folderId=&q=&type=&meetingId=` (UC-37)

| Tham số | Ý nghĩa |
|---|---|
| `folderId` | Thư mục đang mở; bỏ trống = gốc kho |
| `q` | Tìm theo tên tài liệu, không phân biệt hoa thường và dấu (`bao cao` khớp `Báo cáo`, 20/11/2026), **trong thư mục đang mở** (AF-1). `%` và `_` là ký tự thường. Thư mục con do FE lọc theo cùng cách (`lib/search.ts`) |
| `type` | `pdf`, `docx` hoặc `xlsx` (SCRUM-285); giá trị khác bị bỏ qua |
| `meetingId` | Tuỳ chọn (SCRUM-124): đánh dấu `inMeeting` theo cuộc họp này. Hộp "Thêm tài liệu chung" (UC-36a) gửi kèm |

`200`:

```json
{
  "folderId": null,
  "folders": [
    { "id": "…", "name": "Họp giao ban – 24/10/2026", "parentId": null, "meetingId": "…", "createdAt": "…" }
  ],
  "documents": [
    {
      "id": "…", "fileName": "Tờ trình.pdf", "contentType": "application/pdf", "byteSize": 81234, "pageCount": 12,
      "folderId": null, "createdAt": "…", "meetingCount": 2, "inMeeting": false
    }
  ],
  "storageUsedBytes": 81234,
  "storageLimitBytes": 10737418240
}
```

- `folders`: **mọi** thư mục của kho (để FE dựng cây và hộp chọn đích khi chuyển), xếp theo tên. `meetingId` khác `null`
  là thư mục tự tạo khi tải từ máy vào cuộc họp (UC-36a); đổi tên, chuyển, xoá như mọi thư mục.
- `documents`: tài liệu **ở đúng vị trí** `folderId`, xếp theo tên. Rỗng là kết quả bình thường (AF-2), không phải lỗi.
- `meetingCount` ("Đang dùng trong n cuộc họp"): số cuộc họp **người xem được** còn đang dùng tài liệu này (UC-37) —
  đếm theo `MeetingDocument.DocumentId`, không tính bản đã gỡ.
- `inMeeting`: tệp của tài liệu đang có trong cuộc họp `meetingId` (so `StoredFileId`, không tính bản đã gỡ) — đúng phép
  so khiến `POST /api/meetings/{id}/documents` trả `409 MSG165` (BR-072, BR-073). Chỉ `true` khi người gọi **được thêm tài liệu**
  vào cuộc họp đó (Chủ toạ / Thư ký đang hiệu lực, BR-070, BR-071) — Thành viên thì không, vì tài liệu của biểu quyết nháp bị ẩn
  với họ (BR-086, BR-087). Không gửi `meetingId`, cuộc họp không tồn tại, không xem được hay người gọi không phải Chủ toạ / Thư ký
  đều là `false` ở mọi dòng và vẫn `200`, nên tham số này không cho biết cuộc họp có tồn tại. `StoredFileId` không trả ra
  ngoài. Kho của tài khoản đã khoá (Quản trị viên) luôn `false`.
- `storageUsedBytes` / `storageLimitBytes`: bộ nhớ tài liệu của **cả hệ thống** (ADR-0034), không phải của riêng người
  xem. `storageUsedBytes` là mọi `StoredFile` chưa bị dọn (đúng thứ đang nằm trên kho tệp), kể cả tệp đã xoá khỏi kho mà chưa
  qua thời gian chờ của job dọn. `storageLimitBytes` lấy từ `FileStorage:MaxTotalGigabytes` (mặc định 250 GB, ADR-0084).

Lỗi: `404 MSG175` (thư mục không còn / của người khác), `500 MSG176` (lỗi đọc DB).

## Tải lên kho — `POST /api/documents/upload?folderId=` (UC-39)

Multipart giống hệt `POST /api/meetings/{id}/documents/upload` (part `files`; `pageCounts` bị bỏ qua, xem
[11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#endpoint)). Thứ tự kiểm:

1. Thư mục đích (nếu có) của chính mình — **trước khi đọc body**; không thì `404 MSG179`. Kho tệp chưa cấu hình → `503 MSG178`.
2. Giới hạn mỗi lần như UC-36a: ≤ 10 tệp, tổng ≤ 100 MB (`400 MSG288`, PO 27/10/2026 áp cho cả UC-39); từng tệp PDF/DOCX/XLSX
   theo nội dung, ≤ 10 MB (`400 MSG164`, `errors["files[i]"]`).
3. Ghi `StoredFile` dưới khoá chung của hệ thống, chỉ khi bộ nhớ còn đủ: không thì `409 MSG346`, **không tệp nào** được
   thêm (ADR-0034).
4. Đẩy byte lên kho tệp → trong một transaction có khoá chủ kho: kiểm lại thư mục đích, ghi `Document`. Lỗi thì xoá object và đánh dấu
   các dòng `StoredFile` đã dọn, trả lại chỗ ngay.
   Lỗi ở bước nào thì xoá object đã đẩy trong lần đó (ADR-0024 §4) → `503 MSG178`. Chờ quá 30 giây mà chưa tới lượt kiểm
   PDF (ADR-0044 §6) cũng là `503 MSG178`, không phải `MSG164`: tệp có thể không sai.

`201`:

```json
{ "code": "MSG177", "message": "Đã tải tài liệu lên kho của bạn.", "addedCount": 2, "documents": [ { "id": "…", "fileName": "…", "…": "…" } ] }
```

`documents[]` cùng dạng với `documents[]` của `GET /api/documents`. Tải trùng tên hoặc trùng nội dung vẫn là tài liệu mới (BR-068).

**Trùng tên thì tự đánh số** (Lộc 22/12/2026): tên đã có trong **cùng thư mục đích** (hay cùng gốc kho) thì tệp vẫn được
thêm, dưới tên `tên (n)` với `n` nhỏ nhất còn trống, từ 1, chèn trước phần đuôi cuối: `bao-cao.pdf` → `bao-cao (1).pdf` →
`bao-cao (2).pdf`; `bao-cao (1).pdf` tải lại thành `bao-cao (1) (1).pdf`. So không phân biệt hoa thường (dạng Unicode
NFC); hai tệp cùng tên trong một lần tải cũng được đánh số với nhau; vượt 255 ký tự thì cắt cuối phần tên, giữ đuôi và
số. Thư mục khác không tính. `documents[].fileName` là tên đã lưu. Quy tắc giống hệt khi tải vào cuộc họp
([11-tai-lieu-cuoc-hop.md](11-tai-lieu-cuoc-hop.md#kết-quả-thành-công--201)).

## Mở tệp trong kho — `GET /api/documents/{documentId}/content[?download=true]`

Như `GET …/meetings/{id}/documents/{meetingDocumentId}/content` (UC-35b): đúng byte gốc, luôn `attachment`,
`private, no-store`, `nosniff`. Không có quy tắc Mật ở đây (kho không thuộc cuộc họp nào), không ghi kiểm toán khi
chủ kho tự mở. Lỗi: `404 MSG175`; `410 MSG382` khi object đã mất hẳn khỏi kho (xem và tải về, thử lại không có ích);
`503 MSG158` (xem) / `503 MSG160` (tải về) khi kho tệp lỗi hay chưa cấu hình, hoặc DB lỗi.

## Đổi tên — `PUT /api/documents/{documentId}/name` (UC-40b)

Body `{ "fileName": "Tờ trình (bản cuối).pdf" }`. Tên được cắt khoảng trắng hai đầu và bỏ phần đường dẫn; phải
**giữ đúng phần đuôi** của tệp (`.pdf` cho PDF, `.docx` cho DOCX, `.xlsx` cho XLSX, không phân biệt hoa thường), không trống, không chỉ có
phần đuôi, ≤ 255 ký tự,
không có ký tự điều khiển. Sai → `400 MSG347`. Tên đã chép vào cuộc họp **không đổi theo** (UC-40b).

`200 { "code": "MSG183", "message": "…", "document": { …như GET… } }`. Lỗi: `404 MSG175`, `503 MSG184`.

## Chuyển tài liệu — `PUT /api/documents/{documentId}/folder` (UC-40c)

Body `{ "folderId": "…" }`; `null` = về gốc kho (AF-1). Chỉ dòng kho đổi chỗ, cuộc họp không ảnh hưởng (UC-40c).
`200 MSG185` kèm `document`. Lỗi: `404 MSG175` (tài liệu), `404 MSG179` (thư mục đích), `503 MSG186`.

## Xoá khỏi kho — `DELETE /api/documents/{documentId}` (UC-40a)

Chỉ xoá **dòng kho**. Cuộc họp đang dùng tệp vẫn đọc bình thường — `MeetingDocument.DocumentId` thành `null`, vẫn trỏ
cùng `StoredFile` — kể cả khi chủ kho bị vô hiệu hoá sau đó (BR-074–BR-077). Byte chỉ bị job dọn xoá khi không còn
dòng kho nào và không còn cuộc họp nào đang dùng (BR-077).

`200 MSG180`. Lỗi: `404 MSG175`, `503 MSG181`.

## Thư mục (UC-41a–d)

| Endpoint | Body | Thành công | Lỗi |
|---|---|---|---|
| `POST /api/folders` | `{ "name", "parentId"? }` | `201 MSG187` + `folder` | `404 MSG179` thư mục cha; `400 MSG188` tên trống; `400 MSG348` tên > 400 ký tự; `409 MSG189` quá 5 cấp; `503 MSG190` |
| `PUT /api/folders/{folderId}/name` | `{ "name" }` | `200 MSG191` + `folder` | `404 MSG175`; `400 MSG188`; `400 MSG348`; `503 MSG192` |
| `PUT /api/folders/{folderId}/parent` | `{ "parentId" }` (`null` = về gốc) | `200 MSG194` + `folder` | `404 MSG175`; `404 MSG179` đích; `409 MSG193` vào chính nó / thư mục con; `409 MSG189` quá 5 cấp; `503 MSG195` |
| `DELETE /api/folders/{folderId}` | — | `200 MSG197` | `404 MSG175`; `409 MSG196` còn tài liệu hoặc thư mục con; `503 MSG198` |

`folder` = `{ "id", "name", "parentId", "meetingId", "createdAt" }`, cùng dạng phần tử `folders` của `GET /api/documents`.

- Tên được cắt khoảng trắng hai đầu; **được trùng** tên (UC-41a, UC-41b). Khi **tạo** thư mục mà thư mục cha (hay gốc
  kho) đã có thư mục cùng tên, thư mục mới vẫn được tạo nhưng tên tự thêm số: `Họp tháng 12` → `Họp tháng 12 (1)` →
  `Họp tháng 12 (2)` (Lộc 22/12/2026). Thư mục không có phần đuôi (`Họp 12.2026` → `Họp 12.2026 (1)`); so không phân biệt
  hoa thường; quá 400 ký tự thì cắt cuối tên, giữ số; `folder.name` trong `201` là tên đã lưu. **Đổi tên** và **chuyển**
  (thư mục hay tài liệu) không đánh số: vẫn được trùng như trước.
- Cấp: thư mục ở gốc là cấp 1, tối đa cấp 5 (UC-37, UC-40b, UC-40c, UC-41a, UC-41b, UC-41c, UC-41d). Khi chuyển, cả cây con đi theo, nên kiểm **thư mục con sâu nhất**
  sau khi chuyển, không chỉ thư mục được chuyển.
- Thứ tự kiểm khi chuyển theo UC-41c: thư mục → thư mục đích → vào chính nó / con cháu → độ sâu.
- Xoá chỉ khi rỗng (BR-084); khoá ngoại `Restrict` là lớp chặn thứ hai. Xoá thư mục tự tạo của cuộc họp thì lần tải từ
  máy tiếp theo vào cuộc họp đó tạo lại thư mục ở gốc (UC-36a).

## Quản trị viên đọc kho của tài khoản đã khoá

PO chốt 27/10/2026: để lấy lại tài liệu khi người dùng nghỉ, Quản trị viên đọc được kho của **tài khoản đã khoá**; chủ kho
không đăng nhập được nên không tự đọc. Đặc tả: UC-37a (BA viết ở PR #166). Màn FE: SCRUM-113.

| Endpoint | Ghi chú |
|---|---|
| `GET /api/users/{userId}/library?folderId=` | Cùng body với `GET /api/documents`; `meetingCount` đếm theo cuộc họp Quản trị viên xem được |
| `GET /api/users/{userId}/library/documents/{documentId}/content[?download=true]` | Như mở tệp của chủ kho |

- Cổng quyền `AdminUsers` như `/api/users` (thiếu quyền → `403` body rỗng).
- Tài khoản còn hoạt động hoặc không tồn tại → `404 MSG175`, như mục không có trong kho.
- **Kho không là đường vòng qua quy tắc của cuộc họp.** Tệp từng thuộc (đang gắn hoặc đã gỡ) **bất kỳ** cuộc họp
  `Secret` nào thì bị ẩn khỏi danh sách và mở ra trả `404 MSG175` — **kể cả khi Quản trị viên xem
  được cuộc họp đó**; thư mục tải lên của cuộc họp đó (tên chứa tiêu đề cuộc họp) và các thư mục con của nó cũng bị ẩn.
  Ai xem được cuộc họp thì mở tệp qua cuộc họp, nơi áp đủ luật của nó: Mật không tải xuống (BR-081), bản đã gỡ không còn
  (BR-074–BR-076), kiểm toán `document.*` kèm mức mật. Nếu không, tệp tải từ máy vào một cuộc họp Mật — vốn tự vào kho của
  người tải — sẽ tải về được qua đây.
  `storageUsedBytes` là của cả hệ thống, nên tính cả phần bị ẩn.
- **Mỗi lần đọc ghi một dòng kiểm toán** `library.read`, `objectType` `User`, `objectId` là chủ kho, `details` có
  `folderId` (xem danh sách) hoặc `documentId` + `fileName` (mở tệp). Không ghi được kiểm toán thì không trả dữ liệu
  (`500 MSG176` / `503 MSG158`). Chỉ đọc; Quản trị viên không sửa, chuyển hay xoá được gì trong kho này.
- Dữ liệu cá nhân (Luật 91/2025/QH15): tài liệu trong kho có thể chứa dữ liệu cá nhân của người đã nghỉ và người khác;
  việc đọc phải có mục đích (bàn giao công việc) và để lại vết — dòng kiểm toán là vết đó. Chưa có cơ chế xoá kho của
  người đã nghỉ; BA/PO quyết khi bổ sung UC.

## Note cho FE

- Màn kho gọi `GET /api/documents` một lần cho mỗi vị trí; cây thư mục lấy từ `folders`, không cần endpoint riêng.
- Đổi tên tài liệu: gợi ý FE chỉ cho sửa phần tên, giữ nguyên đuôi, để không gặp `MSG347`.
- `MSG175` / `MSG179` giữa chừng (mục vừa bị xoá ở tab khác): tải lại kho.
- Hộp "Thêm tài liệu chung", tab "Từ kho của tôi" (SCRUM-124): gửi `meetingId`; dòng `inMeeting` khoá checkbox và hiện
  chip "Đã có trong cuộc họp". Mục nghị sự và biểu quyết **không** gửi: ở đó tài liệu đã có được gắn luôn (UC-36b / UC-68a
  AF-2). `MSG165` vẫn có thể về (người khác vừa thêm trong lúc hộp đang mở): giữ lựa chọn, báo lỗi, đọc lại kho để hiện chip.
- Hiện "x / 250 GB" của cả hệ thống từ `storageUsedBytes` / `storageLimitBytes`; kiểm ở FE trước khi gửi để khỏi đẩy
  100 MB rồi mới nhận `MSG346`. Server vẫn kiểm lại.
- Tải lên: giống hộp tải lên của cuộc họp (kiểm 10 tệp / 100 MB / 10 MB trước khi gửi), qua hàng đợi ở trình duyệt, mỗi
  tệp một request ([ADR-0033](../05-decisions/0033-hang-doi-tai-len-o-trinh-duyet.md)). Mỗi tệp xong thì màn kho đọc lại vị
  trí và dung lượng.
- Kho của tài khoản đã khoá (SCRUM-113): nút "Xem kho tài liệu" ở màn Người dùng, chỉ bật với tài khoản đã vô hiệu hoá;
  màn `/mgmt/admin/users/{userId}/library?folder=` và trình xem `…/library/{documentId}` chỉ đọc (mở, tải về). `MSG175`
  ở gốc kho (tài khoản vừa được kích hoạt lại) → báo và về màn Người dùng; ở một thư mục → về gốc kho đó.

## Kiểm thử

`tests/TrustCabinet.Web.Tests/Documents/PersonalLibraryEndpointsTests.cs` (PostgreSQL thật, kho tệp trong bộ nhớ): tạo
thư mục lồng nhau trùng tên; tạo thư mục và tải tệp trùng tên cùng chỗ được đánh số `(1)`, `(2)`, khác chỗ thì giữ
tên; tên trống / quá dài; thư mục, tài liệu của người khác ở mọi endpoint → `MSG175`/`MSG179`;
cấp 6 khi tạo và khi chuyển cây con; chuyển vào chính nó / cháu, về gốc; đổi tên giữ nội dung; chỉ xoá thư mục rỗng; lỗi
DB → `MSG190`/`MSG192`/`MSG195`/`MSG198`/`MSG176`; tải lên vào thư mục (không đụng cuộc họp, object có trên kho,
`storageUsedBytes`); thư mục đích của người khác, ảnh đổi đuôi, 11 tệp; bộ nhớ hệ thống đầy → `MSG346`, không object hay
dòng `StoredFile` nào còn lại, kể cả khi người khác làm đầy và khi tải vào cuộc họp hoặc vào mục; tải lỗi trả lại chỗ; kho tệp lỗi ở tệp thứ hai,
kho chưa cấu hình → `MSG178`; tìm không phân biệt hoa thường, lọc loại, `%`/`_` là ký tự thường, chỉ trong thư mục đang
mở; `meetingCount` bỏ cuộc họp không xem được và bản đã gỡ; `inMeeting` chỉ đúng với tệp còn trong cuộc họp người gọi
là Thư ký, sai khi không gửi `meetingId`, cuộc họp không xem được, không tồn tại, hoặc người gọi chỉ là Thành viên; đổi tên giữ đuôi, bản trong cuộc họp giữ tên cũ; chuyển;
xoá khỏi kho rồi khoá chủ kho, thành viên vẫn mở được bản trong cuộc họp; lỗi DB → `MSG184`/`MSG186`/`MSG181`; mở tệp,
object đã mất → `410/MSG382`, kho chưa cấu hình → `MSG158`; Quản trị viên đọc kho đã khoá (2 dòng kiểm toán), kho còn hoạt động → `MSG175`, người
thường → `403`; tệp và thư mục (cả thư mục con) của cuộc họp Mật bị ẩn, mở trả `MSG175`, cả khi Quản trị viên là thành
viên cuộc họp (khi đó tải về qua cuộc họp trả `403 MSG159`); tên chỉ có phần đuôi → `MSG347`; hai lần chuyển thư mục chéo
nhau cùng lúc chỉ một lần thành công; hai lần tải lên cùng lúc sát hạn mức không cùng lọt.

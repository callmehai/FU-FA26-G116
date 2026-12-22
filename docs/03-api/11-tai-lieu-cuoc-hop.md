# Tài liệu cuộc họp — tải lên (SCRUM-107), xem và tải về (SCRUM-21), gắn và gỡ (SCRUM-58), góp ý (SCRUM-23)

UC-36a AF-1 *Upload files from the computer* (SCRUM-107); UC-35a *View Meeting Documents* và UC-35b *Preview
Meeting Document* ở [mục SCRUM-21](#scrum-21--xem-và-tải-tài-liệu). Byte lưu trên kho tệp S3 tự host (SeaweedFS), mọi lượt tải lên đi qua
backend ([deploy/README.md §9](../../deploy/README.md)); mô hình dữ liệu theo
[ADR-0018](../05-decisions/0018-tai-lieu-khong-phien-ban-chi-giu-tham-chieu.md) và
[ERD §2](../02-design/02-erd.md). Sequence: [UC36a_UploadDocumentsToMeeting](../06-sequencediagram/document-management/UC36a_UploadDocumentsToMeeting.txt).

Chọn từ kho, gắn / gỡ mục nghị sự, gỡ khỏi cuộc họp: [mục SCRUM-58](#scrum-58--gắn-và-gỡ-tài-liệu-của-cuộc-họp). Góp ý: [mục SCRUM-23](#scrum-23--góp-ý-trên-tài-liệu). Kho cá nhân (thư mục, tải vào kho): [14-kho-tai-lieu-ca-nhan.md](14-kho-tai-lieu-ca-nhan.md).

## Endpoint

`POST /api/meetings/{meetingId}/documents/upload` — `multipart/form-data`, cần bearer token.

| Part | Lặp | Ý nghĩa |
|---|---|---|
| `files` | 1–10 | Tệp. Server **không** tin tên đuôi hay `Content-Type` của part; chỉ đọc nội dung |
| `pageCounts` | tuỳ chọn | **Bị bỏ qua** từ 02/11/2026: server tự đếm số trang PDF ([ADR-0044](../05-decisions/0044-server-kiem-cau-truc-va-dem-trang-pdf.md)). FE cũ vẫn gửi được, không lỗi |

Server cũng nhận tên `files[]`. Part tệp mang tên khác bị bỏ qua, part không phải tệp (kể cả `pageCounts`) cũng vậy
(không đọc vào bộ nhớ). Một request tối đa 64 part; vượt → `MSG164`.

### Thứ tự kiểm tra

1. Token, tài khoản đang hoạt động — không đạt: `401` / `403` body rỗng.
2. **Quyền, trước khi đọc body** (để người không có quyền không đẩy được 100 MB lên đĩa server):
   xem được cuộc họp, đang là Chủ toạ hoặc Thư ký hiện tại, cuộc họp chưa `Ended` và chưa `Cancelled`.
3. `Content-Length` > 201 MB → `MSG288` ngay, không đọc body.
4. Số tệp ≤ 10, tổng ≤ 100 MB (UC-36a, UC-36b, UC-39; họp 19/11/2026, trước là 200 MB).
5. Từng tệp: tên hợp lệ có đuôi `.pdf`, `.docx` hoặc `.xlsx` (`.xlsx` thêm theo góp ý hội đồng 03/12/2026, SCRUM-285), không rỗng, ≤ 10 MB (UC-36a, UC-39, NFR; họp 19/11/2026, trước là 50 MB), và **nội dung** đúng loại mà đuôi
   khai (BR-069, UC-36a, UC-39, NFR). Đuôi phải khớp nội dung vì tệp sẽ được tải về dưới chính tên đó (SCRUM-21):
   một trang HTML không được quay về từ origin của mình dưới tên `x.html`. PDF còn phải **đọc được cấu trúc** và có ít
   nhất một trang; số trang lưu vào `StoredFile.PageCount` là số server đếm (ADR-0044).
6. Ghi trước các dòng `StoredFile` (chưa có gì trỏ tới), đẩy từng tệp lên kho tệp, rồi ghi `Document` và
   `MeetingDocument` trong một transaction có khoá cuộc họp, **kiểm lại quyền và trạng thái dưới khoá**. Lỗi ở
   bất kỳ bước nào thì xoá các object đã đẩy trong lần đó (UC-36a, UC-36b, UC-39). Object nào còn sót (xoá lỗi, hay
   process chết giữa chừng) vẫn có dòng `StoredFile` không ai trỏ tới, nên job dọn xoá nó sau thời gian chờ.

### Nhận diện loại tệp

| Loại | Điều kiện | `contentType` lưu |
|---|---|---|
| PDF | Tệp **bắt đầu** bằng `%PDF-` (offset 0; không chấp nhận rác phía trước dù đặc tả PDF cho phép), 1 KB cuối có `startxref` và `%%EOF`, rồi PdfPig mở được ở chế độ nghiêm (không vá) và đếm được ≥ 1 trang. PdfPig chạy trong **tiến trình con** có trần heap 384 MB và giới hạn 15 giây, nên tệp dựng để tràn stack hay "bom nén" chỉ làm chết tiến trình con và bị coi là không hợp lệ (ADR-0044). Tệp cần mật khẩu mới mở được cũng bị từ chối (trình xem không mở được) | `application/pdf` |
| DOCX | zip có central directory ≤ 5.000 entry và ≤ 1 MB; main part là part mà quan hệ `officeDocument` trong `_rels/.rels` trỏ tới (kiểu Transitional, hoặc Strict như Word lưu "Strict Open XML Document"; thường là `word/document.xml`) và có trong zip; trong `[Content_Types].xml`, `Override` của chính part đó — không có thì `Default` theo đuôi của nó — khai `…wordprocessingml.document.main+xml`. Hai part XML này được đọc theo byte nên có BOM vẫn đọc được (Open XML SDK, `System.IO.Packaging` đều ghi BOM và chỉ dùng `Default`); không chấp nhận DTD | `application/vnd.openxmlformats-officedocument.wordprocessingml.document` |
| XLSX | Như DOCX (cùng chuẩn gói OPC), main part thường là `xl/workbook.xml` và khai `…spreadsheetml.sheet.main+xml` (SCRUM-285) | `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet` |

DOCM, XLSM, XLSB (có macro), DOTX, XLTX (mẫu), `.xls` (Excel 97–2003: tệp nhị phân có thể mang macro VBA/XLM mà server không loại trừ được rẻ, và trình duyệt không xem được), ảnh đổi đuôi, HTML có chuỗi `%PDF-` trong comment, PDF chỉ có header (`%PDF-…%%EOF`,
không có trang — lỗi tìm thấy khi test E2E 26/10 và 02/11), PDF có rác sau `%%EOF` (bộ đọc phải dò `startxref` từng byte,
51 MB mất ~3 phút, nên bị chặn ở bước kiểm 1 KB cuối), zip hỏng, zip có central directory quá lớn (để `ZipArchive`
không phải nạp hàng trăm MB vào RAM), ZIP64 → không hợp lệ. Server không chuyển đổi tệp, lưu
đúng byte đã nhận (BR-068).

### Kết quả thành công — `201`

```json
{
  "code": "MSG161",
  "message": "Đã thêm tài liệu vào cuộc họp.",
  "meetingId": "…",
  "addedCount": 2,
  "documents": [
    { "id": "…", "fileName": "Báo cáo Q3.pdf", "contentType": "application/pdf", "byteSize": 81234, "pageCount": 12 },
    { "id": "…", "fileName": "Dự thảo.docx", "contentType": "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "byteSize": 20480, "pageCount": null }
  ]
}
```

`documents[].id` là **MeetingDocument ID**. Mỗi tệp tạo:

- một `StoredFile` (khoá object `stored-files/{storedFileId}`, SHA-256, `pageCount` chỉ với PDF, do server đếm);
- một `Document` trong kho của người tải, ở thư mục `<tên cuộc họp> – dd/mm/yyyy` (ngày bắt đầu dự kiến,
  giờ Việt Nam). Lần đầu tạo thư mục ở gốc kho; lần sau tìm lại theo `Folder.MeetingId` nên đổi tên hay
  chuyển chỗ vẫn dùng lại; thư mục đã bị xoá thì tạo lại ở gốc (UC-36a);
- một `MeetingDocument` dạng tài liệu chung (chưa gắn mục nghị sự).

`Document` và `MeetingDocument` trỏ **cùng một** `StoredFile` (BR-072, BR-073). Tải lại cùng tên hoặc cùng nội
dung vẫn là tài liệu mới (BR-068).

**Trùng tên thì tự đánh số** (Lộc 22/12/2026): tên đã có thì tệp vẫn được thêm, dưới tên `tên (n)` với `n` nhỏ nhất còn
trống, từ 1, chèn trước phần đuôi: `bao-cao.pdf` → `bao-cao (1).pdf` → `bao-cao (2).pdf`. Chỉ phần đuôi cuối được tách
(`a.tar.gz` → `a.tar (1).gz`). Số có sẵn trong tên không được đọc lại: tải `bao-cao (1).pdf` khi tên đó đã có thì thành
`bao-cao (1) (1).pdf`, như trình duyệt lưu tệp tải về. Hai tên là trùng khi giống nhau không phân biệt hoa thường (so ở
dạng Unicode NFC, vì macOS gửi tên tiếng Việt dạng tách dấu); tên mới giữ nguyên chữ hoa thường của tệp gửi lên.

- Một tên dùng cho cả `MeetingDocument` và `Document`, nên phải còn trống ở **cả hai** nơi: các tài liệu còn trong
  cuộc họp (tài liệu đã gỡ không tính) và các tài liệu trong thư mục tải lên của người tải. Hai tệp cùng tên trong một
  lần tải cũng được đánh số với nhau. Áp dụng cho mọi đường tải từ máy vào cuộc họp: nhóm chung (UC-36a AF-1), mục nghị
  sự (UC-36b AF-1) và biểu quyết (UC-68a AF-1). Thêm từ kho (UC-36a, UC-36b AF-2) **không** đánh số: tên chép từ kho.
- Thư mục tải lên tạo mới ở gốc kho cũng được đánh số nếu gốc kho đã có thư mục cùng tên.
- Vượt 255 ký tự thì cắt bớt cuối phần tên, giữ phần đuôi và số.
- `documents[].fileName` trong `201` là tên đã lưu. `StoredFile.OriginalFileName` vẫn giữ tên gửi lên.
- Hai lần tải cùng lúc vào cùng cuộc họp chạy tuần tự dưới khoá cuộc họp và khoá kho của người tải, nên không ra hai tên
  giống nhau.

### Lỗi

| HTTP | Mã | Khi nào |
|---|---|---|
| 400 | `MSG164` | Không có tệp, body không phải multipart, multipart hỏng (kể cả quá 64 part), hoặc ≥ 1 tệp không hợp lệ (đuôi khác `.pdf`/`.docx`/`.xlsx`, nội dung không khớp đuôi, rỗng, quá 10 MB). `errors` chỉ rõ tệp nào |
| 400 | `MSG288` | Quá 10 tệp, tổng quá 100 MB, hoặc `Content-Length` quá 101 MB |
| 403 | `MSG162` | Xem được cuộc họp nhưng không còn là Chủ toạ/Thư ký hiện tại (kể cả Người tổ chức không giữ hai vai trò đó) |
| 404 | `MSG174` | Không xem được cuộc họp hoặc cuộc họp không tồn tại — **cùng một body**, không lộ cuộc họp có tồn tại |
| 409 | `MSG172` | Cuộc họp đã kết thúc, kể cả khi vừa kết thúc trong lúc đang tải |
| 409 | `MSG349` | Cuộc họp đã huỷ (BR-028). FE ẩn nút tải lên khi cuộc họp `Cancelled` |
| 409 | `MSG346` | Bộ nhớ tài liệu của cả hệ thống không đủ chỗ (ADR-0034, ADR-0084, mặc định 250 GB). Kiểm dưới khoá chung trước khi đẩy byte lên kho tệp; không tệp nào được thêm |
| 503 | `MSG166` | Không lưu được (kho tệp lỗi, DB lỗi, hoặc server chưa cấu hình kho tệp), hoặc chờ quá 30 giây mà hai tiến trình kiểm PDF vẫn bận (ADR-0044 §6). Không tệp nào được thêm |

`errors` của `MSG164`:

```json
{ "code": "MSG164", "message": "…", "errors": { "files[1]": ["anh.pdf: không phải tệp PDF, DOCX hoặc XLSX hợp lệ."] } }
```

Khoá là `files[i]` theo thứ tự part tệp; key `files` dùng cho lỗi cả request (chưa chọn tệp, sai content type).

## Note cho FE

- Gửi `FormData`: với mỗi tệp `append('files', file)`. FE không gửi `pageCounts` nữa (server tự đếm trang); client cũ
  còn gửi cũng không sao. Không đặt header `Content-Type` tay — trình duyệt tự thêm boundary.
- **Bắt buộc** kiểm giới hạn ở FE trước khi gửi: ≤ 10 MB mỗi tệp, ≤ 10 tệp, ≤ 100 MB tổng, đuôi
  `.pdf`/`.docx`/`.xlsx`. Body quá lớn bị server từ chối ngay khi trình duyệt còn đang gửi, nên trình duyệt thường chỉ
  thấy lỗi mạng, không đọc được `MSG288`. Vẫn xử lý `MSG164`/`MSG288` từ server: server kiểm theo nội dung, FE
  chỉ thấy đuôi.
- Đọc `errors["files[i]"]` để đánh dấu đúng tệp. FE hiện gửi mỗi tệp một request (ADR-0033), nên chỉ có `files[0]`.
- `MSG162`/`MSG172`/`MSG174` có thể đến **sau** khi người dùng đã bấm tải (mất vai trò, cuộc họp vừa kết
  thúc): đóng hộp thoại và tải lại cuộc họp.
- Tải 100 MB qua server 1 GB mất thời gian — hiện tiến độ bằng `XMLHttpRequest.upload.onprogress`
  (hoặc tương đương). Request bị huỷ giữa chừng thì không tệp nào được thêm.
- Nút **Tải lên** chỉ hiện cho Chủ toạ/Thư ký hiện tại khi cuộc họp chưa `Ended`; đây chỉ là hiển thị,
  server luôn kiểm lại.
- `documentIds` của Agenda (`editor-options`, POST/PUT item) giờ là **MeetingDocument ID**, cùng loại
  `id` trả ở đây.

## SCRUM-21 · Xem và tải tài liệu

UC-35a, UC-35b. Sequence: [UC35a_ViewMeetingDocuments](../06-sequencediagram/document-management/UC35a_ViewMeetingDocuments.txt),
[UC35b_PreviewMeetingDocument](../06-sequencediagram/document-management/UC35b_PreviewMeetingDocument.txt).

**Quyền đọc** = quyền xem cuộc họp (`MeetingReadPolicy`, cùng luật với `GET /api/meetings/{id}`): Người tổ chức,
Người duyệt (từ khi gửi duyệt), Chủ toạ/Thư ký hiện tại, thành viên hiện tại khi cuộc họp đã `Published`,
`InProgress` hoặc `Ended`. Không có quyền đọc tài liệu riêng (BR-055, BR-079, BR-080). Cả hai endpoint cần bearer token của
tài khoản đang hoạt động, **hoặc token Khách** của UC-04 — xem [Khách đọc tài liệu (SCRUM-123)](#khách-đọc-tài-liệu-scrum-123).

### `GET /api/meetings/{meetingId}/documents` — UC-35a

`200`:

```json
{
  "meetingId": "…",
  "currentAgendaItemId": "…",
  "agendaItems": [
    {
      "id": "…", "position": 1, "title": "Báo cáo quý 3", "status": "InProgress",
      "documents": [
        {
          "id": "…", "fileName": "Tờ trình.pdf", "contentType": "application/pdf", "byteSize": 81234,
          "pageCount": 12, "commentCount": 2, "addedBy": { "userId": "…", "fullName": "Nguyễn Văn A" },
          "addedAt": "2026-10-24T02:15:00+00:00"
        }
      ]
    }
  ],
  "general": [ { "id": "…", "fileName": "Phụ lục.docx", "pageCount": null, "…": "…" } ],
  "votes": [
    {
      "id": "…", "title": "Thông qua kế hoạch Q4", "status": "Open", "canConfirmRead": true,
      "documents": [ { "id": "…", "fileName": "Tờ trình.pdf", "…": "…", "readConfirmedAt": null } ]
    }
  ]
}
```

- `agendaItems`: **mọi** mục nghị sự theo `position`, kể cả mục chưa có tài liệu (để FE đặt nút thêm tài liệu cho
  từng mục ở SCRUM-58). Tài liệu gắn nhiều mục xuất hiện ở từng mục (UC-36b). `status`: `Pending` /
  `InProgress` / `Done`.
- `general`: tài liệu không gắn mục nào **và** không gắn biểu quyết nào (UC-36b, UC-36d, phương án B theo AI-eCabinet, PO chốt
  03/11/2026). Tài liệu chỉ gắn biểu quyết chỉ nằm ở `votes`.
- Trong mỗi nhóm, tài liệu xếp theo thời điểm thêm (cũ trước). Tài liệu đã gỡ không có mặt (BR-074–BR-076).
- `currentAgendaItemId`: mục đang `InProgress`, hoặc `null`. Panel trong phòng họp dùng nó để đưa mục đang bàn
  lên đầu (UC-35a) — server **không** đổi thứ tự theo nơi gọi.
- `id` là **MeetingDocument ID**, cùng loại với `documents[].id` khi tải lên và `documentIds` của Agenda.
- `pageCount` chỉ có ở PDF (server đếm lúc tải lên, ADR-0044); DOCX, XLSX luôn `null`. `commentCount` đếm mọi góp ý và trả lời.
- `votes` (UC-35a AF-1, thêm 02/11/2026): các biểu quyết **có tài liệu** mà người gọi xem được — `Draft` chỉ Chủ toạ / Thư ký
  hiện tại thấy (BR-086, BR-087), như `GET …/votes` — xếp theo lúc tạo, mỗi biểu quyết kèm tài liệu còn trong cuộc họp (cũ trước).
  Mỗi tài liệu như một dòng của `general` cộng `readConfirmedAt`: lúc **chính người gọi** (người dùng hoặc Khách) xác nhận
  đã đọc (UC-42), hoặc `null`. Một xác nhận tính cho mọi biểu quyết gắn cùng tài liệu (UC-42). Tài liệu của biểu quyết
  không gắn mục nào **không** nằm ở `general` nữa, nên muốn đếm hay tìm một tài liệu thì FE gộp cả ba nhóm
  (`everyDocument` trong `useMeetingDocuments.ts`; ô "Tài liệu (N)" của phòng họp cũng đếm như vậy).
- Tài liệu **chỉ** gắn các biểu quyết `Draft` (không gắn mục nào, không gắn biểu quyết `Open`/`Closed`) thì với Thành viên
  và Khách là **không có trong cuộc họp**: không ở nhóm nào, không đếm, xem nội dung và đọc/viết góp ý đều `404/MSG156`
  như tài liệu không tồn tại (BR-086, BR-087). Chủ toạ / Thư ký vẫn thấy ở nhóm biểu quyết nháp. Biểu quyết được mở thì mọi người
  đọc được.
- `canConfirmRead`: người gọi có trong danh sách người bỏ phiếu của biểu quyết, biểu quyết đang `Open` và cuộc họp đang
  `InProgress` — đúng lúc UC-42 nhận xác nhận. FE chỉ hiện "Chưa đọc" khi `canConfirmRead`; "Đã đọc" thì hiện mỗi khi có
  `readConfirmedAt`.

### `GET /api/meetings/{meetingId}/documents/{meetingDocumentId}/content[?download=true]` — UC-35b

Lần **xem** trả **đúng byte đã tải lên**, đọc theo luồng từ kho tệp qua backend, không chuyển đổi (BR-068); riêng
cuộc họp `Secret` lần xem trả **bản sao có watermark** như lần tải về (review tuần 03–10/12/2026, xem dưới). Trình
duyệt tự dựng bản xem: PDF bằng pdf.js, DOCX bằng `docx-preview`, XLSX bằng bộ đọc của FE (`features/documents/xlsx.ts`),
và FE phủ lên trên các dòng chéo tên, email người đang xem và giờ mở (watermark,
[ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md), SCRUM-286).

Lần **tải về** trả **một bản sao có watermark**, tệp gốc trong kho không đổi
([ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md)). Dòng watermark là
`{họ tên} · {email} · {HH:mm dd/MM/yyyy}` theo giờ Việt Nam; người dùng nội bộ lấy họ tên và email tài khoản, Khách lấy
tên và email trên lời mời (`InvitedName`, không phải tên tự khai). Mỗi loại tệp gắn một cách:

| Loại | Cách gắn |
|---|---|
| PDF | Các hàng chữ xám mờ xoay 35°, cách nhau 150pt, mỗi hàng lặp dòng watermark tràn qua hai mép, phủ kín **mọi trang**; hàng giữa có trọn một bản ở tâm trang. Cỡ chữ 28pt, nhỏ lại khi dòng quá dài để bản ở hàng giữa vẫn nằm trọn trong trang, nhưng không dưới 10pt. Mỗi khổ trang trong tệp có một trang lớp, khổ đọc từ từ điển trang chứ không phân tích nội dung trang. Mỗi trang có lớp đúng khổ và hướng của nó (kể cả trang ngang, trang xoay) nên không bị thu nhỏ hay cắt giữa trang (QuestPDF vẽ, qpdf của QuestPDF chồng lớp). Số trang và nội dung giữ nguyên |
| DOCX | Watermark kiểu Word (Design → Watermark: hình chữ VML bạc, mờ 50%, chéo 45°, sau chữ), nhưng là **nhiều hàng song song** cao 28pt (thấp hơn khi dòng quá dài, không dưới 10pt), mỗi bản chữ một hình, cách nhau 150pt phủ cả trang như PDF, hàng giữa có trọn một bản ở tâm trang, tính theo khổ giấy của section đầu, chèn vào **mọi header** tệp đang dùng; section đầu chưa có header loại nào cần (mặc định, trang đầu khi một section bất kỳ có `titlePg`, trang chẵn khi bật `evenAndOddHeaders`) thì được thêm header riêng chỉ có watermark |
| XLSX | Excel không có watermark. Hai chỗ thay thế: phần giữa **header trang** của mọi worksheet (`oddHeader`, cả `evenHeader`/`firstHeader` khi sheet dùng) là **ảnh** `&G` (`legacyDrawingHF`, phần VML `xl/drawings/trustcabinet-watermark*.vml`) vẽ các hàng chữ chéo như PDF, cỡ bằng vùng in theo `pageSetup`/`pageMargins`, Excel in sau các ô nên phủ cả trang khi in và ở Page Layout; và **ảnh nền** (`<picture>`, Page Layout → Background) là một ảnh PNG cỡ khoảng một màn hình, các hàng chữ chéo mờ như PDF nhưng to gấp bốn, vẽ để lặp liền không đứt ở mép ảnh (hàng chữ chạy theo đường chéo của ảnh). Ô có tô nền (kể cả tô trắng) che ảnh nền; Excel lát kín vùng ô khi xem ở Normal nhưng không in. Chartsheet, và worksheet đã có ảnh trong header, nhận dòng chữ ở giữa header thay cho ảnh. Ảnh nền cũ của sheet (nếu có) bị thay; phần giữa cũ bị thay, phần trái và phải (`&L`, `&R`) giữ nguyên trừ khi dài tới mức dòng không còn chỗ trong 255 ký tự |

Không gắn được (PDF hỏng hay có mật khẩu mở, một part XML giải nén vượt 64 MB, hay không tìm được tên người đọc) thì **không** trả bản chưa gắn:
`422/MSG487`. Lần xem vẫn được. Kho tệp lỗi giữa lúc đọc để gắn thì vẫn là `503/MSG160` (thử lại), không phải `MSG487`.

**Lần xem tài liệu cuộc họp `Secret`** trả **tệp gốc**, như cuộc họp Thường và Nội bộ
([ADR-0111](../05-decisions/0111-xem-tai-lieu-mat-chi-phu-watermark-tren-trinh-xem.md), thay điểm 3 của ADR-0103): trình
xem phủ lớp chữ tên người xem lên mọi loại tệp (PDF, DOCX, XLSX, ảnh), nên mở tài liệu không phải chờ dựng bản sao. Mỗi
lần xem vẫn ghi `DocumentViewed` vào nhật ký kiểm toán, `watermark` trong `details` là `null`. Tải về vẫn bị chặn
(`MSG159`).

**Gắn watermark chạy trong tiến trình con** (`--stamp-document`, như bộ đếm trang PDF của ADR-0044): qpdf là mã native,
một tệp làm qpdf crash chỉ làm chết tiến trình con. Tiến trình con bị lỗi, vượt 512 MB heap hay quá 30 giây thì coi như
không gắn được (`MSG487`). Chỉ bản tải về được gắn. Tối đa 2 lượt gắn cùng lúc; chờ quá 30 giây không có lượt trống thì trả "thử lại"
(`MSG158`/`MSG160`); trình xem và nút Tải về tự thử lại `503` sau khoảng 2, 4 rồi 8 giây trước khi báo lỗi. Đo trên máy dev: PDF 12 MB, 300 trang gắn xong trong 2,0 giây kể cả khởi động tiến trình con.

| Header | Giá trị |
|---|---|
| `Content-Type` | `contentType` đã lưu lúc tải lên (nhận diện theo nội dung) |
| `Content-Length` | `byteSize` khi xem tài liệu cuộc họp `Normal`/`Internal`; độ dài bản sao có watermark khi tải về và khi xem tài liệu cuộc họp `Secret` |
| `Content-Disposition` | luôn `attachment; filename=…; filename*=UTF-8''…` — origin của mình không bao giờ render tệp tải lên thành trang |
| `Cache-Control` | `private, no-store` |
| `X-Content-Type-Options` | `nosniff` |

`download=true` là lần **tải về** (AF-1): cuộc họp `Secret` bị chặn (`MSG159`, BR-081), kể cả khi mức mật vừa đổi
sau lúc mở trình xem; Khách tải tài liệu của cuộc họp `Internal` bị chặn (`MSG485`, BR-081, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md)), thành viên nội bộ vẫn
tải được. Không có tham số (hoặc `download=false`) là lần **xem**. Chỉ nhận `true`/`false`; giá trị khác bị
ASP.NET Core trả `400` không có `code`.

**Giới hạn của BR-081.** Với cuộc họp `Secret`, server chặn `download=true` và FE ẩn nút Tải về, nhưng người xem được
vẫn có thể lưu blob của lần xem (hoặc gọi `content` không có `download`); lần đó được ghi kiểm toán là
`document.viewed`, vì server không phân biệt được. Từ review tuần 03–10/12/2026 blob đó là bản sao có watermark tên
người xem, không còn là tệp gốc. Đây là rủi ro đã biết khi không chuyển đổi tệp trên server (ADR-0018), không phải lỗ hổng sửa được ở
endpoint. PO chấp nhận rủi ro này ngày 2026-10-25 (không chuyển tệp thành ảnh trên server). Từ SCRUM-286 trình xem phủ
watermark tên người xem lên màn hình, nên ảnh chụp màn hình có tên; blob lưu từ lần xem thì vẫn là tệp gốc không có
watermark ([ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md)). Cùng giới hạn đó áp cho Khách ở cuộc họp `Internal` (ADR-0089): `download=true` bị `MSG485` và nút Tải về bị ẩn,
nhưng lần xem vẫn đưa đúng byte gốc; khác `Secret`, lần xem `Internal` **không** ghi kiểm toán (bảng ở ADR-0089), nên
Khách lưu blob của lần xem thì không để lại dấu vết. Muốn có dấu vết thì phải ghi kiểm toán lần xem của Khách ở mức
`Internal` — việc của PO quyết định, chưa làm trong SCRUM-282 (review PR #573).

**Nhật ký kiểm toán** (BR-010, BR-011): cuộc họp `Secret` ghi một dòng `AuditLogEntry` cho mỗi lần
xem thành công — `action` `document.viewed` (tài liệu Mật không tải được); cuộc họp `Internal` ghi một dòng cho mỗi lần
thành viên nội bộ **tải về** — `action` `document.downloaded` ([ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md), SCRUM-282; xem tài liệu `Internal` không ghi).
Cả hai dòng có `objectType` `MeetingDocument`,
`objectId` là MeetingDocument ID, `details` có `meetingId`, `fileName`, `sensitivity` và `watermark` (dòng đã gắn
vào bản sao: bản tải về, và lần xem của cuộc họp `Secret`; ADR-0103); Khách đọc thì `actorId` là `null`
và `details` có thêm `guestInvitationId`. **Lưu ý cho màn nhật ký (SCRUM-16):** `actorId = null` vốn nghĩa là
hệ thống tự làm (BR-029); dòng có `details.guestInvitationId` là Khách, phải hiện là Khách (tên mời / email của lời
mời), không phải "Hệ thống". Dòng được ghi sau khi mở được
tệp và **trước** khi gửi byte; không ghi được thì không gửi tệp (`MSG158`/`MSG160`). Cuộc họp `Normal` không ghi,
cuộc họp `Internal` chỉ ghi lần tải về. Object đã mất (`MSG382`) cũng không ghi kiểm toán: không có gì được gửi.

### Lỗi

| HTTP | Mã | Endpoint | Khi nào |
|---|---|---|---|
| 401 / 403 | — | cả hai | Chưa đăng nhập / tài khoản bị khoá (body rỗng). Token Khách không bao giờ nhận `403` body rỗng ở hai endpoint này |
| 404 | `MSG156` | cả hai | Không xem được cuộc họp, cuộc họp không tồn tại, tài liệu đã gỡ, ID tài liệu của cuộc họp khác, hoặc tài liệu chỉ gắn biểu quyết nháp mà người gọi không phải Chủ toạ / Thư ký — **cùng một body** |
| 500 | `MSG157` | danh sách | Lỗi đọc DB; FE không được hiển thị như danh sách rỗng |
| 403 | `MSG159` | `content?download=true` | Cuộc họp `Secret` |
| 403 | `MSG485` | `content?download=true` | Khách tải tài liệu của cuộc họp `Internal` ([ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md)); xem vẫn được, không ghi kiểm toán |
| 503 | `MSG158` | `content` | Không đưa được tệp, lỗi tạm thời: kho chưa cấu hình hoặc lỗi, DB lỗi, không ghi được nhật ký kiểm toán |
| 410 | `MSG382` | `content` (xem và tải về) | Dòng tài liệu còn nhưng object đã mất hẳn khỏi kho (`NoSuchKey`, ví dụ ai đó xoá thẳng trong bucket). Trước 02/11/2026 trả `MSG158` "Vui lòng thử lại", thử lại không bao giờ được |
| 422 | `MSG487` | `content?download=true` | Không gắn được watermark vào bản tải về (PDF hỏng hay có mật khẩu, part XML quá lớn, tiến trình con gắn watermark lỗi hay quá giờ); không trả bản chưa gắn, xem vẫn được ([ADR-0103](../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md)) |
| — | ~~`MSG488`~~ | — | **Ngừng dùng** ([ADR-0111](../05-decisions/0111-xem-tai-lieu-mat-chi-phu-watermark-tren-trinh-xem.md)): lần xem tài liệu cuộc họp `Secret` không còn gắn watermark vào tệp |
| 503 | `MSG160` | `content?download=true` | Như `MSG158`. Riêng lỗi DB ở bước kiểm tài khoản đang hoạt động (trước khi đọc tham số) luôn trả `MSG158` |

### Khách đọc tài liệu (SCRUM-123)

Khách (token từ `POST /api/guest-access/invitations/{id}/verify`, [contract UC-04](16-truy-cap-khach-uc04.md)) gọi được
**hai endpoint đọc** ở trên, với cùng response như thành viên. PO chốt 30/10/2026: Khách xem **mọi** tài liệu của cuộc họp
(không chỉ tài liệu gắn mục nghị sự hay biểu quyết) và **được tải về** — trừ cuộc họp `Secret`, vẫn `403/MSG159` như mọi
người (BR-081), và cuộc họp `Internal`, `403/MSG485` (chỉ xem trực tuyến, [ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md), SCRUM-282).

Mỗi request kiểm lại phiên Khách trong DB (`GuestSessionAccess`, cùng luật với Agenda / Thành phần tham dự, SCRUM-120):

- phiên chưa đăng xuất, chưa quá 12 giờ; lời mời chưa thu hồi; Khách đã khai tên hiển thị (`PUT …/session/profile`);
- `meetingId` trên đường dẫn là cuộc họp của lời mời;
- cuộc họp đang `Published` hoặc `InProgress` — `Ended` thì Khách mất quyền, thành viên vẫn đọc được.

Không đạt điều nào → `404/MSG156`, cùng body với tài liệu không tồn tại. Lỗi đọc DB khi kiểm phiên → `500/MSG157`
(danh sách), `503/MSG158` / `503/MSG160` (nội dung), không bao giờ coi là có quyền. Mọi endpoint **ghi** (tải lên, thêm từ
kho, gỡ, gắn/gỡ mục nghị sự) vẫn từ chối Khách bằng `403` body rỗng. **Góp ý mở cho Khách từ 02/11/2026** (BR-055, PO: Khách
góp ý được như Thành viên) — xem [Khách góp ý](#khách-góp-ý).

Kiểm thử: `tests/TrustCabinet.Web.Tests/GuestAccess/GuestDocumentAccessTests.cs` (PostgreSQL thật, phiên Khách đi qua
luồng UC-04 thật) — danh sách, xem, tải về, kiểm toán, Mật; cuộc họp khác; endpoint ghi `403`; chưa khai tên, đăng xuất,
`Ended`, thu hồi, hết hạn; lỗi đọc DB; token người dùng mang claim Khách; tài khoản bị khoá; luồng mở tài liệu → xác nhận
đã đọc → bỏ phiếu.

Khách đã nhận `documentsChanged` qua hub từ SCRUM-120, nên FE của Khách tải lại danh sách như thành viên. Đây là đường đọc để
Khách xác nhận đã đọc tài liệu của biểu quyết (UC-42) trước khi bỏ phiếu (`MSG252`, [contract biểu quyết](15-bieu-quyet.md)).

### Realtime

Sau mỗi lần tải lên thành công, hub `/hubs/meetings` gửi `documentsChanged` `{ "eventId", "meetingId", "occurredAt" }` cho mọi người
đang `JoinMeeting` và còn quyền xem cuộc họp (cùng nhóm người nhận với `agendaChanged`). Event chỉ báo "có thay
đổi", FE gọi lại `GET …/documents`. Mỗi event có `eventId` riêng như `agendaChanged`, nên lọc trùng theo
`eventId` trong `useMeetingEvents` không nuốt mất lần tải lên sau. Gửi event có giới hạn 2 giây (như agenda): hub hay DB
chậm không giữ phản hồi tải lên. Đổi mục đang bàn đã có `agendaChanged` (`Started` / `Completed`). Thêm từ kho, gỡ,
gắn và gỡ mục (SCRUM-58) phát cùng event này.

### Note cho FE (SCRUM-21)

- Token nằm trong JS (không có cookie), nên **không** mở thẳng URL `content` ở tab mới hay đặt vào `<a href>`. Gọi
  bằng client API (bearer) lấy `Blob`/`ArrayBuffer`, rồi đưa cho pdf.js / `docx-preview`; tải về thì
  `URL.createObjectURL` + `<a download>` với `fileName` từ danh sách. Mở tài liệu (cả từ phòng họp, UC-35a, UC-35b) = khung xem
  phủ trên trang đang đứng, tự gọi API ([ADR-0066](../05-decisions/0066-tai-lieu-mo-trong-khung-xem-tren-trang.md)).
- `client.ts` hiện đọc JSON; cần một biến thể trả `Blob` cho `content` nhưng vẫn đọc body JSON khi lỗi để lấy `code`.
- Nút Tải về ẩn khi `sensitivity === 'Secret'` (lấy từ `GET /api/meetings/{id}`); với Khách, ẩn khi phiên trả
  `canDownload = false` (cuộc họp `Secret` hoặc `Internal`). Server vẫn chặn; gặp `MSG485` thì FE đọc lại phiên Khách.
- Chỉ đọc sau khi kết thúc (BR-079, BR-080), nút Tải lên chỉ cho Chủ toạ/Thư ký: lấy `status` và `myMeetingRole` từ
  `GET /api/meetings/{id}`, endpoint danh sách không lặp lại.
- Nhóm **Biểu quyết** (UC-35a AF-1) lấy từ `votes`: "Đã đọc" khi có `readConfirmedAt`, "Chưa đọc" khi `canConfirmRead`,
  không nhãn trong các trường hợp còn lại (không phải người bỏ phiếu, biểu quyết chưa mở hay đã đóng); tài liệu gắn/gỡ khỏi biểu quyết làm ở tab Biểu quyết (UC-68), không ở
  tab Tài liệu.
- `MSG158`/`MSG160` là lỗi tạm thời: hiện nút thử lại. `MSG382` thì không (tệp đã mất). `MSG156` giữa chừng (tài liệu
  vừa bị gỡ, mất quyền): đóng trình xem và tải lại danh sách.
- Lắng nghe `documentsChanged`, `agendaChanged` và `voteChanged` để làm mới tab Tài liệu và panel trong phòng; với
  `voteChanged` thì bỏ qua `BallotCast` và `ConclusionRecorded` (lá phiếu và kết luận không đổi nhóm Biểu quyết, mà mỗi
  lá phiếu phát một event: N người bỏ phiếu là N lần đọc lại). FE gom các event còn lại thành `voteListChanged`.

### FE đã làm (SCRUM-21, SCRUM-107)

- `features/documents/DocumentsPanel.tsx` (`variant: 'page' | 'room'`, ADR-0011): tab Tài liệu ở chi tiết cuộc
  họp và panel "Tài liệu" trong phòng họp. Số thứ tự mục lấy theo thứ tự trong danh sách, không theo `position`
  (có thể nhảy số sau khi sắp xếp lại).
- Trình xem ở route `/mgmt/meetings/{id}/documents/{meetingDocumentId}`, ngoài khung ứng dụng: PDF bằng pdf.js
  (bản `legacy`, worker cùng origin, CSP không đổi), DOCX bằng `docx-preview`, XLSX thành bảng như Excel (dưới đây). Bấm tài liệu thì màn xem này mở trong
  khung phủ trên trang (`DocumentOverlay`, ADR-0066), trong phòng họp cũng vậy; ✕, Esc hay Back đóng. Route toàn màn
  hình còn cho Ctrl/⌘-click và link cũ: "‹ Tài liệu" về `?tab=documents` của cuộc họp.
- Tải lên đi qua hàng đợi ở trình duyệt ([ADR-0033](../05-decisions/0033-hang-doi-tai-len-o-trinh-duyet.md)): hộp thoại
  chỉ chọn và kiểm tệp, mỗi tệp một request `XMLHttpRequest` (`api.upload`, có tiến độ), chạy lần lượt; khay ở góc theo
  dõi, tự thử lại khi chắc chưa lưu, rồi chờ "Thử lại". FE không đếm trang và không gửi `pageCounts` (server đếm).
- Kiểm trước khi gửi dùng lại câu của `MSG164` (sai đuôi, rỗng, quá 10 MB) và `MSG288` (quá 10 tệp / 100 MB), không
  cấp mã mới. Hộp thoại ghi "lưu vào … thư mục của cuộc họp này", không ghi tên thư mục: chủ kho có thể đã đổi tên hay
  chuyển nó, và lần tải sau vẫn vào đúng thư mục đó (UC-36a).
- XLSX (SCRUM-285): `jszip` mở gói, đọc workbook theo quan hệ `officeDocument`, shared strings, number format và từng sheet
  hiện (sheet, dòng, cột ẩn và chart sheet bỏ qua); mỗi sheet một tab, bảng có tiêu đề cột A, B, … và số dòng. Chỉ hiện **giá trị
  Excel đã lưu** dưới dạng chữ (không chạy công thức, không màu/viền/ô gộp); số theo kiểu Việt Nam (`1.234,5`), ngày
  `dd/mm/yyyy`, giờ `HH:mm`, phần trăm. Mỗi sheet tối đa 1.000 dòng × 52 cột (quá thì ghi chú "chỉ hiện … đầu"); part
  XML nở ra quá 32 MB, hay cả workbook quá 48 MB (kiểm trước khi đọc sheet nào), thì không vẽ (`MSG383`), để tệp 10 MB
  nén cao không treo tab. Giới hạn đếm byte thật trong lúc giải nén và dừng ngay khi vượt, không tin cỡ tệp zip tự khai.
  Định dạng số có sẵn của Excel mà `styles.xml` không ghi ra (tiền tệ 5–8, kế toán/Comma Style 37–44) vẫn có phân cách hàng nghìn. Mọi ô là text React tự escape, nên
  tệp không chèn được HTML. Xác nhận đã đọc (UC-42) tính khi cuộn tới cuối sheet đang xem, không bắt xem hết mọi sheet (PO chốt 07/12/2026).
- pdf.js / docx-preview / bộ đọc XLSX không vẽ được tệp đã nhận (hỏng, định dạng chưa hỗ trợ): trình xem báo `MSG383` (FE), không có
  nút Thử lại.
- DOCX có font nhúng: docx-preview nạp font qua URL `blob:`, nên `font-src` của CSP server test có `blob:` (02/11/2026);
  trước đó mỗi tệp như vậy ghi 14–19 lỗi CSP trên console và chữ hiện bằng font thay thế.
- DOCX là nội dung người dùng tải lên, được dựng ngay trong origin của mình: trình xem tắt `renderAltChunks` (HTML nhúng
  sẽ thành `iframe` cùng origin) và chỉ giữ link `http:`, `https:`, `mailto:`, `#…` — link `javascript:` bị bỏ `href`,
  link ngoài mở ở tab mới. CSP của server test là lớp chặn thứ hai, không phải lớp duy nhất.
- Link nội bộ của DOCX (dòng mục lục, `#_Toc…`) cuộn tới bookmark ngay trong khung xem, không đổi URL (SCRUM-299):
  trình duyệt không tìm được bookmark nằm trong shadow root, còn thêm hash vào URL thì mất state giữ khung xem đang mở.
- CSS docx-preview sinh từ tệp (tên style, tên font) không được lọt ra trang (SCRUM-131): DOCX được vẽ trong một
  **shadow root**, nên selector của tệp chỉ khớp bên trong khung xem; tờ giấy `.docx-sheet` có `contain: paint`, nên
  nội dung `position: fixed`, `z-index` hay `:host` của tệp chỉ vẽ trong tờ giấy, không che được header. CSP không
  chặn được việc này vì `style-src` có `'unsafe-inline'`.
- Font nhúng: Chrome bỏ qua `@font-face` trong shadow root, nên trình xem đọc lại các rule `@font-face` của tệp, tạo
  `FontFace` gắn vào `document.fonts` (vẫn là URL `blob:`, nên vẫn cần `font-src blob:`) rồi bỏ thẻ `<style>` gốc.
  Font trùng tên font của app (`Be Vietnam Pro`…) bị bỏ qua, và font được gỡ khi rời trình xem.
- Giới hạn đã biết: không nạp `wasm` và font chuẩn của pdf.js (cần thêm `'wasm-unsafe-eval'` vào CSP), nên ảnh JPEG2000
  trong PDF scan có thể không hiện.
- Nhóm Biểu quyết (02/11/2026): mỗi biểu quyết một khối gập được, nhãn trạng thái như tab Biểu quyết, mỗi tài liệu có
  "Đã đọc" (giờ xác nhận ở tooltip) hoặc "Chưa đọc". Trong phòng họp là một mục "Biểu quyết" sau các mục nghị sự, chỉ
  hiện khi có.
- Điện thoại (≤ 720px): nút thao tác của dòng tài liệu xuống dòng dưới tên khi không đủ chỗ (Chủ toạ/Thư ký có 3 nút),
  để tên tệp không bị bẻ vài chữ một dòng.

### Kiểm thử (SCRUM-21)

`tests/TrustCabinet.Web.Tests/Documents/MeetingDocumentReadEndpointsTests.cs` (PostgreSQL thật, kho tệp trong bộ
nhớ): nhóm theo mục đúng thứ tự `position`, tài liệu gắn mục 1 và 3 hiện ở cả hai, tài liệu chung, tài liệu đã gỡ
không hiện, `currentAgendaItemId`, `pageCount`/`commentCount`/`addedBy`; cuộc họp rỗng; cuộc họp đã kết thúc vẫn đọc
được; người ngoài, cuộc họp không tồn tại, thành viên của cuộc họp `Draft` → cùng `404/MSG156`; lỗi đọc DB →
`MSG157`; byte trả về khớp, header `attachment` + `filename*`, `no-store`, `nosniff`, `Content-Length`; `Normal`
không ghi kiểm toán; `Internal` xem không ghi, tải về ghi `document.downloaded` trước khi gửi tệp, lỗi ghi thì `MSG160`
(SCRUM-282); `Secret` xem được và ghi `document.viewed`, tải về `403/MSG159` (cả Chủ toạ) không ghi gì thêm;
tài liệu đã gỡ / của cuộc họp khác / không tồn tại → `MSG156`, kể cả
khi tải về từ cuộc họp `Secret` (không trả `403` để lộ ID); tải về `Secret` khi object thiếu vẫn `MSG159` (chặn trước khi
chạm kho); lỗi DB lúc tra tài liệu → `MSG158`/`MSG160`;
object đã mất → `410/MSG382` cả xem lẫn tải, kho chưa cấu hình → `MSG158`, không ghi kiểm toán; lỗi ghi kiểm toán → không gửi tệp;
tải lên phát `documentsChanged` chỉ cho người đã join cuộc họp đó, tải lên lỗi không phát.
Phương án B (03/11/2026): tài liệu của biểu quyết chỉ nằm ở nhóm biểu quyết, không ở `general`; tài liệu chỉ gắn biểu
quyết nháp → Thành viên không thấy, xem nội dung và góp ý `404/MSG156` cùng body với ID lạ, Thư ký xem được, gắn thêm mục
nghị sự hoặc biểu quyết đã mở/đã đóng thì Thành viên đọc được. `VoteReadConfirmationTests`: `canConfirmRead` true với Khách
có quyền bỏ phiếu (qua `GuestInvitationId`) và Thành viên, false với Chủ toạ không có trong danh sách bỏ phiếu, và false
khi cuộc họp đã kết thúc dù biểu quyết vẫn `Open`.

## SCRUM-58 · Gắn và gỡ tài liệu của cuộc họp

SCRUM-112 (58c): UC-36a luồng chính (chọn từ kho), UC-36b (gắn vào mục nghị sự, ba nguồn), UC-36c (gỡ khỏi cuộc họp),
UC-36d (gỡ khỏi một mục). Sequence: `UC36a_AddDocumentsFromLibrary`, `UC33b_…`, `UC33c_…`, `UC33d_…` (nhánh
`docs/scrum-91-92-fe07-kho-tai-lieu`). Theo phương án (b) BA chốt 27/10/2026: chức năng riêng, không đi qua form sửa
mục nghị sự.

**Quyền, chung cho mọi endpoint dưới đây**: Chủ toạ hoặc Thư ký **hiện tại** của chính cuộc họp đó (`MeetingRole`,
không phải quyền toàn hệ thống), tới khi cuộc họp `Ended` hoặc `Cancelled` (BR-070, BR-071, UC-36b, UC-36d, BR-028); trạng thái mục nghị sự không khoá
liên kết. Thứ tự: không xem được cuộc họp → `404 MSG174`; xem được nhưng không phải Chủ toạ/Thư ký → `403` (mã theo
thao tác); đã kết thúc → `409` (mã theo thao tác); đã huỷ → `409 MSG349` (mọi thao tác). Mỗi thao tác chạy trong **một** transaction có khoá cuộc họp và kiểm
quyền dưới khoá, nên mất vai trò hay cuộc họp vừa kết thúc giữa chừng vẫn bị chặn đúng mã. Thành công thì phát
`documentsChanged` như khi tải lên.

`PUT /api/meetings/{id}/agenda/{itemId}` vẫn nhận `documentIds` (chỉ Thư ký, mã của Agenda), nhưng từ 30/10/2026 FE không
gửi nữa và thiếu field thì giữ nguyên liên kết ([08-chuong-trinh-nghi-su.md](08-chuong-trinh-nghi-su.md)). FE gắn tài liệu
cho một mục bằng các endpoint dưới đây, từ nút ghim trên dòng của mục ở tab Nội dung (hiện khi `actions.canLinkDocuments`)
và ở tab Tài liệu.

### `POST /api/meetings/{id}/documents` — thêm từ kho (UC-36a)

Body `{ "documentIds": ["<id tài liệu trong kho>", …] }`. Mỗi tài liệu phải **của chính người gọi** và còn trong kho;
không chọn gì hoặc có tài liệu không hợp lệ → `400 MSG249` (BR-072, BR-073). Tệp đã có trong cuộc họp (cùng `StoredFile`, chưa
gỡ) → `409 MSG165` (BR-072, BR-073). Tất cả hoặc không (UC-36a, UC-36b, UC-39). ID trùng trong mảng được gộp. FE biết trước tài liệu nào sẽ bị
`MSG165` qua `inMeeting` của `GET /api/documents?meetingId=` ([14-kho-tai-lieu-ca-nhan.md](14-kho-tai-lieu-ca-nhan.md),
SCRUM-124); mã này vẫn là lớp chặn khi người khác vừa thêm.

Mỗi tài liệu thành một `MeetingDocument` **chung** (chưa gắn mục), trỏ cùng `StoredFile` của dòng kho, `DocumentId` là
dòng kho, `fileName` chép **tên hiện tại** trong kho (BR-011, UC-40b). Không chép byte (ADR-0018).

`201` cùng dạng tải lên: `{ "code": "MSG161", "message", "meetingId", "addedCount", "documents": [ { "id", "fileName",
"contentType", "byteSize", "pageCount" } ] }`. Lỗi khác: `403 MSG162`, `409 MSG172`, `503 MSG166`.

### `DELETE /api/meetings/{id}/documents/{meetingDocumentId}` — gỡ khỏi cuộc họp (UC-36c)

Đặt `RemovedAt`, `RemovedById`, xoá mọi liên kết mục nghị sự của tài liệu. Dòng và **góp ý giữ lại làm lịch sử** nhưng
không còn hiện ở danh sách, trình xem hay góp ý (BR-074–BR-076). Thêm lại cùng tệp sau đó là một lần thêm mới: dòng mới,
không có góp ý cũ (BR-074–BR-076). Cuộc họp khác dùng cùng tệp không bị ảnh hưởng. Dòng kho không đổi.

`200 { "code": "MSG167", "message", "meetingId", "meetingDocumentId" }`. Lỗi: `403 MSG169`, `409 MSG248`; tài liệu đã gỡ
hoặc của cuộc họp khác → `404 MSG170` (**cùng body**, BR-074–BR-076); `503 MSG171`.

Đặc tả cũ chặn khi "đã có biên bản" (BR-070, BR-071); biên bản chỉ có sau khi cuộc họp kết thúc, nên chặn ở `Ended` đã bao gồm.

### `POST /api/meetings/{id}/agenda/{itemId}/documents[…]` — gắn vào mục nghị sự (UC-36b)

Ba nguồn, ba endpoint, cùng mã thành công `200 MSG238`:

| Nguồn | Endpoint | Body |
|---|---|---|
| Tài liệu đã có trong cuộc họp (luồng chính) | `POST …/agenda/{itemId}/documents` | `{ "documentIds": ["<MeetingDocument ID>", …] }` |
| Chọn từ kho (AF-2) | `POST …/agenda/{itemId}/documents/from-library` | `{ "documentIds": ["<id tài liệu trong kho>", …] }` |
| Tải từ máy (AF-1) | `POST …/agenda/{itemId}/documents/upload` | multipart như `POST …/documents/upload` |

`200 { "code": "MSG238", "message", "meetingId", "agendaItemId", "documents": [ … ] }` — `documents` là các tài liệu
**mới thêm vào cuộc họp** (AF-1, AF-2); luồng chính không thêm tài liệu nên mảng rỗng.

- Mục nghị sự phải thuộc cuộc họp này, không thì `404 MSG242` (BR-078) — với AF-1 kiểm **trước khi đọc body**, cùng lúc
  với quyền (như UC-36a AF-1; đặc tả UC-36b AF-1 bước 2 còn ghi kiểm tệp trước).
- Luồng chính: mọi tài liệu phải còn trong cuộc họp, không thì `404 MSG170` (cả khi mảng rỗng); tài liệu đã gắn mục này
  → `409 MSG243` (UC-36b); liên kết với mục **khác** giữ nguyên. Lỗi lưu `503 MSG244`.
- AF-2: như UC-36a (`400 MSG249`), rồi thêm vào cuộc họp và gắn mục trong cùng transaction. Tài liệu kho có tệp **đã
  có trong cuộc họp** không bị từ chối `MSG165` như ở nhóm chung: tài liệu cuộc họp sẵn có được gắn vào mục, như khi chọn
  ở luồng chính (không thêm dòng mới, không đổi tên); đã gắn mục này thì `409 MSG243`. `documents` chỉ liệt kê tài liệu
  mới thêm. Lỗi lưu
  `503 MSG166` (theo sequence).
- AF-1: như UC-36a AF-1 — giới hạn `MSG288` (PO 27/10/2026 áp cho UC-36b AF-1), kiểm tệp `MSG164`, dòng kho vào thư mục
  `<tên cuộc họp> – dd/mm/yyyy`, cùng thứ tự ghi kho tệp; thêm liên kết mục trong cùng transaction. Lỗi lưu `503 MSG166`.
- Tất cả hoặc không (UC-36b). Lỗi chung: `403 MSG240`, `409 MSG247`.

### `DELETE /api/meetings/{id}/agenda/{itemId}/documents/{meetingDocumentId}` — gỡ khỏi một mục (UC-36d)

Xoá **đúng một** liên kết; tài liệu vẫn ở cuộc họp, giữ liên kết với mục khác, hết liên kết thì về nhóm chung, trừ khi
một biểu quyết còn gắn nó (UC-36b, UC-36d).
Thứ tự theo sequence: tài liệu còn trong cuộc họp (`404 MSG170`) → mục thuộc cuộc họp (`404 MSG242`) → liên kết tồn tại
(`404 MSG246`). `200 { "code": "MSG239", "message", "meetingId", "agendaItemId", "meetingDocumentId" }`. Lỗi khác:
`403 MSG241`, `409 MSG247`, `503 MSG245`.

### Note cho FE (SCRUM-58)

- Menu ⋯ của tài liệu: "Gỡ khỏi cuộc họp" (UC-36c, hộp xác nhận) và, trong nhóm của một mục, "Gỡ khỏi mục này" (UC-36d).
  Chỉ hiện cho Chủ toạ/Thư ký hiện tại khi cuộc họp chưa `Ended` và chưa `Cancelled` (`myMeetingRole`, `status` từ
  `GET /api/meetings/{id}`).
- Hộp thêm tài liệu có tab "Từ kho của tôi" (UC-36a) gọi `GET /api/documents` để duyệt kho; nút thêm ở từng mục mở cùng
  hộp đó với ba nguồn (UC-36b).
- `MSG170`/`MSG246`/`MSG242` nghĩa là dữ liệu đã cũ: tải lại danh sách. `MSG162`/`MSG169`/`MSG240`/`MSG241`/`MSG172`/
  `MSG247`/`MSG248`/`MSG349` có thể đến sau khi mở hộp thoại: đóng hộp và tải lại cuộc họp.
- Tab Nội dung cuộc họp hiện tài liệu theo mục từ `GET …/agenda`; sau gắn/gỡ chỉ có `documentsChanged`, nên tab đó cần
  nghe thêm event này nếu muốn tự làm mới.

## SCRUM-23 · Góp ý trên tài liệu

UC-38 (AF-1 gắn trang PDF, AF-2 trả lời). Sequence: `UC38_CommentOnMeetingDocument`. Góp ý gắn vào **tài liệu trong
một cuộc họp** (`MeetingDocument`): cùng tệp ở hai cuộc họp có hai luồng góp ý riêng.

**Quyền**: ai xem được cuộc họp thì đọc và viết được góp ý (`MeetingReadPolicy`, BR-082, BR-079, BR-080) — kể cả Người duyệt và
Người tổ chức. Không xem được cuộc họp, tài liệu đã gỡ, hoặc tài liệu của cuộc họp khác → `404 MSG156` (cùng body).

### `GET /api/meetings/{id}/documents/{meetingDocumentId}/comments`

`200`:

```json
{
  "meetingDocumentId": "…",
  "canComment": true,
  "comments": [
    {
      "id": "…", "body": "Xem lại số liệu trang này", "pageNumber": 3,
      "author": { "userId": "…", "guestInvitationId": null, "name": "Nguyễn Văn A", "isGuest": false },
      "createdAt": "2026-10-27T03:15:00+00:00",
      "replies": [ { "id": "…", "body": "Đã sửa", "pageNumber": null, "author": { "…": "…" }, "createdAt": "…", "replies": [] } ]
    }
  ]
}
```

- Góp ý gốc xếp cũ trước; trả lời nằm trong `replies` của góp ý gốc, cũ trước, **một cấp** (UC-38).
- `canComment`: `false` khi cuộc họp đã kết thúc hoặc đã huỷ — ẩn ô viết (BR-079, BR-080).
- `author.isGuest` + `guestInvitationId`: góp ý của Khách đã xác minh, `name` là tên tự khai ở UC-04 bước 5 (ADR-0016; chưa
  khai thì tên Thư ký đặt trong lời mời) — FE hiện kèm nhãn **Khách** (thống nhất nhãn từ PR #222).
- Lỗi: `404 MSG156`, `500 MSG204`.

### `POST /api/meetings/{id}/documents/{meetingDocumentId}/comments`

Body `{ "body": "…", "pageNumber": 3, "parentCommentId": null }`. Thứ tự kiểm theo sequence:

1. Nội dung cắt khoảng trắng, không trống (`400 MSG200`, UC-38), ≤ 4.000 ký tự (`400 MSG348`).
2. Dưới khoá chia sẻ (`FOR SHARE`) trên dòng cuộc họp, và với Khách cả trên dòng `guest_sessions` của phiên: xem được
   cuộc họp và tài liệu còn trong cuộc họp (`404 MSG156`), cuộc họp chưa kết thúc (`409 MSG251`; Khách thì `404 MSG156`,
   BR-055) và chưa huỷ (`409 MSG349`), kể cả khi vừa kết thúc/huỷ hay Khách vừa Thoát lúc đang gửi: góp ý vào trước, hoặc
   bị từ chối. Các góp ý không phải chờ nhau.
3. Trả lời (AF-2): `parentCommentId` phải là góp ý của chính tài liệu này (không thì `404 MSG156`); trả lời một câu trả
   lời thì vào luồng của góp ý gốc.
4. `pageNumber` chỉ giữ với **PDF**, ở góp ý gốc, và trong khoảng `1…pageCount` nếu biết số trang; ngoài ra lưu `null`
   (DOCX không có trang, UC-38). Trả lời không mang trang riêng.
5. Ghi tác giả và thời điểm (UC-38). Lỗi lưu `503 MSG202`.

`201 { "code": "MSG199", "message": "Đã gửi góp ý.", "comment": { …như một phần tử của GET, replies rỗng… } }`.

### Note cho FE (SCRUM-23)

- `commentCount` ở danh sách tài liệu (tab Tài liệu, panel phòng họp) đếm cả góp ý và trả lời. Gửi góp ý không phát
  `documentsChanged` mà phát `commentsChanged` `{ eventId, meetingId, occurredAt }` cho mọi người đang đọc được cuộc họp
  đã join, không kèm id tài liệu; FE đọc lại danh sách và panel Góp ý đang mở
  ([25](25-tu-cap-nhat-khi-nguoi-khac-thay-doi.md)).
- Trang PDF: gửi `pageNumber` là trang đang xem nếu người dùng chọn gắn trang; DOCX không gửi.
- `MSG251`/`MSG349` giữa chừng: tải lại góp ý (`canComment` sẽ là `false`) và giữ nội dung đang soạn để người dùng chép lại.

### Khách góp ý

Từ 02/11/2026 (PO: Khách góp ý được như Thành viên, BR-055; UC-38 có Khách là actor), cả `GET` và `POST` nhận **token Khách**
của UC-04 (`RequireActiveUserOrGuest`, danh tính qua `IMeetingGuestIdentityResolver`) như hai endpoint đọc tài liệu:

- Mỗi request kiểm lại phiên Khách như [Khách đọc tài liệu](#khách-đọc-tài-liệu-scrum-123): phiên còn hiệu lực, đã khai tên,
  lời mời chưa thu hồi, đúng cuộc họp, cuộc họp `Published`/`InProgress`. Không đạt → `404 MSG156` (cùng body). `POST` kiểm
  lại dưới khoá chia sẻ trên dòng cuộc họp, nên thu hồi lời mời hay kết thúc cuộc họp lúc Khách đang gửi vẫn bị chặn.
- Cuộc họp `Ended`: Khách **mất hẳn** quyền xem cuộc họp (BR-055), nên nhận `MSG156`, không phải `MSG251` chỉ đọc như thành viên.
- Góp ý ghi `GuestInvitationId` (không có `AuthorId`), `author.name` là tên tự khai. Thu hồi lời mời: góp ý cũ giữ nguyên tác giả.
- Trả lời một cấp, số trang PDF, giới hạn độ dài, `MSG200`/`MSG348`/`MSG202`/`MSG204` như thành viên.

Kiểm thử: `GuestDocumentAccessTests` (phiên Khách đi qua luồng UC-04 thật) — góp ý, trả lời, tên tự khai, dòng DB; thu hồi
lời mời → `MSG156`, góp ý cũ vẫn còn; cuộc họp khác, tài liệu của cuộc họp khác, cuộc họp đã kết thúc → `MSG156`.

## Lưu trữ và cấu hình

Section `FileStorage` (ADR-0024). `ServiceUrl`, `BucketName`, `AccessKeyId`, `SecretAccessKey` là bí
mật — `dotnet user-secrets` khi dev, biến môi trường `FileStorage__*` khi deploy, không đặt trong
`appsettings.json`. Thiếu một trong bốn giá trị thì app vẫn chạy, upload trả `503/MSG166` và job dọn
đứng yên. Hướng dẫn: [03-co-so-du-lieu.md §5](../02-design/03-co-so-du-lieu.md#5-kho-tệp-tài-liệu) và
[deploy/README.md](../../deploy/README.md).

- Endpoint tự đọc multipart bằng `MultipartReader` thay vì `ReadFormAsync`: `ReadFormAsync` đọc trọn mọi part
  không phải tệp thành chuỗi, to bao nhiêu cũng vậy (`ValueLengthLimit` chỉ áp cho form urlencoded). Part tệp ghi
  ra tệp tạm trên đĩa, không giữ trong RAM, và bị xoá khi request kết thúc; part khác (kể cả `pageCounts`) bị bỏ qua
  không đọc. Giới hạn body chỉ nâng lên 201 MB cho riêng endpoint này (Kestrel mặc định 30 MB).
- Tên tệp được lưu nguyên văn (chỉ bỏ phần đường dẫn). Endpoint `content` của SCRUM-21 mã hoá tên trong
  `Content-Disposition` (`filename*=UTF-8''…`) thay vì chèn thẳng.
- Kho tệp có `OpenReadAsync(key)` đọc object theo luồng; endpoint `content` của SCRUM-21 dùng nó. CSP của server test không đổi.

### Job dọn file mồ côi (BR-077)

`OrphanFilePurgeWorker` chạy lúc khởi động rồi mỗi `FileStorage:OrphanPurgeIntervalMinutes` (mặc định
60). Mỗi lượt duyệt hết, từng loạt 100, các `StoredFile` thoả: `PurgedAt` rỗng, không còn `Document`, không còn
`MeetingDocument` có `RemovedAt` rỗng, `UploadedAt` cũ hơn `FileStorage:OrphanGracePeriodHours` (mặc
định 24, tối thiểu 1 dù cấu hình thấp hơn: dòng `StoredFile` của một lần tải đang chạy cũng chưa ai trỏ tới cho
tới khi commit). Xoá object rồi ghi `PurgedAt`; **giữ** dòng `StoredFile`. Xoá lỗi thì tệp đó ngồi ngoài phần còn lại
của lượt và để lượt sau thử lại, nên vài tệp xoá mãi không được không chặn các tệp phía sau. Dòng `StoredFile`
của một lần tải không hoàn tất (ghi trước khi đẩy object, xem bước 6) cũng thoả điều kiện, nên object của nó được
dọn theo cùng đường này. Lỗi bất kỳ trong một lượt, kể cả timeout của SDK (ném `OperationCanceledException`), chỉ
được ghi log; chỉ việc tắt app mới dừng job.

Từ SCRUM-58, xoá khỏi kho (UC-40a) và gỡ khỏi cuộc họp (UC-36c) là hai đường đưa một tệp về trạng thái không còn ai
tham chiếu; job vẫn được kiểm bằng `OrphanFilePurgerTests`.

## Dữ liệu cá nhân (Luật 91/2025/QH15)

Tài liệu cuộc họp có thể chứa dữ liệu cá nhân. Byte nằm trong kho tệp trên đĩa server `app`, mà server test đặt ở
Singapore, ngoài Việt Nam, tức là chuyển dữ liệu cá nhân xuyên biên giới (Điều 20). Server test chỉ dùng dữ liệu
giả. Byte bị xoá khỏi kho tệp khi job dọn chạy (sau khi không còn ai tham chiếu); dòng `StoredFile` giữ tên
tệp và SHA-256 làm bằng chứng, không giữ nội dung. Nghĩa vụ khi đưa vào dùng thật ghi ở ADR-0024.

## Migration

`MeetingDocumentsOnStoredFiles` đưa cả cụm tài liệu về mô hình đích một lần: `stored_files`, `folders`,
`documents` (dòng kho), `meeting_documents`, `meeting_document_agenda_items`, `document_comments` trỏ
`meeting_document_id` (thêm `guest_invitation_id`, check đúng một tác giả). Migration **xoá** ba bảng
cũ (`documents`, `document_versions`, `document_comments`): chúng chưa bao giờ có endpoint tải lên nên
chỉ chứa fixture dev không có byte. Fixture Agenda chỉ được seed dưới dạng `MeetingDocument` (không có
object trên kho, nên liệt kê được nhưng chưa mở được) trên **DB mới**. Seeder bỏ qua cuộc họp đã tồn tại, nên
DB dev cũ và server test **mất hẳn** hai tài liệu fixture mỗi cuộc họp `[SCRUM-25]` sau migration; muốn có lại thì
seed lại từ đầu (`docker compose down -v`, [deploy/README.md](../../deploy/README.md) mục xoá dữ liệu).

Từ SCRUM-98, một tài liệu gắn được nhiều mục khi lập chương trình (bảng nối, ADR-0020 §5); sửa một
mục chỉ đổi liên kết của mục đó. UC-36b, UC-36d (SCRUM-58) có endpoint gắn/gỡ riêng; SCRUM-58 không thêm migration.

## Kiểm thử

`tests/TrustCabinet.Web.Tests/Documents/`:

- `MeetingDocumentEndpointsTests` (PostgreSQL thật, kho tệp trong bộ nhớ): 3 PDF + 1 DOCX; 1 XLSX tải lên rồi đọc lại nguyên byte (SCRUM-285); Chủ toạ;
  ảnh đổi đuôi, DOCM, XLSM, `.xls`, zip thiếu `word/document.xml`; 11 tệp; body khai > 100 MB; tổng hai tệp quá 100 MB; tệp quá 10 MB; không
  tệp / không multipart; Thành viên, Người tổ chức, người ngoài, cuộc họp không tồn tại; Thư ký đã bị
  gỡ, tài khoản bị khoá; cuộc họp đã kết thúc và kết thúc giữa lúc tải; kho tệp lỗi ở tệp thứ hai; DB lỗi
  sau khi object đã lên; xoá dọn cũng lỗi (object còn lại có dòng `StoredFile` cho job dọn); dòng `StoredFile`
  có trước khi object được đẩy; `pageCounts` (kể cả dài 1 KB) bị bỏ qua và số trang là số server đếm, PDF chỉ có header
  và PDF có rác sau `%%EOF` → `MSG164`, quá 64 part, part lạ 1 MB bị bỏ qua; chưa cấu hình
  kho; dùng lại thư mục sau khi đổi tên/chuyển,
  tạo lại sau khi xoá; Agenda liệt kê tài liệu vừa tải.
- `DocumentFileRulesTests`: nhận diện theo nội dung (HTML giả PDF, DOCM giả DOCX, XLSX và XLSM/XLTX/XLSB bị từ
  chối, `.xls` bị từ chối, XLSX đặt tên `.docx` và ngược lại, central directory quá lớn;
  DOCX có BOM và chỉ khai `Default` như `System.IO.Packaging` ghi, main part tên khác, DOCX Strict, thiếu
  `_rels/.rels`),
  tên tệp có ký tự định dạng (U+202E, U+200B),
  đuôi phải khớp nội dung, tên tệp, ngày thư mục theo giờ Việt Nam, giới hạn tổng kiểm trước khi đọc tệp,
  `pageCount` chỉ cho PDF.
- Thêm ở endpoint: mất vai trò Thư ký giữa lúc tải → `MSG162` và object bị xoá; Thành viên gửi tệp sai → `MSG162`
  (quyền kiểm trước); HTML giả PDF và PDF mang tên `.html` → `MSG164`.
- `MeetingDocumentChangeEndpointsTests` (SCRUM-58): thêm từ kho (tên hiện tại, không chép byte, ID trùng gộp); không
  chọn / tài liệu của người khác → `MSG249`, tệp đã có → `MSG165`; Thành viên `MSG162`, người ngoài `MSG174`, lỗi lưu
  `MSG166`, đã kết thúc `MSG172`; gỡ giữ góp ý, xoá liên kết mục, phát `documentsChanged`, gỡ lại → `MSG170`; thêm lại tệp
  đã gỡ là dòng mới không có góp ý cũ; gỡ: Thành viên `MSG169`, tài liệu của cuộc họp khác `MSG170`, lỗi lưu `MSG171`, đã
  kết thúc `MSG248`; gắn mục giữ liên kết mục khác, gắn lại `MSG243`; mục của cuộc họp khác `MSG242`, có tài liệu đã gỡ /
  mảng rỗng `MSG170` không gắn gì; Thành viên `MSG240`, lỗi lưu `MSG244`, đã kết thúc `MSG247`; từ kho thêm và gắn một
  lần, tệp đã có trong cuộc họp thì gắn tài liệu sẵn có cho mục khác và `MSG243` cho mục đã gắn, `MSG249`, lỗi lưu `MSG166`; tải từ máy vào mục (thư mục cuộc họp, liên kết), mục không có → `MSG242`
  trước khi đọc body, tệp sai `MSG164`, Thành viên `MSG240`; gỡ khỏi mục từng liên kết rồi về nhóm chung, gỡ lại `MSG246`;
  Thành viên `MSG241`, tài liệu đã gỡ `MSG170`, mục lạ `MSG242`, lỗi lưu `MSG245`, đã kết thúc `MSG247`. Cuộc họp đã
  huỷ: cả 7 thao tác (kể cả `/upload`) → `MSG349`, không gì thay đổi; thêm, tải lên, gắn, từ kho, tải vào mục, gỡ liên
  kết đều phát `documentsChanged`; Chủ toạ đã bị loại và Chủ toạ cuộc họp khác → `MSG174`, Thư ký bị khoá tài khoản → `403`.
- `DocumentCommentEndpointsTests` (SCRUM-23): góp ý trang 3 trên PDF, DOCX và trang ngoài số trang không giữ trang,
  `commentCount`; trả lời một câu trả lời vào luồng gốc, cha lạ → `MSG156`; trống `MSG200`, quá dài `MSG348`; đã kết thúc
  `MSG251` và `canComment: false`; đã huỷ `MSG349` và `canComment: false`; Người tổ chức và người duyệt góp ý được; người ngoài, tài liệu của cuộc họp khác, tài liệu đã gỡ → `MSG156` (góp ý cũ vẫn trong
  DB); cùng tệp ở hai cuộc họp không thấy góp ý của nhau; lỗi lưu `MSG202`, lỗi đọc `MSG204`.
- `OrphanFilePurgerTests`: chỉ dọn tệp không còn tham chiếu và quá thời gian chờ; xoá lỗi thì để lượt sau;
  100 tệp xoá lỗi không chặn tệp thứ 101; thời gian chờ cấu hình 0 vẫn giữ tệp mới tải 30 phút.

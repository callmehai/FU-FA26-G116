# Dự thảo AI, bản nháp và ban hành biên bản — SCRUM-36, SCRUM-32, SCRUM-33

Theo [ADR-0054](../05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md): làm như AI-eCabinet, gồm hai bước.

1. **Dự thảo:** AI viết 3 mục của biên bản. Chủ toạ hoặc Thư ký sửa rồi duyệt.
2. **Bản nháp biên bản:** điền mẫu Biên bản (Nghị định 30, Mẫu 1.4) từ hồ sơ cuộc họp, cộng với dự thảo hiện có, đã duyệt
   hay chưa (như `Compose` của eCab).

Mã thông báo: `MSG384`–`MSG406`, và `MSG424`–`MSG434`, `MSG456` cho duyệt và ban hành ([danh mục](00-danh-muc-ma-thong-bao.md)). Kiểu dữ liệu FE:
[`frontend/src/types/summary.ts`](../../frontend/src/types/summary.ts).

## Quyền

| Ai | Dự thảo | Bản nháp biên bản |
|---|---|---|
| Chủ toạ, Thư ký hiện tại | Xem, tạo, tạo lại, sửa, duyệt; xem dữ liệu AI đã dùng | Xem mọi bản, tạo, tạo lại, sửa, tải Word, tải PDF; Thư ký gửi duyệt, Chủ toạ duyệt hoặc trả lại, cả hai tạo bản đính chính |
| Người khác đọc được cuộc họp (trừ Khách) | Chỉ xem, và chỉ sau khi đã duyệt (`summary: null` trước đó) | Xem và tải Word, tải PDF bản đã ban hành và bản đã thay thế (PO 08/11/2026). Không thấy bản nháp, chờ duyệt, bị trả lại hay bản đính chính đang soạn |
| Không đọc được cuộc họp | `404` | `404` |

- Tạo dự thảo và tạo (hoặc tạo lại) biên bản chỉ được làm khi cuộc họp **đã kết thúc** (`MSG386`, `MSG398`; Khánh
  19/11/2026 — trước đó được làm từ lúc cuộc họp bắt đầu). Dự thảo AI còn cần ít nhất một câu nói (`readiness.sentences`
  > 0: câu micro còn giữ, hoặc dòng gỡ băng đã xong), không thì `MSG481` — chỉ có chương trình và biểu quyết thì AI tự
  bịa phần còn lại. Biên bản theo mẫu không cần câu nói: mẫu điền từ hồ sơ cuộc họp và Thư ký viết tiếp. Bản nháp đã
  tạo trước đó vẫn sửa được như cũ.
- Server kiểm tra lại quyền ở mọi request.
- Biên bản của cuộc họp Mật không ai tải được, kể cả Chủ toạ, Thư ký (`MSG405`). Tải biên bản (Word hay PDF) của cuộc
  họp Nội bộ ghi một dòng nhật ký `minutes.downloaded` trước khi trả tệp; không ghi được thì không trả tệp (`MSG403`).
  Cuộc họp Thường không ghi ([ADR-0089](../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md), SCRUM-282).
- Khách không bao giờ thấy biên bản (PO 07/11/2026): Khách không phải người tham dự mà chính sách đọc cuộc họp tính.

## Dự thảo — `/api/meetings/{id}/summary`

| Method | Đường dẫn | Kết quả |
|---|---|---|
| `GET` | `/api/meetings/{id}/summary` | `200` `SummaryState` |
| `POST` | `/api/meetings/{id}/summary` | `202` `MSG384` + `SummaryState`. Đưa vào hàng chờ; dự thảo cũ vẫn đọc được tới khi bản mới xong. Ghi audit `summary.requested` cùng giao dịch (Lộc 12/12/2026) |
| `PUT` | `/api/meetings/{id}/summary` | `200` `MSG388`. Body `{ objectives, discussion, conclusions }`. Bỏ trạng thái đã duyệt. Server bỏ dòng trống trong mỗi mục trước khi lưu (AI viết dự thảo cũng không để dòng trống) |
| `POST` | `/api/meetings/{id}/summary/review` | `200` `MSG391`. Body `{ confirmed: true }` — người duyệt đã tích "đã đọc và xác nhận nội dung dự thảo"; thiếu hoặc `false` → `400` `MSG486` (Lộc 30/11/2026). Từ đây người dự họp khác xem được. Ghi audit `summary.reviewed` cùng giao dịch với dấu đã duyệt |

```jsonc
// SummaryState
{
  "summary": {
    "status": "Queued | Running | Ready | Failed",
    "draft": {
      "objectives": "…",          // I. Mục tiêu và phạm vi cuộc họp
      "discussion": "1. …\n…",    // II. Nội dung thảo luận và đánh giá, mỗi mục nghị sự một phần "n. <tên>"
      "conclusions": "1. Kết luận của chủ trì\n…\nKết quả biểu quyết:\n- …\n2. Nhiệm vụ, sản phẩm và thời hạn\n…",
      "sources": [{ "agendaItemId": "…", "title": "…", "from": "ISO", "to": "ISO", "lines": 9 }]
    },
    "model": "qwen2.5:7b-instruct", "generatedAt": "ISO", "requestedAt": "ISO", "requestedBy": { "id": "…", "fullName": "…" },
    "errorMessage": "", "reviewedBy": null, "reviewedAt": null, "editedBy": null, "editedAt": null
  },
  "canManage": true,
  "aiReady": true,                 // server đã cấu hình máy AI
  "readiness": {                   // chỉ Chủ toạ, Thư ký; null với người khác
    "sentences": 16, "unnamedVoices": 0, "transcribing": 0, "failedTranscripts": 0,
    "agendaItems": 2, "agendaItemsTimed": 2, "closedVotes": 1,
    "transcriptChangedAt": "2026-11-05T03:12:40Z"
  },
  "inputFacts": {                  // chỉ Chủ toạ, Thư ký; null với người khác, khi chưa có dự thảo, hoặc dự thảo viết trước khi lưu hồ sơ
    "title": "…", "agendaItems": 2, "agendaConclusions": 1, "lines": 184,
    "speakers": ["Hoàng Đức Lộc", "Người nói 1"], "from": "ISO", "to": "ISO",
    "votes": ["… Kết luận: Thông qua."], // hệ thống tự chép vào mục III, không gửi cho AI
    "handOutLines": 3              // câu giao việc đưa riêng cho bước viết mục I và III
  }
}
```

- **Hồ sơ đầu vào AI** (Hải 12/12/2026: thầy hỏi AI lấy kết quả từ đâu) được lưu cùng dự thảo trong
  `meeting_summaries.ai_input`, mã hoá như `content`, và bị thay cùng lúc với dự thảo khi AI viết lại. Sửa tay dự thảo
  không đổi nó. Chủ toạ, Thư ký xem phần *Hồ sơ đã dùng* (`inputFacts`) bằng nút biểu tượng trên thẻ *Dự thảo nội dung*
  (Lộc 13/12/2026, [ADR-0112](../05-decisions/0112-chu-toa-thu-ky-xem-ho-so-dau-vao-ai.md)). Lời nhắc và câu trả lời nguyên văn
  không có trong `SummaryState`: quản trị mở chúng từ dòng *Tạo dự thảo AI* của nhật ký hệ thống,
  [`GET /api/audit-log/{id}/ai-input`](21-nhat-ky-kiem-toan.md#get-apiaudit-logidai-input) (Lộc 12/12/2026,
  [ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)).
- **Tài liệu cuộc họp** không được đưa cho AI, kể cả tên tệp (ADR-0112).
- **Polling:** FE gọi lại `GET` mỗi 5 giây khi `status` là `Queued` hoặc `Running`.
- **`Failed`:** `errorMessage` ghi lý do bằng lời Thư ký hiểu được, ví dụ máy AI tắt.
- **`transcriptChangedAt`:** lần cuối lời thoại thay đổi (câu mới, câu được sửa, bỏ ra hay xoá, giọng được gán tên hay
  mất tên do người đó rút đồng ý Voice ID, câu chuyển sang giọng khác, bản ghi bị xoá), như `transcript_changed_at` của
  eCab; `null` khi chưa có lời thoại. Muộn hơn `generatedAt` thì FE báo dự thảo chưa có các chỗ sửa đó và mời Tạo lại.
  Câu bị xoá hẳn nên được tính theo dòng audit `speech_clip.deleted`; bản ghi bị xoá tính theo `recordings.deleted_at`.
- **`generatedAt`:** lúc AI đọc lời thoại để viết (lúc job bắt đầu chạy), không phải lúc viết xong. Lời thoại sửa trong lúc
  AI đang viết vì vậy muộn hơn `generatedAt`, và dự thảo mới ra vẫn báo là chưa có chỗ sửa đó.
- **`sources`:** khoảng giờ lời thoại của từng phần mục II, để Thư ký đối chiếu với tab Bản ghi.
- **Kết quả biểu quyết** trong `conclusions` được chép từ dữ liệu phiên biểu quyết, không qua AI.
- **Hạn của nhiệm vụ** (dòng `- <nhiệm vụ> — <người phụ trách> — <hạn>`) chỉ giữ khi mọi mốc thời gian trong hạn (thứ,
  ngày, giờ, "mai", "tuần", "tháng") có trong lời thoại, chương trình hoặc kết luận của chủ trì (`DeadlineGrounding`).
  Ngày 24/11/2026, dự thảo cuộc họp "Test thu hộ 20/11" ghi "trước thứ Tư" cho cả 5 nhiệm vụ dù không ai nói tới thứ Tư:
  model chép câu ví dụ trong prompt. Bỏ ví dụ đó thì model lại ghi "Quý I năm 2027", chép ví dụ cách viết số trong quy
  tắc chung, nên quý, năm và mọi con số trong hạn cũng phải có trong hồ sơ (năm của một ngày đầy đủ thì không cần).
  Hạn không có trong hồ sơ bị bỏ, nhiệm vụ và người phụ trách vẫn giữ.
- **Lỗi:**
  - `403` `MSG385` khi không phải Chủ toạ hay Thư ký.
  - `409` `MSG386` khi cuộc họp chưa kết thúc (kể cả đang diễn ra) hoặc đã huỷ, `409` `MSG481` khi chưa có câu nói nào, `409` `MSG387` khi AI đang viết (cả khi tạo lại,
    sửa hay duyệt: một bản sửa lúc đó sẽ bị dự thảo mới ghi đè mà không ai biết), `409` `MSG390` khi chưa có dự thảo nào
    viết xong.
  - `400` `MSG389` khi một mục trống hoặc quá dài, `500` `MSG392` khi lỗi đọc, `503` `MSG393` khi lỗi lưu, `503`
    `MSG394` khi server chưa cấu hình máy AI.

## Bản nháp biên bản — `/api/meetings/{id}/minutes`, `/api/minutes/{id}`

| Method | Đường dẫn | Kết quả |
|---|---|---|
| `GET` | `/api/meetings/{id}/minutes` | `200` `{ minutes, canManage, draftChangedAt, history, canSubmit, canApprove, canIssue }` |
| `POST` | `/api/meetings/{id}/minutes` | `201` `MSG395`. Body `{ rebuild: false }`; đã có bản nháp thì `409` `MSG399`, gửi `rebuild: true` để thay. Bản mới nhất là bản đính chính thì `rebuild: true` trả `409` `MSG456`. Cuộc họp chưa kết thúc: `409` `MSG398`. Bản dựng từ mẫu dài quá 300.000 ký tự: `400` `MSG402` kèm `errors.content`, không lưu gì (audit validation 22/12/2026: trước đó bản quá dài vẫn được lưu rồi không bao giờ lưu lại được) |
| `GET` | `/api/minutes/{minutesId}` | `200` cùng dạng `GET …/minutes`, `minutes` là đúng bản `minutesId`: để mở một bản trong `history` |
| `PUT` | `/api/minutes/{minutesId}` | `200` `MSG396`. Body `{ content, updatedAt }`; `content` là HTML, server lọc rồi lưu và trả lại bản đã lọc |
| `GET` | `/api/minutes/{minutesId}/export` | `200` file `Biên bản - <tên cuộc họp>.docx` |
| `GET` | `/api/minutes/{minutesId}/export?format=pdf` | `200` file `Biên bản - <tên cuộc họp>.pdf` (`application/pdf`) |

- **`minutes`:** `{ id, revisionNumber, status, content, createdAt, updatedAt, createdBy, builtFromDraftAt, supersedesId,
  submittedBy, submittedAt, approvedBy, approvedAt, issuedAt, returnedBy, returnedAt, rejectionReason }`, hoặc `null`.
  Chủ toạ, Thư ký nhận bản mới nhất, trạng thái nào cũng vậy. Người đọc khác nhận bản `Issued` mới nhất, hoặc `null` khi
  chưa có bản nào ban hành; với họ `submittedBy`, `submittedAt`, `returnedBy`, `returnedAt`, `rejectionReason` luôn là
  `null`. `status` là `Draft`, `WaitingApproval`, `Rejected` (bị trả lại), `Issued` hoặc `Superseded`.
- **`history`:** `[{ id, revisionNumber, status, issuedAt }]`, mới nhất trước. Server lọc: Chủ toạ, Thư ký nhận mọi bản,
  người đọc khác chỉ nhận dòng `Issued` và `Superseded`, nên không biết có bản đính chính đang soạn hay chờ duyệt.
  `GET /api/minutes/{id}` của một bản họ không được thấy trả `404`, không có mã.
- **`canSubmit`, `canApprove`:** người gọi đang là Thư ký (gửi duyệt) hay Chủ toạ (duyệt, trả lại) của cuộc họp, để màn
  hình hiện đúng nút. Người kiêm cả hai nhận cả hai `true`. Trạng thái biên bản và cuộc họp vẫn do server kiểm khi bấm.
- **`canIssue`:** người gọi là Chủ toạ, cuộc họp đã kết thúc và bản đang xem là bản mới nhất, còn `Draft` hoặc
  `Rejected`: màn hình hiện nút "Duyệt và ban hành" dù Thư ký chưa gửi duyệt, ai sửa sau cùng cũng vậy
  ([ADR-0106](../05-decisions/0106-chu-toa-ban-hanh-bien-ban-sau-hop.md)).
- **`updatedAt`:** chính là giá trị server trả về lần đọc trước. Nếu đã có người lưu sau lần đó, server trả `409`
  `MSG401`, không ghi đè.
- **Mục I–III:** lấy từ dự thảo hiện có, kể cả khi chưa duyệt. Biên bản nháp cũng chỉ Chủ toạ và Thư ký xem, nên không
  ai đọc được chữ AI chưa duyệt qua biên bản. Chưa có dự thảo (ví dụ máy AI tắt) thì mục II liệt kê chương trình, mục III
  ghi kết luận Chủ toạ đã ghi và kết quả biểu quyết, cùng ghi chú của Thư ký
  ([SCRUM-30](19-ghi-chu-cuoc-hop.md#ghi-chú-vào-bản-nháp-biên-bản-br-402)); còn lại để "……".
- **`draftChangedAt`:** lúc dự thảo được viết hoặc sửa lần cuối; `null` khi chưa có dự thảo, và với mọi người trừ Chủ toạ,
  Thư ký.
- **`builtFromDraftAt`:** `draftChangedAt` của dự thảo dùng lúc tạo (hoặc tạo lại) biên bản; `null` khi tạo lúc chưa có
  dự thảo. Hai giá trị khác nhau nghĩa là dự thảo đã đổi sau đó: màn hình báo và mời bấm *Tạo lại*. Lưu tay biên bản không
  đổi giá trị này. Chỉ Chủ toạ, Thư ký thấy.
- **`content`:** luôn là HTML đã lọc (xem [Định dạng `content`](#định-dạng-content)), kể cả biên bản lưu trước 05/11/2026
  dưới dạng văn bản có dấu: server đổi sang HTML khi đọc và khi tải về.
- **Tải PDF:** `?format=pdf`, server dựng PDF bằng QuestPDF từ cùng `content` (khổ A4, lề theo Nghị định 30, font Liberation
  Serif kèm trong ứng dụng). Không có `format` hoặc `format=docx` là file Word; giá trị khác trả `400` `MSG406`. Quyền,
  cuộc họp Mật và lỗi như file Word; cả hai không được cache.
- **Lỗi:**
  - `409` `MSG400` khi biên bản đã gửi duyệt hoặc ban hành. Bản bị trả lại (`Rejected`) vẫn sửa và tạo lại được.
  - `403` `MSG397` khi người đọc được bản đã ban hành gửi `POST …/minutes` hay `PUT`; bản nháp, chờ duyệt thì `404`.
    Tải về bản đã ban hành không bị chặn bằng mã này nữa.
  - `400` `MSG402` khi nội dung trống hoặc quá 300.000 ký tự (tính cả HTML gửi lên lẫn HTML sau khi lọc). Chỉ có đoạn
    trống, `<br>` hay đường kẻ cũng là trống; bảng có chữ thì không. `POST …/minutes` cũng trả mã này khi bản dựng từ mẫu
    quá 300.000 ký tự. FE kiểm độ dài trước khi lưu (nút Lưu bị khoá kèm lý do) và hiện `errors.content` của mã này.
    Thẻ lồng sâu quá 64 tầng cũng bị từ chối (trình soạn thảo không bao giờ lồng sâu như vậy); bảng tối đa 63 cột như Word,
    ô vượt quá bị bỏ khi xuất file. Trong PDF, bảng lồng quá 3 tầng in phần chữ của các ô nối tiếp nhau, không kẻ lưới.
  - `403` `MSG405` khi tải biên bản của cuộc họp Mật, `400` `MSG406` khi `format` không phải `docx` hay `pdf`.
  - `500` `MSG403` khi lỗi đọc, `503` `MSG404` khi lỗi lưu.

### Định dạng `content`

HTML soạn bằng TipTap, server giữ theo một danh sách cho phép cố định
([ADR-0055](../05-decisions/0055-bien-ban-luu-html-soan-nhu-word.md), `MinutesHtml.cs`). Trang web
(`MinutesPaper.tsx`), file Word (`MinutesDocx.cs`) và file PDF (`MinutesPdf.cs`) cùng đọc HTML này.

| Thẻ | Thuộc tính, `style` được giữ |
|---|---|
| `p`, `h1`, `h2`, `h3` | `text-align` (`left`, `center`, `right`, `justify`), `text-indent` (mm/pt, −50…50 mm), `margin-left` (mm/pt, 0…150 mm), `line-height` (số, 0,8…3), `margin-top`, `margin-bottom` (pt, 0…72) |
| `ul`, `ol` | `margin-left`; `ol` thêm `start` (1…9999) |
| `li` | `text-align`, `line-height` |
| `table` | `data-layout="frame"` (bảng không viền), `width`, `min-width` (px, 0…2000) |
| `colgroup`, `col` | `col`: `width`, `min-width` (px) |
| `thead`, `tbody`, `tr` | — |
| `th`, `td` | `colspan` (1…50), `rowspan` (1…200), `colwidth` (px 1…2000, cách nhau dấu phẩy), `text-align`, `vertical-align` (`top`, `middle`, `bottom`) |
| `hr` | `data-page-break="true"` là ngắt trang, không có là đường kẻ |
| `strong`, `em`, `u`, `s`, `sub`, `sup`, `br` | — |
| `span` | `font-size` (pt, 6…40), `color` (`#000000`, `#c00000`, `#ff0000`, `#ed7d31`, `#00b050`, `#0070c0`, `#002060`, `#7030a0`), `background-color` (`#ffff00`, `#00ff00`, `#00ffff`, `#ff00ff`, `#d9d9d9`) |

- `b`, `i`, `strike`/`del`, `ins`, `h4`–`h6` đổi thành `strong`, `em`, `s`, `u`, `h3`.
- `script`, `style`, `iframe`, `object`, `embed`, `template`, `noscript`, `svg`, `math`, `img`, `video`, `audio`, `canvas`,
  `form`, `button`, `textarea`, `select`, `link`, `meta`, `base`, `head`, `title` bị bỏ cùng nội dung; chú thích HTML bị bỏ.
- Thẻ khác bị gỡ, giữ chữ bên trong (`div`, `section`… còn ngắt đoạn). Thuộc tính khác (`on*`, `href`, `src`, `class`,
  `id`…) bị bỏ. Giá trị `style` sai hoặc ngoài khoảng chỉ bỏ thuộc tính đó; màu `rgb(r, g, b)` hay chữ hoa được đổi về
  `#rrggbb` chữ thường; `span` không còn `style` bị gỡ.
- Chữ hay thẻ trong dòng nằm trực tiếp ở gốc, trong `li`, `td`, `th` được bọc vào `<p>`.
- Đầu ra viết lại theo một kiểu: thuộc tính giữ thứ tự gửi lên, `style` dạng `prop: value; prop2: value2`, thẻ rỗng
  `<br>`, `<hr>`, `<col>`, chữ thoát `&amp;`, `&lt;`, `&gt;`, `&nbsp;`. Lọc lại bản đã lọc không đổi gì.

Mặc định khi in (Word, PDF; trang web khớp theo): Times New Roman 13 pt, giãn dòng 1,2, A4, lề 20/15/20/30 mm; `p` căn đều,
thụt dòng đầu 12,7 mm, cách dưới 3 pt; `h1` căn giữa, đậm, 14 pt, cách trên 12 pt; `h2`, `h3` đậm, thụt 12,7 mm (`h2` cách
trên 6 pt); `p` trong ô bảng hay danh sách sát trái, không thụt, không cách dưới; danh sách thụt treo 6 mm mỗi cấp; bảng
rộng hết khổ chữ (165 mm), cột chia theo tỉ lệ `colwidth`, viền 0,5 pt; `th` đậm, căn giữa.

Biên bản lưu trước 05/11/2026 là văn bản có dấu đầu dòng (`# `, `## `, `### `, `^ `, `~ `, `@@ trái | phải`,
`**đậm**`, `__nghiêng__`, theo ADR-0054). Server đổi chúng sang HTML trên khi đọc. Mẫu biên bản vẫn viết bằng các dấu đó
rồi đổi sang HTML lúc tạo.

"……" là chỗ Thư ký cần điền.

## Duyệt và ban hành — SCRUM-33

Theo [đặc tả sơ bộ](../notes/NOTE-dac-ta-so-bo-scrum-33.md): một người duyệt, duyệt là ban hành luôn, không tách bước ký.
Cuộc họp giữ `Ended` suốt luồng này. Không ký số: PO bỏ hẳn ngày 14/11/2026 (SCRUM-37 đóng), bảng chữ ký đã xoá ngày 15/11/2026.

| Method | Đường dẫn | Ai | Kết quả |
|---|---|---|---|
| `POST` | `/api/minutes/{minutesId}/submit` | Thư ký hiện tại | `200` `MSG424`. Body `{ updatedAt }`. `Draft` hoặc `Rejected` → `WaitingApproval`; Chủ toạ nhận thông báo `MinutesWaitingApproval` |
| `POST` | `/api/minutes/{minutesId}/approve` | Chủ toạ hiện tại | `200` `MSG427`. Body `{ updatedAt, confirmed: true }` — Chủ toạ đã tích "đã đọc và đồng ý ban hành"; thiếu hoặc `false` → `400` `MSG486`, kiểm tra sau bản cũ (`updatedAt`) (Lộc 30/11/2026). `WaitingApproval`, `Draft` hoặc `Rejected` → `Issued`: Chủ toạ ban hành bất cứ lúc nào sau khi họp kết thúc, Thư ký gửi duyệt hay chưa, ai sửa sau cùng cũng vậy ([ADR-0106](../05-decisions/0106-chu-toa-ban-hanh-bien-ban-sau-hop.md)); cuộc họp chưa kết thúc → `409` `MSG426`; bản `Issued` hoặc `Superseded` → `409` `MSG429`; bản nó đính chính → `Superseded`. Mọi người đọc được cuộc họp (trừ Chủ toạ vừa duyệt) nhận thông báo `MinutesIssued` |
| `POST` | `/api/minutes/{minutesId}/reject` | Chủ toạ hiện tại | `200` `MSG430`. Body `{ reason, updatedAt }`. `WaitingApproval` → `Rejected`; Thư ký nhận thông báo `MinutesReturned` |
| `POST` | `/api/minutes/{minutesId}/corrections` | Chủ toạ, Thư ký hiện tại | `201` `MSG432`. `minutesId` là bản `Issued` được chọn. Tạo bản `Draft` mới: nội dung của bản đó, `revisionNumber + 1`, `supersedesId` trỏ về bản đó. Không ai nhận thông báo tới khi bản mới ban hành |

Cả bốn trả cùng dạng với `POST …/minutes`: `{ code, message, minutes, canManage, draftChangedAt, history, canSubmit, canApprove, canIssue }`.

- **Thứ tự kiểm tra** theo sequence diagram: không đọc được cuộc họp, hoặc không phải Chủ toạ hay Thư ký → `404` không
  mã; người giữ vai còn lại → `403` (`MSG425` khi Chủ toạ gửi duyệt, `MSG428` khi Thư ký duyệt hay trả lại); rồi tới
  trạng thái, bản cũ (`updatedAt`) và lý do.
- **`updatedAt`:** như khi lưu. Gửi duyệt, duyệt, trả lại đều đặt lại `updatedAt`, nên người đang mở bản cũ nhận `409`
  `MSG401`. Đính chính không cần `updatedAt`: bản đã ban hành không bao giờ đổi.
- **Lý do trả lại:** server bỏ khoảng trắng hai đầu; trống hoặc quá 2.000 ký tự → `400` `MSG431`. Chỉ Chủ toạ, Thư ký
  đọc được lý do (`rejectionReason`).
- **Đồng thời:** mỗi thao tác khoá dòng cuộc họp và dòng biên bản, nên hai người bấm cùng lúc thì lần lượt; một lần lưu
  chen giữa lúc gửi duyệt thấy biên bản đã khoá. Trạng thái và thông báo lưu cùng một lần: lưu lỗi (`503` `MSG404`) thì
  không đổi gì và không ai nhận thông báo.
- **Thông báo** trỏ tới cuộc họp (`targetType: "Meeting"`), như các thông báo cuộc họp khác. Chỉ trong ứng dụng, không
  gửi email.
- **Lỗi:**
  - `403` `MSG425` khi Chủ toạ gửi duyệt; `409` `MSG426` khi cuộc họp chưa kết thúc (gửi duyệt hoặc duyệt); `409` `MSG400` khi bản đã gửi
    duyệt hoặc đã ban hành.
  - `403` `MSG428` khi Thư ký duyệt hay trả lại; `409` `MSG429` khi trả lại bản không chờ duyệt, hoặc duyệt bản đã ban
    hành hay đã bị thay; `400` `MSG431` khi lý do sai.
  - `403` `MSG397` khi người đọc được bản đã ban hành xin đính chính; `409` `MSG433` khi bản được chọn không phải bản
    `Issued` (kể cả bản `Superseded`); `409` `MSG434` khi bản đó đã có bản đính chính chưa ban hành.
  - `409` `MSG401` khi `updatedAt` cũ, `503` `MSG404` khi lỗi lưu.

### Realtime

Mỗi thay đổi thành công của dự thảo (xin viết, AI bắt đầu, viết xong hoặc lỗi, sửa, duyệt) và của biên bản (tạo, lưu,
gửi duyệt, duyệt, trả lại, đính chính) phát `minutesChanged` `{ eventId, meetingId, occurredAt }` trên `/hubs/meetings`
cho mọi người đang đọc được cuộc họp đã join. Tab Biên bản đọc lại `GET …/summary` và `GET …/minutes`; event không mang
nội dung. Chi tiết: [25](25-tu-cap-nhat-khi-nguoi-khac-thay-doi.md).

## Cấu hình máy AI

| Khoá | Ví dụ | Ghi chú |
|---|---|---|
| `Ai:BaseUrl` | `http://localhost:11434/v1` | Server có API chuẩn OpenAI: Ollama, llama.cpp `llama-server`, LM Studio, vLLM. Để trống là tắt |
| `Ai:Model` | `qwen2.5:7b-instruct` | Tên model trên server đó |
| `Ai:ApiKey` | | Tuỳ chọn, gửi kèm dạng `Bearer` |
| `Ai:TimeoutMinutes` | `15` | Thời gian chờ tối đa cho một lần gọi |
| `Ai:MaxTokens` | `2048` | Độ dài tối đa của mỗi câu trả lời |
| `Ai:BackupBaseUrl` | | Tuỳ chọn: máy thứ hai chạy cùng model, dùng khi máy chính không nhận kết nối ([ADR-0063](../05-decisions/0063-may-ai-du-phong.md)) |
| `Ai:ConnectTimeoutSeconds` | `10` | Chờ máy nhận kết nối bao lâu trước khi chuyển sang máy dự phòng |

Trên server test, đặt bằng biến môi trường `Ai__BaseUrl`, `Ai__BackupBaseUrl`, `Ai__Model`. Mọi cuộc họp, mọi mức mật,
đều dùng máy AI của nhóm; không có màn hình nào đổi máy viết dự thảo
([ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md), [18-may-ai.md](18-may-ai.md)).

Bộ đo chất lượng trên 8 cuộc họp mẫu: [`tests/ai/`](../../tests/ai/README.md).

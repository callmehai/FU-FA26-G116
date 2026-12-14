# Đồng bộ báo cáo

> **CẤM sửa tay các `Report-*.md` trong thư mục này** (và các bản trích
> `docs/01-requirements/05-use-case-specifications.md`, `06-business-rules.md`). Đó là snapshot
> sinh từ script — lần sync sau sẽ ghi đè. **Nguồn duy nhất để sửa nội dung report** là DOCX trong
> [`source/`](source/README.md). Quy trình đúng: sửa DOCX →
> `python scripts/sync_reports.py --source docs/08-reports/source/<tên>.docx --report <số>` →
> rà `git diff`. Chỉ đẩy Drive khi được yêu cầu (`push_reports.py`). Không tải Drive về để làm
> nguồn.

File này là chỉ dẫn duy nhất cho `docs/08-reports/`. Áp dụng cho mọi DOCX trong `source/` và
Markdown snapshot của Report 1–7.

## Phạm vi trước khi sửa

- Trước khi ghi, nêu rõ đường dẫn tuyệt đối của DOCX đích, report/UC/table hoặc trang cần sửa, và
  các đầu ra liên quan (Markdown, Drive). Nếu người dùng đã chỉ rõ chính xác, nhắc lại phạm vi rồi
  tiếp tục. Nếu có nhiều bản có thể là nguồn chuẩn hoặc vị trí còn mơ hồ, hỏi và chờ xác nhận.
- Kiểm tra `git status` và diff hiện tại trước khi sửa. Giữ nguyên thay đổi có sẵn của người dùng.
  Không khôi phục, thay thế hoặc đồng bộ từ Drive khi chưa được yêu cầu.
- Chỉ sửa vùng đã xác nhận. Không tiện tay chuẩn hóa nội dung, style, bảng, ảnh hoặc các UC khác.

## Nguồn và snapshot

- DOCX trong `source/` là bản local chuẩn để đồng bộ Report 1–7 ra Markdown.
- Không sửa thẳng Markdown snapshot của Report 1–7. Sửa DOCX local, rồi sinh Markdown bằng
  `scripts/sync_reports.py`. Không tải DOCX từ Drive để tạo hoặc cập nhật Markdown. Script hiện xuất
  Report 1, 2, 3 và 6; Report 4, 5, 7 dùng cùng quy tắc, không viết snapshot bằng tay khi script chưa
  xuất report đó.
- Khi được yêu cầu đưa report lên Drive, dùng DOCX local tương ứng để **thay nội dung file Drive
  hiện có tại chỗ**. Không tạo bản sao, không xóa/tạo lại file và không đổi tên hoặc di chuyển file.
  Giữ nguyên Drive file ID và link.
- Chỉ thay file đúng theo bảng link chuẩn bên dưới. Trước khi ghi, xác nhận tên file và ID từ Drive
  khớp với bảng. Sau khi ghi, kiểm tra cùng ID/link vẫn mở được và kích thước/thời gian cập nhật
  phản ánh bản mới.
- Bản PDF để nộp nằm ở [`pdf/`](pdf/README.md), xuất từ DOCX; sửa DOCX thì xuất lại PDF.
- Việc thay DOCX trên Drive không cập nhật Markdown. Việc tạo Markdown không đọc hay ghi Drive.
- Chiều dữ liệu là **một chiều: repo → Drive**. `docs/08-reports/source/*.docx` là nguồn duy nhất;
  Markdown là snapshot sinh từ đó; Drive là bản phát hành, chỉ được ghi từ đó. Không có bước nào đọc
  ngược từ Drive về `source/` — `sync_reports.py --download` sẽ từ chối chạy nếu thiếu
  `--allow-drive-import`, vì nó ghi đè bản local.

## Quy trình một lần sửa

1. Sửa DOCX trong `source/`. Không sửa tay Markdown snapshot.
2. **Kiểm tra DOCX mở được, đúng font và đúng cấu trúc:** `python scripts/check_docx.py docs/08-reports/source/<tên>.docx`
   (xem [Kiểm tra DOCX mở được trong Word](#kiểm-tra-docx-mở-được-trong-word)). Với Report 3 chạy
   thêm `--fix-fonts` để đưa mọi font về Times New Roman. Phải ra `OK` trước khi sang bước sau.
3. Sinh lại snapshot:
   `python scripts/sync_reports.py --source docs/08-reports/source/<tên>.docx --report <số>`
4. Rà `git diff -- docs/08-reports`, chắc diff chỉ nằm trong vùng vừa sửa.
5. **Khi được yêu cầu phát hành** (không tự động, không bắt buộc mỗi lần sửa):
   - `python scripts/push_reports.py <số> --check` — xem Drive đang lệch bao nhiêu;
   - `python scripts/push_reports.py <số>` — dry run, in ra file đích;
   - `python scripts/push_reports.py <số> --confirm` — ghi đè nội dung, giữ nguyên ID/link;
   - `python scripts/push_reports.py <số> --check` — phải ra `UP TO DATE`.
   `<số>` nhận `1`–`4`, `5.0`–`5.5`, `5.2.2`, `6`, `7`, `ai-workflow`, `weekly`; `tests` cho cả bộ Report 5; `minutes` cho cả thư
   mục biên bản họp; `all` cho mọi đích. Biên bản họp là file mới mỗi buổi nên `minutes` tạo file còn
   thiếu thay vì thay nội dung file cũ; `minutes --confirm --full` thay luôn file có chữ giống hệt
   (dùng khi chỉ đổi định dạng, vì `--check` chỉ so chữ).
6. Push cần credential Drive trong môi trường, scope `https://www.googleapis.com/auth/drive`:
   - **Refresh token — làm một lần, khuyến nghị.** Tạo OAuth client loại *Desktop app* trong Google
     Cloud project có bật Drive API, đặt `GOOGLE_DRIVE_CLIENT_ID` và `GOOGLE_DRIVE_CLIENT_SECRET`,
     rồi chạy `python scripts/google_drive_token.py`. Script mở trình duyệt, in refresh token kèm
     email tài khoản Drive sẽ dùng. Đặt token đó vào `GOOGLE_DRIVE_REFRESH_TOKEN`; mỗi lần push,
     script tự đổi sang access token mới (xem `scripts/drive_auth.py`).
   - **Access token — một lần chạy.** Dán token sống khoảng một giờ vào `GOOGLE_DRIVE_ACCESS_TOKEN`.
   - **Kiểm tra:** `python scripts/google_drive_token.py --check` phải in ra đúng email tài khoản có
     quyền ghi thư mục `Docs`. Lỗi `401` là token sai/hết hạn, `403` là thiếu scope hoặc tài khoản
     không có quyền ghi.
   - Không commit token, không đặt vào `appsettings.json`. Không dùng `drive.file` vì các file đích có
     từ trước.
   - OAuth consent screen để **Testing** thì refresh token hết hạn sau 7 ngày; muốn giữ lâu thì publish
     app (app chưa verify sẽ hiện cảnh báo và giới hạn 100 user — đủ cho nhu cầu nội bộ).


## Viết dòng Change Log

Bảng Change Log của mỗi report trả lời "đợt này làm gì, vì quyết định nào" — không phải git log.
Chi tiết UC/BR/MSG nào đổi đã có trong bản trích và `uc-map.html`, không kể lại trong log.

- **Một ticket (hoặc một PR không ticket) = một dòng**, ghi khi merge vào `main`, không ghi theo từng vòng review.
  Cùng ngày, cùng tác giả, cùng chủ đề thì gộp thành một dòng.
- **Mẫu:** `[Ticket/PR] Việc làm — kết quả. (nguồn: note/ADR/PO ngày)`. Ví dụ:
  `SCRUM-152 (note 44, ADR-0060): the Secretary collects Voice ID samples for attendees (new UC-86a–d, BR-448–454, MSG473–477); one consent covers both sample sets.`
- **Dưới ~250 ký tự một dòng**, một câu chuyện duy nhất: quyết định gì, đổi gì ở mức tính năng, kết quả.
  Không liệt kê từng bước AF/EX, từng số UC con, tên endpoint hay tên quyền nội bộ.
- **Tiếng Anh**, thống nhất với ngôn ngữ report. Không lẫn câu tiếng Việt trong dòng tiếng Anh.
- Phạm vi ID (UC/BR/MSG) chỉ ghi dạng khoảng (`BR-448–454`), giữ số hiệu để tra cứu, không diễn giải từng số.
- Không sửa dòng lịch sử cũ để "viết lại cho hay" — dòng đã ghi là chứng cứ thời điểm. Chỉ gộp/sửa khi cả bảng đang được refactor có chủ đích như đợt 15/11/2026 (64 → 56 dòng, Report 3) đợt 26/11/2026 (76 → 10 dòng theo giai đoạn, Report 3, theo review của KhanhPG) và đợt 28/11/2026 (15 → 10 dòng, Report 1, mô tả ngắn như Report 4).

## Style UC Specification

- Với UC trong Report 3, dùng UC-23a thuộc FE-05 làm mẫu: giữ bố cục bảng hiện tại; các nhãn
  trường/mục và tiêu đề AF/EX theo đúng cách in đậm của mẫu; nội dung flow giữ regular. Chỉ dùng
  italic khi mẫu UC tương ứng có dùng; không tự thêm nhấn mạnh.
- Report 3 dùng Times New Roman xuyên suốt tài liệu. Khi chỉ sửa một UC, giữ nguyên các định dạng
  khác; chỉ chuẩn hóa font toàn file khi yêu cầu phạm vi toàn file.
- Alternative Flow có nội dung thì đặc tả các bước như mẫu; không có Alternative Flow thì ghi `N/A`.
  Exception Flow phải mô tả điều kiện phát sinh, kết quả dữ liệu/trạng thái, phản hồi hệ thống và
  cách kết thúc hoặc tiếp tục use case.
- Chi tiết mẫu (chốt 24/11/2026, [note 61](../notes/ban-giao-ba-final-review/61-dong-bo-style-uc-spec-report3.md)):
  - 8 nhãn theo thứ tự Primary Actors, Secondary Actors, Description, Preconditions, Postconditions,
    Normal Flow, Alternative Flows, Exception Flows; nhãn in đậm.
  - Mỗi ô nội dung là một đoạn, các dòng cách nhau bằng ngắt dòng; không italic.
  - PRE/POST mở đầu `● PRE-n:` / `● POST-n:`. Normal Flow mở đầu bằng dòng tên luồng (chữ thường)
    rồi các bước `1.`, `2.`…
  - Mẫu là bảng UC-23a lúc viết quy tắc (commit `1e3db559`, 15/10/2026); UC-23a trong DOCX sau đó đã
    bị đổi định dạng, không lấy làm mẫu.
  - Tiêu đề `AF-n – Tên` / `EX-n – Tên` (gạch ngang dài, không dùng `:`, tên viết như câu) in đậm;
    **các bước bên dưới chữ thường**.
  - Bước cuối mỗi AF/EX là một trong hai câu: "The use case ends." hoặc "The flow resumes at Step N
    of the Normal Flow." (hoặc "of AF-n"). Trích luồng chính bằng "Normal Flow", không "Main Flow".
  - MSG lần đầu trong luồng ghi `MSGnn – "Nội dung."`, các lần sau ghi `MSGnn`.
- Với report khác Report 3, giữ style sẵn có của report đó. Không áp style UC-23a hoặc Times New
  Roman sang tài liệu khác nếu chưa được yêu cầu.

## Kiểm tra DOCX mở được trong Word

Sau **mọi** lần sửa hoặc merge một DOCX trong `source/`, chạy trước khi báo xong, trước khi commit
và trước khi đẩy Drive:

```powershell
python scripts/check_docx.py                                               # mọi DOCX trong source/
python scripts/check_docx.py docs/08-reports/source/<tên>.docx             # một file
```

Lệnh in `OK` hoặc `FAIL` kèm lý do cho từng file: dòng bắt đầu bằng `-` là **lỗi** (lệnh trả mã thoát 1),
dòng bắt đầu bằng `!` là **cảnh báo** (chỉ in ra, không làm lệnh fail). Năm nhóm kiểm tra:

1. **Mở được trong Word:** zip hỏng, XML sai cú pháp, `mc:Ignorable` nêu prefix mà thẻ gốc không khai báo,
   prefix dùng mà không khai báo, bookmark hoặc `wp:docPr` trùng id, `w14:paraId` vượt `0x7FFFFFFF`,
   relationship trỏ tới mục không có, và **chữ nằm ngoài `w:r`** (Word bỏ qua, mắt người đọc không thấy).
2. **Style và dàn bài:** mọi `pStyle` dùng trong `document.xml` phải có trong `styles.xml` (và `styleId`
   không trùng); heading không được rỗng; heading không nhảy cấp (Heading1 → Heading3 là lỗi).
3. **Bảng:** mọi dòng cùng số cột với `w:tblGrid` (tính cả `gridSpan`, nên bảng gộp ô vẫn đúng), và dòng
   đầu (header) không có ô trống. Đây là lỗi hay gặp khi chèn dòng bằng script.
4. **Report 3 — hình dạng của một đặc tả:** heading `UC-xx` duy nhất, đúng dạng `UC-nn`/`UC-nna`; UC cha
   (UC-06) phải có UC con nếu có `UC-06a`…; UC không phải placeholder phải đủ 8 dòng chuẩn (Primary
   Actors, Secondary Actors, Description, Preconditions, Postconditions, Normal Flow, Alternative Flows,
   Exception Flows); `PRE-n`, `POST-n`, `AF-n`, `EX-n` và các bước Normal Flow đánh số `1..n` liên tục;
   bảng Business Rules đúng một dòng cho mỗi `BR-nnn` (`BR-001`…, ADR-0079), tăng dần, đúng 2 cột `ID | Rule`
   và có luật; bảng
   System Messages mỗi cặp (mã, ngữ cảnh) một dòng và **một mã chỉ một nội dung** (MSG01 là ngoại lệ có
   chủ đích: dùng chung cho `/login` và `/refresh` theo danh mục mã); mọi `BR-n`/`MSG-n`/`UC-n` mà một UC
   nhắc tới phải có dòng/heading tương ứng — câu ghi "Retired …" thì bỏ qua.
5. **Cảnh báo (không fail):** còn `TODO`/`TBD`/`FIXME`, đoạn có dấu cách thừa ở đầu/cuối, ảnh thiếu
   alt text (`wp:docPr descr`).

- **Font của Report 3 phải là Times New Roman.** Với Report 3, lệnh trên còn báo `FAIL` khi có run
  hoặc style dùng font khác (dán từ web hoặc email, style của Word, `asciiTheme`). Sửa bằng
  `python scripts/check_docx.py --fix-fonts`, lệnh đưa font về Times New Roman rồi kiểm tra lại.
  Ký hiệu công thức và bullet (`Cambria Math`, `Symbol`, `Wingdings`) được giữ nguyên. Các report
  khác giữ font riêng, script không đụng tới. Lưu lại bằng Word có thể bỏ các font nhúng lẻ
  (Cardo, Georgia…); không sao vì Times New Roman có sẵn trên máy.
- **Lỗi hay gặp nhất: merge hoặc script ghi lại `word/document.xml`.** Công cụ ghi lại làm rơi các
  `xmlns:*` trên thẻ gốc `<w:document>` trong khi `mc:Ignorable` vẫn nêu `w15 w16se w16cid …`; Word
  coi cả file là hỏng. Cách sửa: chép nguyên thẻ gốc từ một bản DOCX còn tốt (bản trước merge), giữ
  nguyên thân tài liệu. Đừng chỉ chạy `testzip` hay mở bằng `python-docx` rồi kết luận file tốt:
  cả hai đều không bắt được lỗi này.
- **Sau khi merge DOCX (git merge hoặc xử lý conflict nhị phân), kiểm tra lại dù không sửa gì.**
  Git không gộp được DOCX; người merge thường chọn một bản rồi dán phần còn lại bằng script, đúng
  chỗ dễ sinh lỗi trên.
- Trên máy có Word, mở file thật một lần cho chắc. Kiểm tra bằng script là điều kiện cần, không thay
  được việc nhìn trang.
- Lỗi mà `check_docx.py` không có trong danh sách thì mở bằng Word, ghi nguyên nhân vào đây và thêm
  vào script trong cùng commit.

## Bảo toàn DOCX

- Trước khi sửa, lập mốc kiểm tra cho nội dung ngoài phạm vi và cấu trúc file: văn bản, số lượng
  bảng/đoạn, section, header/footer, hình/shape, media và relationship. Tạo bản sao tạm ngoài thư
  mục report để có thể đối chiếu hoặc khôi phục.
- Dùng cách chỉnh sửa giữ nguyên các phần DOCX không liên quan. Không lưu lại toàn bộ DOCX bằng thư
  viện chưa kiểm chứng khả năng giữ ảnh, shape, header/footer, field, comment và các thành phần
  OOXML khác.
- Sau khi sửa, so sánh nội dung ngoài phạm vi với mốc ban đầu. Xác minh cấu trúc, relationship và
  media không đổi trừ phần được yêu cầu. Kiểm tra DOCX mở được và các ảnh vẫn hiện diện. Nếu phát
  hiện mất hoặc thay đổi ngoài dự kiến, khôi phục từ bản tạm, chọn cách sửa khác và kiểm tra lại
  trước khi báo hoàn tất.

## Đồng bộ Markdown từ DOCX local

Đồng bộ các DOCX có sẵn trong `source/`:

```powershell
python scripts/sync_reports.py --source docs/08-reports/source
git diff -- docs/08-reports
```

Chỉ đồng bộ Report 3:

```powershell
python scripts/sync_reports.py --source docs/08-reports/source/Report_3_Software_Requirement_Specification.docx --report 3
git diff -- docs/08-reports docs/01-requirements docs/uc-map.html
```

Khi đồng bộ Report 3, script kích hoạt **quy trình 1 lệnh hoàn chỉnh (Pipeline)**:
1. Chuyển đổi DOCX sang `Report-3_Software_Requirement_Specification.md`.
2. Tự động gọi `sync_requirement_extracts.py` cập nhật nguyên văn `05-use-case-specifications.md` và `06-business-rules.md`.
3. Tự động gọi `trace_br.py --html` sinh bản đồ tương tác `docs/uc-map.html`.
4. Tự động đối chiếu (audit) chéo số lượng Use Case với `00-master-use-case-inventory.md` và danh mục `00-danh-muc-ma-thong-bao.md`, in cảnh báo ngay nếu có mã bị lệch pha.

Script nhận tên `Report-1.docx` và `Report_1_Project_Introduction.docx` (cùng kiểu với các report
khác), chỉ đọc file DOCX trực tiếp trong thư mục nguồn, và báo lỗi nếu có nhiều file cùng số report.
Có thể dùng `--output-dir <thư-mục>` để xem thử Markdown ở nơi khác. Script chuyển đổi văn bản, tiêu
đề, danh sách và bảng; ảnh, định dạng ký tự và bố cục trang không được thể hiện đầy đủ trong
Markdown. Mỗi report được giữ trong một snapshot Markdown. `--report` hiện nhận 1, 2, 3 hoặc 6. Report 6
không có link Drive trong script nên `--download` và việc tự tải report còn thiếu luôn bỏ qua nó:
nguồn duy nhất là `source/Report_6_Software_User_Guides.docx`.

Sync Report 6 (snapshot `Report-6_Software_User_Guides.md`, ảnh chỉ còn caption "Figure n: …"):

```powershell
python scripts/sync_reports.py --source "docs/08-reports/source/Report_6_Software_User_Guides.docx" --report 6
```

Cập nhật snapshot chỉ bằng script với đúng DOCX và số report. Không vá snapshot bằng tay, kể cả khi
diff của script lớn hơn vùng vừa sửa trong DOCX. Rà diff để chắc chỉ report được yêu cầu thay đổi.

## Link Drive chuẩn Report 1–7

Các link dưới đây là đích cố định. Khi cập nhật report trên Drive, thay nội dung đúng file ở link
tương ứng, giữ nguyên file ID và URL. Từ 15/12/2026 mỗi lần đẩy cũng đổi tên file trên Drive theo tên local.

| Report | Tên file trên Drive | Link Drive |
|---|---|---|
| 1 | `Report_1_Project_Introduction.docx` | [Report 1 – Project Introduction](https://docs.google.com/document/d/15ncrJ-7eInb0vLIOXmRfZsugiPkunGW6/edit) |
| 2 | `Report_2_Project_Management_Plan.docx` | [Report 2 – Project Management Plan](https://docs.google.com/document/d/1oyefDV6vVOBY0qtO4sCQVMcoj3tDHKqo/edit) |
| 3 | `Report_3_Software_Requirement_Specification.docx` | [Report 3 – Software Requirement Specification](https://docs.google.com/document/d/1JNNCwt0Yc_KLS9dPB6wtP8HW6x7D1fWl/edit) |
| 4 | `Report_4_Software_Design_Specification.docx` | [Report 4 – Software Design Specification](https://docs.google.com/document/d/1vPEW9IKH_5GZmkLOz9lkYRZdKHp-cKzd/edit) |
| 5 | `Report5_0_Test_Documentation.docx` | [Report 5.0 – Test Documentation](https://docs.google.com/document/d/1hokAKFTmcJAmdnrJuKBfN4Z1zptNJSIy/edit) |
| 6 | `Report_6_Software_User_Guides.docx` | [Report 6 – Software User Guides](https://docs.google.com/document/d/1d_z9XEz_rOqqop6W0Et_Q0kywj492EHG/edit) |
| 7 | `Report_7_Final_Project_Document.docx` | [Report 7 – Final Project Document](https://docs.google.com/document/d/1jXB0xKyxTkIQ7X_qodNX7H0MWYnGo8Fi/edit) |

Report 5 còn có các workbook kiểm thử riêng; chúng không phải file đích của DOCX Report 5.0. Bản nguồn
nằm ở `test-reports/`; `push_reports.py tests` đẩy cả bộ. Số báo cáo local khớp Drive (Acceptance là 5.5 từ
24/11/2026, trước đó local đặt tên 5.4, trùng với 5.4 NFRs):

| Report | Tên file trên Drive | Link Drive |
|---|---|---|
| 5.1 (`.xlsx` từ 01/11/2026) | `Report5_1_Unit_Test.xlsx` | [Report 5.1 – Unit Test](https://docs.google.com/spreadsheets/d/12TjU1izNI0KtQ9EfbgLCdYm-IrDnLP58/edit) |
| 5.2 | `Report5_2_Integration_Test.xlsx` | [Report 5.2 – Integration Test](https://docs.google.com/spreadsheets/d/1a9L8H_WE1PvDpXkqj8zpM9hv7plsShqV/edit) |
| 5.2.2 | `Report5_2_2_Integration_Test_API_Test.xlsx` | [Report 5.2.2 – Integration Test API Test](https://docs.google.com/spreadsheets/d/1YeXh-m2Rm56k6zfzVKBzycWCpOFodxD9/edit) |
| 5.3 | `Report5_3_System_Test_FRs.xlsx` | [Report 5.3 – System Test FRs](https://docs.google.com/spreadsheets/d/1a8pRvfEquTioVXf6XRXf0iiBukVWEXzQ/edit) |
| 5.4 | `Report5_4_System_Test_NFRs.xlsx` | [Report 5.4 – System Test NFRs](https://docs.google.com/spreadsheets/d/1Y_i_wnKfyc1qUXSjnaJFwvavjtFvsOyj/edit) |
| 5.5 | `Report5_5_Acceptance_Test.xlsx` | [Report 5.5 – Acceptance Test Scripts](https://docs.google.com/spreadsheets/d/1cbHwanGSqSqumHlFE-UR_HLSWwSKf1cq/edit) |

Weekly report ([Project_Weekly_Report_G116.xlsx](https://docs.google.com/spreadsheets/d/190iEs5GZ8hkEwKEyl2UgInxd-TSBtZf1/edit))
đẩy bằng `push_reports.py weekly`. Bản PDF trong [`pdf/`](pdf/README.md) nằm ở thư mục con `PDF` cùng chỗ, đẩy bằng
`python scripts/push_diagrams.py report-pdf --confirm`.

Biên bản họp không có ID cố định vì mỗi buổi là một file mới. Chúng nằm trong thư mục
[Meeting_Minutes](https://drive.google.com/drive/folders/14ir6QuR6UWga57nkrSayzSQZSNcRVhce) và được
khớp theo tên file; `push_reports.py minutes` tạo file còn thiếu, thay file đã lệch nội dung, và để
nguyên file chỉ có trên Drive.

Biên bản họp 21/10 (Week7) dùng lại file Drive từng tên `…22-10-2026_Week7.docx`: file được đổi tên tại
chỗ (`MINUTES_RENAMED` trong script) thay vì tạo bản thứ hai.

Thư mục Drive chứa các report: [SEP490-G116 › Docs](https://drive.google.com/drive/folders/19wdKDAYViFGn4nlrmCnyNJkDQ0IOw-Z7?usp=drive_link).

**Trạng thái phát hành (25/10/2026):** Drive đã được đẩy lên đúng bản local — Report 1 và Report 2
(Change Log 13/10), Report 3 (Change Log 24/10), Report 5.0 và 5.2 (bản 24/10), cùng 10 biên bản họp
(thêm bốn buổi 13/10, 14/10, 16/10 và 22/10). `python scripts/push_reports.py all --check` trả
`UP TO DATE` cho tất cả; file ID và link không đổi. Report 4 vốn đã khớp nên không cần ghi lại. Từ nay
chiều làm việc là repo → Drive.

**Cập nhật 01/11/2026:** đã đẩy đủ 12 biên bản họp (đồng bộ Times New Roman, thêm 19/10 và 28/10) và
cả bộ Report 5 (5.0, 5.1, 5.2, 5.2.2, 5.3, 5.5); `tests --check` và `minutes --check` đều `UP TO DATE`.

**Report 4 (28/10/2026):** điền mục II. Detailed Code Design bằng class diagram
([07-classdiagram/](../07-classdiagram/README.md)) và sequence diagram từng UC
([06-sequencediagram/](../06-sequencediagram/README.md), ảnh `.png` trong thư mục từng feature) của FE-01 → FE-07,
FE-11 và FE-13: 8 class diagram, 68 sequence diagram; thêm một dòng Change Log (HuyNT) và cập nhật mục lục. Cùng ngày
điền mục I.2 Package Diagram bằng bốn trang của [15-package-diagram/](../15-package-diagram/README.md) (tổng quan,
back-end, domain, front-end), mỗi trang kèm bảng mô tả package; quy ước đặt tên ghi ở đầu mục; thêm một dòng Change
Log. Cũng ngày đó điền mục I.1 Software Architecture bằng sơ đồ kiến trúc của
[16-architecture-diagram/](../16-architecture-diagram/README.md) (thay ảnh mẫu), hai đoạn giới thiệu và bảng mô tả 24
thành phần theo bốn tầng; thêm một dòng Change Log; cập nhật số trang mục lục. Mục I.3, III, IV vẫn là nội dung mẫu.

**Ngoại lệ Drive → repo (28/10/2026, người dùng đồng ý):** bản trên Drive có một đợt sửa không có trong repo — gom
sequence diagram mỗi feature dưới heading "Sequence Diagram", đổi cả tài liệu sang Times New Roman, thêm "a. Token
Design" và "b. CORS Configuration" ở mục III.1.1, một dòng Change Log "M". Để không mất đợt sửa đó, bản Drive được lấy
làm gốc, áp mục I.1 lên, rồi đưa vào `source/` và đẩy lại bằng `push_reports.py 4 --confirm`; `--check` trả
`UP TO DATE`, file ID và link không đổi. Từ đây lại theo chiều repo → Drive.

**Report 4 (29/10/2026, review PR #182):** sửa phần trình bày. Sơ đồ rộng (I.1, bốn trang I.2, class diagram FE-02 →
FE-06 và FE-13) nằm trên trang ngang riêng, có footer thứ hai (`footer2.xml`) rộng theo trang ngang; FE-01 ở chung
trang với tiêu đề mục II, FE-07 (ảnh dọc) và FE-11 (chưa có class diagram, thêm một câu ghi chú) mở trang mới bằng
`pageBreakBefore`, mục II và III cũng vậy. Ảnh UC-33b (4747×11044) cắt làm hai ở dải trống giữa hai message (hàng
5498) để mỗi nửa rộng bằng khổ chữ — ảnh nguồn trong `06-sequencediagram` giữ nguyên. Footer dùng field `NUMPAGES`
thay số "10" gõ cứng. Ảnh I.1 thay bằng bản sửa của sơ đồ kiến trúc; bảng I.1 đổi "22" thành "18 endpoint groups",
thêm việc dọn file mồ côi vào dòng Background Workers; dòng Workers của bảng back-end ở I.2 thêm EmailDeliveryWorker
và OrphanFilePurgeWorker. Số trang mục lục lấy từ Word sau khi dàn trang (118 mục khớp bản PDF). Thêm một dòng Change
Log (LocHD). Trước khi đẩy, md5 của file Drive trùng bản đẩy lần trước (không ai sửa trên Drive); đã đẩy bằng
`push_reports.py 4 --confirm`, `--check` trả `UP TO DATE`, file ID và link không đổi.

**Report 6 (21/11/2026):** tạo nguồn `source/Report_6_Software_User_Guides.docx` lần đầu. Template lấy từ bản sao
template trống trên Drive mà người dùng đưa (cùng nội dung với file chuẩn ở bảng trên, file chuẩn khi đó vẫn trống) —
ngoại lệ Drive → repo có đồng ý, chỉ để lấy template; từ đây theo chiều repo → Drive. Giữ bìa, mục lục, Change Log,
style và footer của template; footer dùng field `NUMPAGES` thay số "6" gõ cứng. Nội dung: mục I (Deliverable Package,
System Requirements, cài đặt máy dev và server theo [deploy/README.md](../../deploy/README.md)) và mục II User Manual
theo vai trò (Getting Started, Quản trị viên, Thư ký, Chủ toạ, Thành viên, Khách, tính năng chung), viết tiếng Anh như
Report 1–4, nhãn giao diện giữ tiếng Việt. 77 ảnh chụp màn hình (không tính logo của template) từ server `app` bằng tài khoản demo (khung 1280×720); dữ liệu
mẫu tạo thêm trên server: hai cuộc họp "Họp giao ban công tác tháng 11/2026" và "Họp triển khai kế hoạch chuyển đổi số
quý IV", thư mục "Tài liệu giao ban 2026" của `thuky@`. Đã làm mờ: cột IP và tên + email người thật trong mọi ảnh chụp
trên nền nhật ký hệ thống, email Gmail cá nhân trong hộp thoại chia sẻ lịch. Ảnh tab
Bản ghi: cuộc họp trực tiếp mẫu "Họp đánh giá kết quả kinh doanh 10 tháng năm 2026" (09:00 thứ Tư 25/11), tải lên một
đoạn 47 giây ghép từ 4 câu giọng tổng hợp do script tạo dữ liệu demo sinh ra (tệp trên máy tác giả, không có trong repo; kịch bản bịa, không có giọng người thật) rồi
để máy chuyển chữ gỡ băng. Phần biên bản và kết quả biểu quyết dùng cuộc họp `[E2E] Họp trực tuyến kiểm thử phòng họp 20/11` có
sẵn; các màn của Khách và đường thu giọng hộ ngoài cuộc họp chỉ mô tả bằng chữ. Cùng ngày sửa theo review PR #458:
quy tắc họp Mật (chỉ chặn tải về, AI chạy máy nội bộ — ADR-0057), quyền Soạn biên bản chưa được kiểm ở endpoint nào,
kết luận biểu quyết do Chủ toạ ghi, phải đọc tài liệu trước khi bỏ phiếu, biểu quyết nháp bị xoá khi kết thúc họp, tự huỷ
/ tự kết thúc sau 24 giờ, chia sẻ lịch chỉ với người tổ chức, thu giọng hộ bất kỳ lúc nào và điều khoản Voice ID 1.4
(ADR-0071). Vòng review 2: mục 3.14 tách hai đường thu giọng hộ — trong cuộc họp (Thư ký của cuộc họp, điều khoản
1.3, mẫu mới chỉ thu khi cuộc họp Đã công bố hoặc Đang diễn ra; quyền Thu giọng mẫu hộ chỉ cho mở thẻ ở trạng thái khác trừ Đã
huỷ để xem, nghe lại, xoá mẫu đã thu — sửa ở vòng review 3) và ngoài cuộc họp (cần quyền đó, điều khoản 1.4). Chụp lại bằng Chrome (khung 1440×675): trang đăng nhập (làm mờ tên trên nút Google), tab Tài liệu và
hai hộp thoại thêm tài liệu với 3 tệp mẫu bịa nội dung, màn xem tài liệu, luồng duyệt → công bố → bắt đầu của cuộc họp
mẫu thứ ba "Họp rà soát tiến độ dự án số hoá hồ sơ" (14:00 thứ Hai 23/11), hàng chờ phát biểu có người giơ tay, thẻ
Giọng mẫu cho mic phòng và trang Voice ID điều khoản 1.4; micro và camera của Chrome luôn tắt. Ảnh Báo cáo vẫn là dữ
liệu thử của server (caption ghi rõ). Mục
lục và số trang cập nhật bằng Word (55 trang). Snapshot Markdown
`Report-6_Software_User_Guides.md` sinh bằng `sync_reports.py --report 6` (script mở rộng cho Report 6 cùng đợt); chưa
có đích trong `push_reports.py`.

**Report 4 — fill script (`scripts/fill_report4.py`):** md5-sync ảnh mục I (kiến trúc, 4 trang
package) và mục II (class + sequence) với PNG trong repo; rebuild mục I.3 thành hình ERD mục tiêu
(`13-erd/muc-tieu`, Chen không dùng ở Report 4) nằm thẳng dưới H2 + một H3 cho mỗi bảng
(`3.1 User` … `3.37 VoiceSample`, 38 bảng copy từ Report 3 §3.2 — Report 3 là nguồn viết tay,
rerun copy lại khi số bảng lệch); thêm các mục II còn thiếu (FE-08, FE-09,
FE-10, FE-15, FE-16, class FE-11, UC-52a → UC-57) kèm dòng mục lục, đánh lại số mục II theo thứ tự FE
(chỉ đúng 3 FE-11/12/13 nên chạy lại an toàn), giữ nguyên cặp nửa cắt tay UC-33b; ghi caption
`Figure {số}: ...` căn giữa-nghiêng dưới mọi diagram mục I+II (sinh lại mỗi lần chạy).
Chạy khô trước (`python scripts/fill_report4.py`), ghi bản thử (`--output`), chỉ `--write` khi đã chốt;
xong mở Word Update Field mục lục, thêm dòng Change Log, dàn trang ngang/dọc và cắt ảnh cao. Script không đụng
Markdown snapshot (Report 4 chưa có snapshot) và không đẩy Drive. `npx pyright scripts/fill_report4.py`
phải 0 lỗi (VS Code báo đỏ thường do đoạn này).

**Report 4 mục II — `scripts/fill_report4_diagrams.py`:** thay phần mục II của `fill_report4.py` (script đó còn
dùng cho mục I: kiến trúc, ERD, bảng thực thể; phần mục II của nó đã lỗi thời từ khi đánh lại mã UC). Chạy khô
`python scripts/fill_report4_diagrams.py` để xem diagram nào trong `docs/06-sequencediagram` và `docs/07-classdiagram`
chưa có trong Report 4; `--write` (đóng Word trước) thêm class diagram `N.1` còn thiếu (sequence chuyển sang `N.2`,
số mục và số Figure đi theo), thêm heading UC + ảnh + caption `Figure N.k: Sequence Diagram of UC-xx – Tên` cho UC còn thiếu,
đánh lại số trong mục, và điền alt text bằng chính caption cho ảnh chưa có. Ảnh đã có không bị đụng trừ khi đưa
`--refresh UC-01,FE-15` (hoặc `all`): khi đó thay byte ảnh, giữ bề rộng, chiều cao theo tỉ lệ mới. Tên UC trong ảnh lấy
từ dòng `title` của file `.txt`, nên heading Report 4 phải trùng dòng đó (đã đồng bộ theo Report 3). Mục lục vẫn cập nhật bằng Word.

**Report 4 và 5.0 (27/11/2026, comment của supervisor trên Drive):** comment nằm trong chính file `.docx` trên Drive
(`word/comments.xml`), Drive API `comments.list` trả rỗng — tải bản Drive về thư mục tạm chỉ để đọc comment. Report 4:
136 sequence diagram xuất lại ở 3x (`--scale=3`), thay vào report bằng `--refresh` (giữ bề rộng hiển thị), thêm link
ảnh gốc Drive dưới ba hình mục IV; diagram đã đẩy Drive (`push_diagrams.py sequence --confirm`), report chưa đẩy. Mục lục
còn thiếu "2.3 Capacity Design" (có từ trước) — cần Update Field trong Word. Report 5.0 (sửa thẳng DOCX vì
`generate_test_reports.py` cần file mẫu không có trong repo): lịch test theo sprint Jira, version công cụ, code
coverage đo bằng coverlet, hình mục 4–5 render lại từ workbook ở 300 dpi đúng tỉ lệ (trước bị ép dẹt).

**Report 3 đồng bộ Markdown gần nhất:** 24/10/2026, gộp sáu dòng Change Log 24/10 của KhanhPG thành
một. Lần đẩy 25/10 đưa trọn đợt 16/10 → 24/10 lên Drive trong một lần (9 ngày, 4 dòng Change Log).

Trước đó: 23/10/2026, từ DOCX local sau khi viết lại đặc tả màn hình 7.3, 7.4,
7.5 và 8.1–8.5 theo wireframe v7 và phòng họp đã chạy trên server test (bỏ giơ tay, tắt mic tất cả, chat lưu lại), đổi
tên 8.3, 8.5, thêm 8.6 In-Room Documents Panel (chưa làm), thay ảnh các màn đó, sửa bảng Screen List và thêm một dòng
Change Log. Không thay nội dung trên Drive.

Lần trước: 22/10/2026 (lần 3), từ DOCX local sau khi sửa UC-32a, UC-32c, UC-33a
(EX-8), UC-35, thêm BR-315 → BR-319, MSG288 (mục V.2), một dòng Change Log và thay ảnh ERD ở mục 3.1 bằng ERD mục
tiêu mới (`MeetingDocumentAgendaItem`, Guest góp ý) — SCRUM-21/22/23, PO duyệt 22/10/2026. Không thay nội dung trên Drive.

Lần 2 cùng ngày: từ DOCX local sau khi sửa UC-08 (thêm
POST-4, bước 9 Normal Flow và bước 6 AF-1) và thêm BR-314 theo yêu cầu PO 22/10/2026 cho SCRUM-105: đổi
vai trò của một người dùng cũng không đăng xuất họ; họ được báo và quyền của vai trò mới áp dụng ngay.
Sequence diagram UC-08 (source, PNG, tab draw.io) cập nhật cùng đợt. Không thay nội dung trên Drive.

Lần 1 cùng ngày: sửa UC-11 (thêm POST-3 và bước 6) và thêm BR-313 theo SCRUM-105, BA chốt 22/10/2026:
đổi quyền của vai trò không còn đăng xuất người đang giữ vai trò đó. Sequence diagram UC-11 cập nhật
cùng đợt.

Lần đồng bộ trước: 16/10/2026, từ DOCX local sau khi sửa UC-19, UC-20 và BR-39
theo quyết định SCRUM-19 ngày 16/10/2026: người tổ chức nhận thông báo trong ứng dụng khi cuộc họp được
duyệt hoặc bị từ chối; khi công bố, người công bố không nhận thông báo lời mời trong ứng dụng nhưng vẫn
nhận email. Sequence diagram UC-19/UC-20 (source, PNG, tab draw.io) cập nhật cùng đợt.

Lần đồng bộ trước: 15/10/2026, từ DOCX local sau khi đồng bộ FE-07/FE-11:
UC/BR/MSG, actor, danh mục UC và mô tả dữ liệu đích cho Guest, danh sách người đủ điều kiện chốt lúc
mở Vote và tài liệu gắn nhiều mục nghị sự, theo ADR-0016/0017/0019/0020. Bản trích UC/BR trong
[01-requirements/](../01-requirements/README.md) được cập nhật cùng nguồn. Lần này không đồng bộ
Report 1/2 hoặc thay nội dung trên Drive.

**Bàn giao đặc tả màn hình:** giữ nguyên các phần màn hình hiện có trong DOCX. Người phụ trách
màn hình xem [note FE-07](../notes/NOTE-cap-nhat-man-hinh-adr0020.md) và
[note FE-11](../notes/NOTE-cap-nhat-man-hinh-fe11.md) để đối chiếu với UC Spec mới.
Changelog 15/10/2026 của **KhanhPG** ghi chung các cập nhật; mô tả dữ liệu đích chưa đồng nghĩa code,
migration, ERD hoặc class diagram đã được cập nhật.

> **Mục "V.2 System Messages" của Report 3 không phải nguồn chuẩn.** Mã thông báo chuẩn duy nhất là [03-api/00-danh-muc-ma-thong-bao.md](../03-api/00-danh-muc-ma-thong-bao.md); khi hai bên lệch nhau, catalogue thắng.

## Báo cáo hoàn tất

Nêu file và vùng đã sửa, các kiểm tra bảo toàn nội dung/ảnh đã chạy, kết quả đồng bộ Markdown/Drive
(nếu được yêu cầu), và giới hạn kiểm tra hiển thị nếu không mở hoặc render DOCX thực tế.

## Ảnh bằng chứng

`evidence/` giữ ảnh chụp cho slide (không phải nguồn báo cáo); xem [evidence/README.md](evidence/README.md).

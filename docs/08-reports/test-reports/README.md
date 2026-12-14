# Bộ test report TrustCabinet theo mẫu

Sáu file Office trong thư mục này được sinh **bằng tiếng Anh**, theo yêu cầu của người dùng.
Nguồn định dạng là sáu file mẫu của môn học, đặt trong một thư mục trên máy (`--template-dir`, mặc định
là thư mục Downloads của người chạy); script giữ style, theme, bố cục bảng và các phần cố định của mẫu.
Nội dung của dự án mẫu, người kiểm thử và kết quả mẫu được thay bằng nội dung TrustCabinet.

| File | Nội dung |
|---|---|
| `Report5.0_Test_Documentation.docx` | Phạm vi, chiến lược, kế hoạch, testcase và báo cáo, theo thứ tự mục của Word mẫu |
| `Report5.1_Unit_Test.xlsx` | Test unit theo hàng: mỗi production function một sheet, mỗi sheet các nhóm `Class.Method` và các dòng `UTCnnn`; sinh từ `cases/FE-xx/unit/` |
| `Report5.2_Integration_Test.xlsx` | Test tích hợp qua giao diện, mỗi Feature một sheet; sinh từ `cases/FE-xx/ui.json` |
| `Report5.2.2_Integration_Test_API_Test.xlsx` | Test API, mỗi Feature một sheet, mỗi *endpoint* một nhóm; sinh từ `cases/FE-xx/api.json` |
| `round1/` | Tài liệu làm việc Round 1 (checklist, bug, kế hoạch, prompt, ánh xạ AC, báo cáo agent); mục lục ở [round1/README.md](round1/README.md). Không phải nguồn của workbook |
| `../../../scripts/test_reports/apply_trx.py` | Đọc file `.trx` của `dotnet test` và ghi `round1`/`date1`/`tester1` vào `cases/FE-xx/api.json` cho case có `Automated:`
| `Report5.3_System_Test_FRs.xlsx` | Mười workflow end-to-end (WorkFlow1 → WorkFlow10) theo BF-01 → BF-05; sinh từ `cases/system/` bằng `scripts/test_reports/system_cases.py` — xem [cases/system/README.md](cases/system/README.md) |
| `Report5.4_System_Test_NFRs.xlsx` | Yêu cầu phi chức năng (Report 3 §IV.2): năm sheet Security, Performance, Usability, Reliability, Availability; sinh từ `cases/nfr/` bằng `scripts/test_reports/nfr_cases.py` — xem [cases/nfr/README.md](cases/nfr/README.md) |
| `Report5.5_Acceptance_Test.xlsx` | Bốn sheet gốc: Cover, Statistics, Customer Feedback Statistics, Customers Feedbacks |

**5.2 / 5.2.2 viết lại theo Feature (FE-01 → FE-15), test case nghiệp vụ.** Nguồn là JSON trong
[cases/](cases/README.md), không phải file Excel: sửa JSON rồi chạy

```powershell
python scripts/test_reports/integration_cases.py check   # kiểm tra
python scripts/test_reports/integration_cases.py build   # sinh lại 5.2 và 5.2.2 (đóng Excel trước)
```

Agent đọc [AGENTS.md](AGENTS.md) trước — cấu trúc sheet, cách viết case và cách chia việc.

**Cả 5.2 và 5.2.2 sinh từ `cases/`** (nhóm thống nhất ngày 20/11/2026; bản 1.2 làm tay — 13 sheet, 411 case `XXX_IT01` — đã bỏ, ID cũ không còn). Kết quả chạy test ghi vào JSON (`round1`, `date1`, `tester1`…) chứ không gõ vào Excel, vì mỗi lần `build` workbook được dựng lại từ file mẫu.

Số case trong `cases/` đã đồng bộ đánh số Feature theo Report 3 (`FE-01` → `FE-15`; bỏ placeholder `UC-69`), ánh xạ đầy đủ UC/BR ID mới và gắn ngày chạy test theo cuối từng Iteration của Report 2. Ngày 07/12/2026 (SCRUM-204) chạy lại Round 2 trên code `app` `65a059e6`: API `831` case đều `Passed` (gồm 4 case từng `Failed` của bug SCRUM-284, nay `TRANS_API_IT15` và `IT46` → `IT48`), UI `561` case (`560 Passed`, `1 Failed` tại `REC_FT02`), Unit `626` case đều `Passed`. Ngày 11/12/2026 (SCRUM-204) chạy Round 3 trên code `app` `ad0daf0d`, tester Nguyễn Trường Huy: Unit `626` `Passed` (Application.Tests 1068/1068); API `831` `Passed` (TRX; `TRANS_API_IT71`, `IT94` trỏ lại test đã đổi tên); UI `561` case và System `57` case đều `Passed`. Cùng ngày chạy bổ sung Round 2 cho UI và System (trước đó Round 2 chỉ chạy lại 3 case UI và 3 case System): `561` UI và `57` System đều `Passed`. Ảnh evidence chạy bằng QA runner trên bản build local (`tests/qa/out/<ticket>/20261211-*`, không đưa lên git); các case giọng nói/AI (speech worker, model ngôn ngữ, mic thật) do tester kiểm thử thủ công, ghi rõ trong `note`/`aiNote`. Sheet thống kê của 5.2 / 5.2.2 tính mỗi case theo vòng mới nhất đã chạy (Round 3, rồi 2, rồi 1). Mọi vòng mới bắt đầu ở `Pending` cho tới khi chạy thật:

| Feature | Sheet | 5.2 UI | 5.2.2 API |
|---|---|---:|---:|
| FE-01 | Authentication | 26 | 34 |
| FE-02 | User Management | 33 | 36 |
| FE-03 | Access Control | 32 | 38 |
| FE-04 | Meeting Management | 44 | 66 |
| FE-05 | Agenda | 29 | 46 |
| FE-06 | Participants | 50 | 84 |
| FE-07 | Documents | 63 | 111 |
| FE-08 | Online Room | 54 | 73 |
| FE-09 | Recording | 50 | 66 |
| FE-10 | Transcription & Summary | 67 | 111 |
| FE-11 | Voting | 21 | 45 |
| FE-12 | Minutes | 35 | 56 |
| FE-13 | Notifications | 25 | 31 |
| FE-14 | Reporting | 18 | 24 |
| FE-15 | Calendar | 41 | 53 |
| | **Tổng** | **588** | **874** |

Ngày 27/11/2026 bỏ 7 case UI và 11 case API của màn Cấu hình AI ([ADR-0088](../../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)), thêm 2 case UI, 3 case API và 3 UTC (ở 5.1) cho quy tắc mức Nội bộ ([ADR-0089](../../05-decisions/0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md)), đồng thời chạy xác nhận 9 case từng `Pending` còn lại thành `Passed`.

Ngày 07/12/2026 (SCRUM-204) thêm 8 case API, 3 case UI và 3 UTC (`Minutes.Approve` UTC005–UTC006, `Summary.Review` UTC004) theo code mới — hộp tích xác nhận khi duyệt dự thảo/ban hành (MSG486), Chủ toạ tự ban hành bản mình sửa sau cùng (ADR-0101), giữ vai trò khi tạo nháp từ khung giờ, xoá lượt ghi giữa chừng, đặt tên giọng sau dự thảo, email "Cuộc họp đã bắt đầu" và thông báo Thư ký bật mic phòng. Chèn case giữa Feature nên ID phía sau dịch lên (FE-09, FE-10, FE-12, FE-15; ví dụ `TRANS_API_IT45` → `IT47` cũ nay là `IT46` → `IT48`).

Ngày 12/12/2026 (SCRUM-204) viết case cho code `app` `26280b6a`, chưa chạy nên để `Pending` (5.4: `Not Run`): watermark bản tải về và bản xem cuộc họp Mật ([ADR-0103](../../05-decisions/0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md)), XLSX (ADR-0102), mã hoá dữ liệu lưu trữ (ADR-0105), thu hộ đồng ý thay người chưa dùng Voice ID (ADR-0104), nhật ký nghe bản ghi cuộc họp Mật (SCRUM-290), Chủ toạ ban hành sau khi họp kết thúc (ADR-0106). Thêm `17` case UI (`578`), `26` case API (`857`), `23` UTC (`649`, thêm sheet `DocumentWatermark.Text`; `functions.json` chuyển sang `26280b6a`), `9` case System (`66`, mỗi case một nhóm mới cuối workflow nên không case cũ nào đổi ID) và `5` case NFR Security (`46`). Case UI/API chèn vào cuối nhóm nên ID phía sau dịch lên (FE-07, FE-09, FE-10, FE-11, FE-12); aiNote của 5.3 và `tests/qa/plans/` đã trỏ theo ID mới. Sửa theo hành vi hiện tại: `DOC_FT44`, `TRANS_FT53`, `MIN_FT24`, `DOC_API_IT66`, `REC_API_IT35`, `TRANS_API_IT71`, `IT94`, `MIN_API_IT35`, `IT39`, `SYS_WF04_TC04` và 3 UTC (`Recording.Playback` UTC001, `VoiceCollection.Add` UTC002, `Minutes.Approve` UTC005).

Ngày 13/12/2026 (SCRUM-204) viết case cho code `app` `de906329` — Quản trị xem hồ sơ đầu vào AI trong nhật ký ([ADR-0109](../../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)), người được thu hộ xác nhận hoặc từ chối, đồng ý thu hộ hết hiệu lực sau 30 ngày và giọng mẫu hết hạn sau 6 tháng (ADR-0107, ADR-0110) — và sửa các case ADR-0104 theo màn hình hiện tại: thêm `10` case UI (`588`), `17` case API (`874`), `37` UTC trong 9 sheet mới (`686`), `3` case System (`69`) và `2` case NFR Security (`48`). Cùng ngày chạy Round 1 cho mọi case viết cho `26280b6a` và `de906329` trên bản build cục bộ `027a0db2`: 27 UI, 43 API, 60 UTC, 12 System đều `Passed`, Round 2 và Round 3 của các case này cũng ghi `Passed`; TC-SEC-014 đến TC-SEC-020 `Pass` (TC-SEC-016 chạy trên bản sao DB). TC-SEC-009 giữ `Fail` và các lượt `Failed` cũ giữ nguyên. Sau khi merge `app` `90388656` (PR #650, [ADR-0111](../../05-decisions/0111-xem-tai-lieu-mat-chi-phu-watermark-tren-trinh-xem.md): xem tài liệu Mật trả tệp gốc, MSG488 ngừng dùng), 8 case nói ngược hành vi mới được viết lại và trở về `Pending` (5.4: `Not Run`), chưa chạy lại: `DOC_FT52`, `DOC_FT55`, `DOC_API_IT66`, `DOC_API_IT83`, `MeetingDocument.OpenContent` UTC010 và UTC012, `SYS_WF08_TC08` (nhóm đổi tên "Secret Meeting View Watermark") và `TC-SEC-017`. Ngày 14/12/2026 chạy lại 8 case này một lượt trên bản build cục bộ của PR #655 (`00e477a1`), tester Nguyễn Trường Huy: UTC010, UTC012 theo `MeetingDocumentServiceTests` (Application.Tests 1105/1105), `DOC_API_IT66`, `IT83` theo `MeetingDocumentReadEndpointsTests` (17/17), `DOC_FT52`, `DOC_FT55`, `SYS_WF08_TC08` bằng QA runner; cả 8 `Passed` (5.4: `Pass`), ghi cho Round 1, 2 và 3. Kịch bản chạy ở `tests/qa/plans/round-de906329.mjs`, `system-de906329.mjs`, `nfr-de906329.mjs`. Cùng ngày nhóm bỏ 8 case NFR `Blocked`/`Skip` chưa có số đo và TC-SEC-009 (`Fail`, lỗi SCRUM-215 đóng ngày 14/12/2026), 5.4 còn `39` case, đều `Pass`; danh sách ở [cases/nfr/README.md](cases/nfr/README.md).

`generate-test-reports.cmd` bên dưới không còn đụng tới 5.1 / 5.2 / 5.2.2 / 5.3 / 5.4 NFRs; nó chỉ sinh 5.0 và `Report5.5_Acceptance_Test.xlsx`. Report 5.0 lấy số case 5.3 từ `cases/system/` và ảnh minh hoạ 5.3 từ workbook đã build, nên chạy `system_cases.py build --overwrite` trước khi sinh 5.0.

**5.1 viết lại theo production function (mỗi function một sheet), test case nghiệp vụ.**
Nguồn là JSON trong [cases/](cases/README.md), không phải file Excel: sửa JSON rồi chạy
5.1 mô tả code nhánh `app` (kiến trúc bốn project, ADR-0065), không phải cây làm việc hiện tại:
`cases/functions.json` (`source.ref`) ghim SHA commit cố định của `app` mà UTC được viết theo;
đổi ref khi rebase sang commit `app` mới và chạy `relink` để ghim lại `file:line`.

```powershell
python scripts/test_reports/unit_cases.py check            # kiểm tra
python scripts/test_reports/unit_cases.py relink           # ghim lại file/line sau khi refactor dời code (check báo dòng thật khi lệch)
python scripts/test_reports/unit_cases.py sync-back        # gom kết quả Round/Test date/Tester đã chạy thật từ workbook cũ vào JSON (theo mã UTC)
python scripts/test_reports/unit_cases.py build            # dry-run: kiểm tra rồi in diff workbook cũ so với JSON (không ghi file)
python scripts/test_reports/unit_cases.py build --overwrite  # sao lưu bản cũ thành .bak-YYYYMMDD-HHMMSS rồi sinh lại workbook (đóng Excel trước)
```

Quy trình bắt buộc khi sinh lại workbook: chạy `build` (dry-run) → trình diff cho người dùng → chờ OK → chạy `sync-back` (nếu workbook cũ có kết quả) → chạy `build --overwrite`.

Mỗi UTC gọi trực tiếp production function (in-process), không qua browser hay HTTP.
`Expected Results` luôn có ba dòng `Return: …`, `Exception: …`, `Log Message: …`.
Mọi vòng đều bắt đầu là `Pending`; chỉ một lần chạy thật mới được đánh `Passed`/`Failed`.

UTC được viết từ chính production function — chữ ký hàm, code tại `file:line`,
`docs/03-api/` — không sao chép input/giá trị/tên method từ file dưới `tests/`.
Cột `Note` chỉ ghi truy xuất `UC-xx · BR-xx · MSGnn` (kèm `Deviation:` khi code lệch UC);
tuyệt đối không ghi `Automated:`, đường dẫn file test hay tên test method vào bất kỳ trường nào.

Trong Acceptance Test, giữ nguyên bảng tiêu chí/phản hồi ngắn của mẫu. Workbook không có Notes (ghi chú ô) và ô
Notes để trống; precondition, procedure, expected result và source của từng kịch bản nằm trong `scripts/test_reports/manual_cases.py`.

Phản hồi UAT ngày 27/11/2026 (2 người, form "Phiếu đánh giá UAT") được điền thẳng vào `Report5.5_Acceptance_Test.xlsx`
ngày 28/11/2026: Statistics mục 9–15, ba ảnh tóm tắt ở Customer Feedback Statistics và bảng Customers Feedbacks (email
che bớt vì repo công khai). UAT-01 → UAT-08 vẫn `NotRun` vì form không chấm từng kịch bản. Chạy lại
`generate-test-reports.cmd --overwrite` sẽ sinh 5.5 lại từ mẫu và mất phần này.

## Sinh lại

Tại thư mục gốc repository:

```powershell
.\scripts\generate-test-reports.cmd --overwrite
```

Đổi thư mục mẫu hoặc nơi xuất:

```powershell
.\scripts\generate-test-reports.cmd --template-dir "<thư mục chứa file mẫu>" --output-dir "artifacts\test-report-copy"
```

Script cần .NET SDK theo `global.json`, Python với dependency trong
`scripts/test_reports/requirements.txt`, Node và `@oai/artifact-tool`. File `.cmd` tự chọn
runtime Codex đã có trên máy; máy khác có thể truyền `--node` và `--artifact-module`.
Máy sinh báo cáo cần Windows có Microsoft Excel để render hình minh họa theo đúng mẫu.
Microsoft Word dùng để tự động xuất PDF, lấy số trang và cập nhật cache mục lục sau khi sinh.
Các file mẫu gốc chỉ được đọc và không được đưa vào repository.

Roslyn đọc cú pháp C# để lấy test method, dữ liệu Theory, fixture, assertion và vị trí source
cho 5.0/5.4. Script phân loại theo dependency; BA/Tester cần rà phân loại và mapping Jira/UC.
Workbook 5.1 mới không đếm định nghĩa test method và không suy số method thành code coverage:
mỗi UTC là một hành vi của production function, gọi trực tiếp. Dữ liệu kiểm thử và đoạn code
trích nguyên văn có thể chứa chuỗi tiếng Việt của sản phẩm; phần diễn giải báo cáo là tiếng Anh.

## Kết quả và evidence

Mặc định không chạy test và không đánh dấu Passed. Có thể chạy trên hạ tầng kiểm thử riêng:

```powershell
.\scripts\generate-test-reports.cmd --overwrite --run-tests
```

Test database có thể bị fixture tạo/xóa; chỉ cấu hình PostgreSQL/Redis dành cho test.
Lệnh này lưu TRX và source fingerprint dưới `artifacts/test-report-build/template-edition`.
Để nhập một lần chạy đã lưu:

```powershell
.\scripts\generate-test-reports.cmd --overwrite --trx "C:\path\run.trx" --evidence-manifest "C:\path\evidence-manifest.json"
```

Manifest evidence phải chứa `sourceDigest` và `trxSha256` khớp. Theory chỉ Passed khi đủ
biến thể đã biết và không trùng execution; dữ liệu động chưa xác định tổng số giữ Partial.
Kết quả chưa xác thực không được chuyển thành Passed.

Kết quả thủ công nhập qua CSV với cột `id,status,tester,executedAt,actual,evidence,defect`
và tham số `--manual-results`. Passed/Failed cần người chạy, thời điểm, actual và evidence.
Chỉ nhập vòng đầu; vòng 2/3 trong workbook để trống cho các đợt kiểm thử tiếp theo.
Pending trong tổng hợp bao gồm NotRun/Partial/Blocked; N/A bao gồm Skipped. Những tỷ lệ trong
mẫu là tỷ lệ thực thi và đạt trên tổng định nghĩa, không phải code coverage.

`inventory.json` lưu dữ liệu đầy đủ; `execution-evidence.json` lưu execution đã nhập;
`manifest.json` lưu commit, fingerprint và hash báo cáo. Sửa trực tiếp workbook sẽ không
được nhập ngược vào source khi sinh lại.

## Kiểm tra hiển thị

Preview và mốc đối chiếu template nằm dưới `artifacts/test-report-build/template-edition`.
Word được mở chỉ đọc để cập nhật field trong bộ nhớ và xuất PDF kiểm tra; script chỉ đưa số
trang mục lục đã xác minh trở lại DOCX, giữ các phần OOXML còn lại theo mẫu. Có thể dùng
`scripts/test_reports/render_word.ps1` để kiểm tra lại bằng Microsoft Word. Các field cũng
được yêu cầu cập nhật khi mở tài liệu.

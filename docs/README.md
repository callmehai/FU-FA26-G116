# Tài liệu TrustCabinet

Nơi chứa mọi thứ **không phải code** của đồ án SEP490-G116: phạm vi, thiết kế, hợp đồng API,
biên bản họp nhóm và các quyết định kỹ thuật.

Viết bằng Markdown, để cùng repo với code để mỗi thay đổi lớn đi kèm commit tương ứng —
tránh cảnh tài liệu trên Drive lệch hẳn với hệ thống thật.

## Quy trình làm việc

[DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md) — Sprint 1 tuần, đường ống
BE → FE → BA chốt tài liệu → Tester, Definition of Done. Đọc trước khi bắt tay vào việc đầu tiên.
Quy trình đưa AI vào đường ống này, phân vai Người–AI, bộ prompt/skill và bằng chứng verify xem tại
[17-ai-workflow/01-quy-trinh-su-dung-ai.md](17-ai-workflow/01-quy-trinh-su-dung-ai.md).

## Cấu trúc

| Thư mục | Chứa gì |
|---|---|
| [00-overview/](00-overview/) | Bối cảnh bài toán, các bên liên quan, thuật ngữ, so sánh với AI-eCabinet |
| [01-requirements/](01-requirements/) | Danh mục 70 Use Case, đặc tả UC và Business Rules — trích từ Report 3 |
| [02-design/](02-design/) | Kiến trúc hệ thống, sơ đồ lớp/ERD, luồng nghiệp vụ, thiết kế giao diện |
| [03-api/](03-api/) | Hợp đồng REST & SignalR hub — FE và BE thống nhất ở đây trước khi code |
| [04-meetings/](04-meetings/) | Biên bản họp nhóm, họp với giảng viên hướng dẫn, ghi chú sprint |
| [05-decisions/](05-decisions/) | ADR — mỗi quyết định kỹ thuật một file, kèm lý do và phương án đã loại |
| [06-sequencediagram/](06-sequencediagram/) | Sơ đồ tuần tự theo từng UC; source `.txt`, ảnh `.png`, file draw.io nhiều tab và ảnh `.drawio.png` trong [drawio-png/](06-sequencediagram/drawio-png/README.md) |
| [07-classdiagram/](07-classdiagram/) | Sơ đồ lớp chi tiết của hệ thống |
| [08-reports/](08-reports/) | **Nguồn = DOCX trong `08-reports/source/`.** Các `Report-*.md` là snapshot do `scripts/sync_reports.py` sinh — **cấm sửa tay**. Sửa DOCX → chạy sync → (chỉ khi được yêu cầu) push Drive. Chi tiết: [08-reports/README.md](08-reports/README.md) |
| [09-bussinessflow/](09-bussinessflow/) | Swimlane 4 luồng nghiệp vụ chính BF-01 → BF-04 |
| [10-statemachine/](10-statemachine/) | Sơ đồ trạng thái nghiệp vụ và các trạng thái liên quan |
| [11-contextdiagram/](11-contextdiagram/) | Context diagram của hệ thống và file ảnh xuất |
| [12-screenflow/](12-screenflow/) | Sơ đồ luồng chuyển màn hình (Screen Flow) và file ảnh xuất |
| [13-erd/](13-erd/README.md) | Hai cách trình bày ERD mục tiêu: dạng bảng và dạng Chen (snapshot schema sinh tự động đã bỏ 03/11/2026) |
| [14-uc-diagram/](14-uc-diagram/README.md) | Use Case Diagram theo 7 actor, source draw.io nhiều trang và ảnh xuất |
| [15-package-diagram/](15-package-diagram/README.md) | Package diagram theo code hiện có (backend bốn project, ADR-0064): tổng quan, backend, Application, Domain, frontend; source draw.io và ảnh xuất |
| [16-architecture-diagram/](16-architecture-diagram/README.md) | Sơ đồ kiến trúc phần mềm tổng thể (Report 4, mục I.1), source draw.io và ảnh xuất |
| [17-ai-workflow/](17-ai-workflow/README.md) | Quy trình sử dụng AI trong phát triển, phân vai Người–AI, bộ prompt/skill/subagent, sơ đồ draw.io và bằng chứng kiểm chứng (`SCRUM-289`) |
| [notes/](notes/) | Ghi chú rà soát và bàn giao cập nhật tài liệu cho người phụ trách |
| [wireframe/](wireframe/) | Wireframe màn hình theo phiên bản: HTML, plugin Figma và ảnh cho report. Quy tắc bàn giao ở [wireframe/README.md](wireframe/README.md) |

Mỗi thư mục trong `docs/` có một `README.md` riêng ghi phạm vi, nguồn chuẩn và quan hệ giữa source với
các file xuất. Khi bắt đầu task tài liệu, agent đọc file này rồi lần theo README của từng thư mục cha
tới đúng khu vực cần sửa; quy tắc nạp context nằm trong [AGENTS.md](../AGENTS.md).

Đưa sơ đồ lên thư mục **Diagrams** trên Google Drive bằng
[DIAGRAM_DRIVE_SYNC.md](DIAGRAM_DRIVE_SYNC.md): một chiều repo → Drive, danh sách nhóm và cách chạy
`scripts/push_diagrams.py`.

## Quy ước

- **Đặt tên file:** `NN-ten-ngan-gon.md`, số thứ tự để giữ đúng trình tự đọc.
  Ví dụ `02-design/01-vong-doi-cuoc-hop.md`.
- **Biên bản họp:** `04-meetings/YYYY-MM-DD-chu-de.md`.
- **ADR:** `05-decisions/NNNN-tieu-de.md`, đánh số tăng dần, không sửa nội dung ADR cũ —
  muốn đổi ý thì viết ADR mới và đánh dấu ADR cũ là *Thay thế bởi*. Dùng
  [mẫu ADR](05-decisions/0000-template.md).
- **Ngày tháng:** ghi tuyệt đối (`2026-09-18`), không ghi "tuần trước", "sprint vừa rồi".
- **Sơ đồ:** commit cả file nguồn lẫn ảnh xuất ra, để người sau còn sửa được.
- **Ngôn ngữ:** tài liệu trong `docs/` viết tiếng Việt; giữ nguyên thuật ngữ kỹ thuật tiếng Anh
  (*endpoint*, *migration*, *hub*…) thay vì dịch nửa vời. Riêng phần trong code — comment,
  docstring, tên PR — viết tiếng Anh, xem bảng quy ước trong [AGENTS.md](../AGENTS.md).
  Ngoại lệ duy nhất: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md) viết tiếng Anh, vì các
  AI coding agent đọc file đó như hướng dẫn vận hành.

## Bắt đầu từ đâu

Người mới vào nhóm đọc theo thứ tự: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md) →
[00-overview/](00-overview/) → [09-bussinessflow/](09-bussinessflow/) → [01-requirements/](01-requirements/) →
[02-design/](02-design/) →
[AGENTS.md](../AGENTS.md).

Agent sửa tài liệu đọc [README.md](README.md) trước, sau đó đọc README tại từng thư mục cha của file
đích và các nguồn chuẩn mà những README đó chỉ ra. Chỉ nạp các nhánh tài liệu liên quan trực tiếp tới
task.

**Report / UC Spec / BR:** nếu task đụng `docs/08-reports/Report-*.md` hoặc bản trích
`01-requirements/05-use-case-specifications.md` / `06-business-rules.md`, đó là file sinh ra — dừng
sửa file đó. Đọc [08-reports/README.md](08-reports/README.md), sửa DOCX trong `08-reports/source/`,
rồi chạy `scripts/sync_reports.py`.

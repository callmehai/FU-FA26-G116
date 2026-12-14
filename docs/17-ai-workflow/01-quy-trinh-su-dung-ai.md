# Quy trình sử dụng AI trong phát triển TrustCabinet (SEP490-G116)

- **Nguồn yêu cầu:** Nhận xét của Hội đồng Review cấp Khoa/Bộ môn (`XuanDT10`, `2026-12-03`, Edunext).
- **Ticket liên quan:** `SCRUM-288` (tài liệu quy trình & sơ đồ), `SCRUM-289` (cập nhật Report 2), `SCRUM-216` (slide bảo vệ).
- **Mốc đối chiếu mã nguồn & bằng chứng:** Nhánh `app` tại commit `65a059e6` (`2026-12-07`) — gồm **1.388 commit không phải merge** (trong đó **393 commit**, tức 28%, có trailer `Co-Authored-By:` của AI coding assistant — con số tối thiểu, vì commit soạn cùng AI mà không ghi trailer thì không đếm được), **568 PR đã merge** (161 PR có commit AI đồng tác giả; 41 PR bị trả về `CHANGES_REQUESTED` trước khi duyệt), **102 ADR**, **50 tài liệu hợp đồng API**, **30 kịch bản QA Playwright** trong `tests/qa/plans/` và **17 ảnh bằng chứng kiểm thử** trong `docs/08-reports/evidence/slides-test/`.

---

## 1. Nguyên tắc sử dụng AI trong dự án

Nhóm xem AI coding assistant (Claude Code, Codex CLI) là **công cụ thực thi có kiểm soát (*Managed Support Tool*)**, không phải thành viên chịu trách nhiệm độc lập. Mọi hoạt động dùng AI phải tuân thủ ba nguyên tắc bất biến:

1. **Con người giữ quyền quyết định và trách nhiệm giải trình (*Accountable*):** Chỉ thành viên nhóm (PO, BA, Tech Lead, Developer, QA) được quyết định phạm vi, duyệt thiết kế (ADR), xác nhận kết quả kiểm thử và nhấn duyệt merge PR. AI không bao giờ giữ vai `A` (*Accountable*) trong ma trận RACI.
2. **Ngữ cảnh chuẩn hóa từ repo, không nhắc suông và không rò dữ liệu:** AI chỉ đọc đặc tả đã thống nhất trong repository (`AGENTS.md`, `docs/`, Jira `SCRUM`). Cấm đưa secret, connection string, token hoặc dữ liệu họp/giọng nói thật ra ngoài — repo là công khai và dữ liệu test đều là dữ liệu tổng hợp/giả lập.
3. **Không tin đầu ra AI nếu chưa qua kiểm chứng (*Evidence before assertions*):**
   - *"The UI is never the security boundary"* — mọi *endpoint* phải kiểm tra quyền phía server và lọc dữ liệu theo người gọi ([AGENTS.md](../../AGENTS.md)).
   - *"The code is merged is not Done"* — code do AI viết xong chỉ là bản nháp; chỉ tính `Done` khi qua đủ cổng CI tự động, kiểm tra trên trình duyệt thật, review độc lập, QA theo từng AC và `BA Final Review` ([DEVELOPMENT_WORKFLOW.md](../DEVELOPMENT_WORKFLOW.md#6-definition-of-done)).

---

## 2. Sơ đồ và Quy trình 8 bước từ Ticket Jira đến Done

Quy trình dùng AI được lồng trực tiếp vào đường ống phát triển từng Use Case của nhóm (`BE → FE → BA Final Review → Tester → Done` trong [DEVELOPMENT_WORKFLOW.md](../DEVELOPMENT_WORKFLOW.md)):

![Sơ đồ quy trình sử dụng AI trong phát triển TrustCabinet](ai-workflow.png)

*(Nguồn vẽ chỉnh sửa được: [ai-workflow.drawio](ai-workflow.drawio))*

Làn **Developer drives AI Assistant** nghĩa là AI không tự chạy: Developer chọn ticket và skill, đưa ngữ cảnh, đọc từng thay đổi AI đề xuất, chạy thử và quyết định giữ hay bỏ. Mọi bước có ghi `Dev + AI` đều do Developer đứng tên commit và chịu trách nhiệm trước Reviewer.

### Chi tiết 8 bước thực hiện

1. **Bước 1 — Đọc Jira Requirement & nạp ngữ cảnh chuẩn**
   - **Đầu vào:** Ticket `SCRUM-xxx` trên Jira (`https://sep490g116.atlassian.net`), mục tiêu Sprint, phạm vi Report 1/3.
   - **Hoạt động:** BA và Developer đối chiếu ticket với danh mục Use Case ([00-master-use-case-inventory.md](../01-requirements/00-master-use-case-inventory.md)) và các ADR liên quan; nếu requirement mơ hồ thì hỏi PO/BA trên Jira, tuyệt đối không để AI tự đoán.
   - **Đầu ra:** Ngữ cảnh bài toán rõ ràng, ranh giới phạm vi và tiêu chí chấp nhận (AC).

2. **Bước 2 — Viết đặc tả cơ bản & hợp đồng API (`Backend` prep)**
   - **Hoạt động:** BE (có thể dùng AI soạn khung theo mẫu chuẩn) viết đặc tả UC sơ bộ, sơ đồ tuần tự ([06-sequencediagram/](../06-sequencediagram/)), bổ sung bảng trong [02-erd.md](../02-design/02-erd.md) nếu có thực thể mới, và chốt hợp đồng REST/SignalR trong [03-api/](../03-api/) cùng mã `MSGnn` ở [00-danh-muc-ma-thong-bao.md](../03-api/00-danh-muc-ma-thong-bao.md).
   - **Kiểm chứng:** Reviewer/Tech Lead rà sơ đồ và hợp đồng API trước hoặc song song với code (ví dụ PR #279, PR #282).

3. **Bước 3 — Developer điều khiển AI triển khai Backend (`Jira: Backend`)**
   - **Hoạt động:** Developer nạp skill [`add-endpoint`](../../.claude/skills/add-endpoint/SKILL.md) (và [`add-migration`](../../.claude/skills/add-migration/SKILL.md) nếu đổi schema) cho AI để sinh code tuân thủ kiến trúc 4 project (`Domain → Application → Infrastructure → Web`) theo [11-quy-chuan-clean-architecture.md](../02-design/11-quy-chuan-clean-architecture.md).
   - **Ràng buộc:** `Application` không phụ thuộc EF Core/ASP.NET Core; mọi *endpoint* kiểm tra quyền server-side (`401`/`403`/`404` đúng quy tắc giấu sự tồn tại tài nguyên); mọi lỗi dùng hằng số `MSGnn`; *migration* cũ trên `app` là bất biến.

4. **Bước 4 — Tự động kiểm thử Backend & kiểm chứng kiến trúc**
   - **Hoạt động:** AI (hoặc subagent [`integration-test-writer`](../../.claude/agents/integration-test-writer.md)) viết unit test (`TrustCabinet.Application.Tests`, dùng hand-written fakes) và integration test (`TrustCabinet.Web.Tests`, chạy thật trên **PostgreSQL 17 + Redis 8**, không mock DB).
   - **Cổng kiểm chứng bắt buộc:**
     - `dotnet build TrustCabinet.sln -warnaserror` (mọi warning đều làm fail build).
     - `dotnet test TrustCabinet.sln` bao gồm 4 bộ kiểm tra bất biến hệ thống: [`ArchitectureTests`](../../tests/TrustCabinet.Web.Tests/ArchitectureTests.cs), [`MessageCodeCatalogueTests`](../../tests/TrustCabinet.Web.Tests/MessageCodeCatalogueTests.cs), [`DatabaseModelTests`](../../tests/TrustCabinet.Web.Tests/DatabaseModelTests.cs) và [`SkillMirrorTests`](../../tests/TrustCabinet.Web.Tests/SkillMirrorTests.cs).

5. **Bước 5 — Developer điều khiển AI triển khai Frontend (`Jira: Frontend`)**
   - **Hoạt động:** Khi API sẵn sàng, FE nạp skill [`frontend-ui-design`](../../.claude/skills/frontend-ui-design/SKILL.md), [`minimize-text`](../../.claude/skills/minimize-text/SKILL.md) và [`sloplint`](../../.claude/skills/sloplint/SKILL.md) để AI tạo types (`frontend/src/types/`), API client (`frontend/src/api/`), màn hình (`frontend/src/features/`), đảm bảo đủ 4 trạng thái (loading, thành công, lỗi validation, lỗi server), dùng component dùng chung (`Select`, `Icon`, `StatusBadge`), CSS variables ánh sáng duy nhất từ `global.css` và copy tiếng Việt chuẩn sản phẩm.

6. **Bước 6 — Verify trực tiếp trên trình duyệt thật & kiểm tra UI**
   - **Hoạt động:** Chạy backend (`:5225`) + Vite (`:5173`) với PostgreSQL/Redis/SeaweedFS thật; chạy [`verify-ui-in-browser`](../../.claude/skills/verify-ui-in-browser/SKILL.md) và [`check-responsive`](../../.claude/skills/check-responsive/SKILL.md) trên desktop (`1440px`, `1200px`) lẫn điện thoại cảm ứng (`390px`), kiểm tra `sloplint`, đối chiếu dữ liệu thực sự ghi vào PostgreSQL, đồng thời chạy `npm run lint`, `npm test`, `npm run build`.
   - **Ghi nhận lệch đặc tả:** Nếu quá trình triển khai BE/FE làm thay đổi luồng, thông báo hoặc quy tắc nghiệp vụ so với ticket/UC ban đầu, kích hoạt [`jira-deviation-note`](../../.claude/skills/jira-deviation-note/SKILL.md) để ghi chú ngay trên Jira cho BA.

7. **Bước 7 — Review độc lập (Subagent + Reviewer người thật trên GitHub PR)**
   - **Review bằng AI độc lập (read-only):** Trước khi mở PR, chạy 3 subagent chỉ đọc trong `.claude/agents/`: [`authz-reviewer`](../../.claude/agents/authz-reviewer.md) (soi lỗ hổng phân quyền & lộ dữ liệu Mật), [`docs-sync-reviewer`](../../.claude/agents/docs-sync-reviewer.md) (soi `docs/` có cập nhật cùng commit không), [`ef-migration-reviewer`](../../.claude/agents/ef-migration-reviewer.md) (soi migration, dữ liệu cá nhân/sinh trắc học Voice ID).
   - **Review của con người:** Đóng gói PR bằng [`ship-pr`](../../.claude/skills/ship-pr/SKILL.md), đẩy lên GitHub. CI ([ci.yml](../../.github/workflows/ci.yml)) tự chạy lại toàn bộ build/test/lint; Tech Lead / thành viên khác review chi tiết diff, yêu cầu sửa (`CHANGES_REQUESTED`) nếu phát hiện sai logic hoặc thiếu test trước khi `APPROVED` và merge vào `app`.

8. **Bước 8 — `BA Final Review` → QA độc lập → `Done`**
   - **BA Final Review:** Khi PR đã merge vào `app`, BA đọc các ghi chú lệch ở Jira, rà đối chiếu bằng [`doc-audit`](../../.claude/skills/doc-audit/SKILL.md), cập nhật đồng bộ Report 3 (DOCX nguồn → `scripts/sync_reports.py`), Report 4 (class/sequence/ERD), sổ bàn giao [docs/notes/ban-giao-ba-final-review/](../notes/ban-giao-ba-final-review/README.md), rồi comment xác nhận trên từng ticket và chuyển `BA Final Review` → `In Review` cho Tester theo [DEVELOPMENT_WORKFLOW.md §2.2](../DEVELOPMENT_WORKFLOW.md#22-closing-a-review-which-tickets-to-update).
   - **QA độc lập (`qa-ticket`):** Sau BA Final Review, Tester (hoặc QA agent dùng [`qa-ticket`](../../.claude/skills/qa-ticket/SKILL.md)) chuyển AC + BR thành bảng kiểm quyền `role × action` và kịch bản Playwright dưới [`tests/qa/plans/`](../../tests/qa/plans/), chạy [`tests/qa/run.mjs`](../../tests/qa/run.mjs) trên phiên trình duyệt sạch cho từng tiêu chí ở desktop và phone, **tự mắt kiểm tra từng ảnh chụp**, xuất `report.html` và dán kết quả `[qa-bot]` lên Jira. Nếu phát hiện lỗi thì mở bug, bản sửa đi lại qua PR và CI (Bước 7), rồi retest; kết quả tổng hợp lưu vào Report 5.x. QA Pass thì ticket mới được chuyển `Done`.

---

## 3. Ma trận phân vai Con người và AI ở từng bước

Quy ước: **A** (*Accountable* — chịu trách nhiệm cuối & quyết định), **R** (*Responsible* — con người trực tiếp thực thi), **R\*** (*AI-Assisted Drafting* — AI soạn/viết nháp theo ngữ cảnh và skill của nhóm, con người kiểm soát).

| Bước | Hoạt động chính | Ai quyết định (`A`) | Ai thực thi (`R` / `R*`) | Ai kiểm tra / Verify | Ai duyệt & chốt chuyển bước |
|---|---|---|---|---|---|
| **1. Đọc Requirement** | Phân tích Jira `SCRUM`, xác nhận phạm vi & AC | PO / BA (`KhanhPG`) | BA / Dev (`R`), AI tóm tắt đối chiếu (`R*`) | BA & Dev đối chiếu Report 3 / ADR | BA xác nhận đủ điều kiện vào Sprint |
| **2. Đặc tả cơ bản & API** | Viết UC sơ bộ, sequence diagram, hợp đồng `docs/03-api/`, `MSGnn` | Backend Lead (`LocHD`) / BA | BE (`R`) + AI soạn theo mẫu (`R*`) | `MessageCodeCatalogueTests`, Reviewer đọc PR | Tech Lead duyệt PR đặc tả / contract |
| **3. Code Backend** | Cài đặt Domain, Application, Infrastructure, Endpoint, Migration | Backend Lead (`LocHD`) | BE (`R`) + AI (`R*` theo `add-endpoint`) | Developer tự đọc & chạy thử local | Developer xác nhận hoàn thành nháp BE |
| **4. Test Backend & Kiến trúc** | Viết unit test, integration test trên Postgres/Redis thật | Test Lead (`HuyNT`) / BE Lead | BE (`R`) + AI / `integration-test-writer` (`R*`) | CI `dotnet build -warnaserror`, `ArchitectureTests`, `DatabaseModelTests` | CI xanh 100% test trước khi bàn giao FE |
| **5. Code Frontend** | Tạo types, `src/api/`, UI components, xử lý 4 state | Frontend Lead (`HaiTV`) | FE (`R`) + AI (`R*` theo `frontend-ui-design`, `minimize-text`) | `oxlint`, `npm test`, `npm run build` | Developer kiểm tra đủ luồng nghiệp vụ |
| **6. Verify trình duyệt** | Chạy app thật, test desktop & phone, `sloplint`, kiểm DB | Frontend Lead (`HaiTV`) | FE (`R`) + AI điều khiển Playwright (`R*`) | Người thật nhìn ảnh chụp, kiểm responsive `390px`–`1440px`, kiểm DB | Ghi note Jira (`jira-deviation-note`) nếu lệch spec |
| **7. Review độc lập PR** | Soi bảo mật, migration, đồng bộ docs & logic nghiệp vụ | Tech Lead (`HaiTV` / `LocHD`) | Subagents chỉ đọc (`authz`, `docs-sync`, `ef-migration`) + Reviewer người thật (`R`) | GitHub Actions CI + Reviewer kiểm tra từng nhánh lỗi / edge case | **Chỉ con người** được `APPROVED` & merge vào `app` |
| **8. BA Final Review & QA** | Đồng bộ Report 3/4 & Jira, rồi QA theo AC (`tests/qa/`), `[qa-bot]`, Report 5 | BA (`KhanhPG`) & Test Lead (`HuyNT`) | BA (`R`), Tester (`R`), AI chạy `doc-audit` / QA runner (`R*`) | BA đối chiếu code trên `origin/app`; Tester xem ảnh từng AC | BA chuyển `In Review` theo §2.2; Tester chốt QA Pass và chuyển `Done` |

---

## 4. Hệ thống Tài liệu Requirement & Ngữ cảnh đầu vào đưa cho AI

Trước khi giao bất kỳ task nào, AI agent được cấu hình tự động đọc hoặc được chỉ định đọc đúng tập tài liệu chuẩn của repo để tránh sinh code lệch kiến trúc hoặc sai nghiệp vụ:

| Tài liệu / Nguồn | Vai trò đầu vào cho AI | Đường dẫn chuẩn |
|---|---|---|
| **Hiến pháp vận hành AI** | Luật kiến trúc 4 tầng, bảo mật 403/404, quy tắc `MSGnn`, quy chuẩn CSS, không dùng CORS/hardcode URL | [AGENTS.md](../../AGENTS.md) |
| **Quy trình phát triển nhóm** | Đường ống BE → FE → BA Final Review → Tester, quy tắc ghi lệch lên Jira và đóng review | [DEVELOPMENT_WORKFLOW.md](../DEVELOPMENT_WORKFLOW.md) |
| **Danh mục & Đặc tả UC** | Phạm vi 15 Feature (`FE-01` → `FE-15`), đặc tả chi tiết các luồng Normal/AF/EX | [00-master-use-case-inventory.md](../01-requirements/00-master-use-case-inventory.md), [05-use-case-specifications.md](../01-requirements/05-use-case-specifications.md) |
| **Bộ Business Rules** | Toàn bộ luật nghiệp vụ (`BR-001`…) ràng buộc điều kiện và quyền hạn | [06-business-rules.md](../01-requirements/06-business-rules.md) |
| **Thiết kế DB & Kiến trúc** | Mô hình thực thể ERD, danh sách thứ cố tình không tạo bảng, quy chuẩn Clean Architecture | [02-erd.md](../02-design/02-erd.md), [11-quy-chuan-clean-architecture.md](../02-design/11-quy-chuan-clean-architecture.md) |
| **Hợp đồng API & Mã thông báo** | Request/Response, status code, danh mục mã `MSGnn` toàn dự án | [00-danh-muc-ma-thong-bao.md](../03-api/00-danh-muc-ma-thong-bao.md), [03-api/](../03-api/README.md) |
| **Nhật ký quyết định kiến trúc** | **102 ADR** ghi nhận mọi chốt kỹ thuật và thay đổi nghiệp vụ từ PO/nhóm | [05-decisions/README.md](../05-decisions/README.md) |
| **Nguồn yêu cầu Sprint** | Mô tả Use Case, tiêu chí chấp nhận (AC), comment lệch requirement từ BE/FE | Jira Project `SCRUM` (`https://sep490g116.atlassian.net`) |

---

## 5. Bộ Skills, Subagents và Prompt mẫu thực tế

Thay vì viết prompt tự do mỗi lần làm việc, nhóm chuẩn hóa các quy trình lặp lại thành **12 Skills** trong `.claude/skills/` (được đồng bộ sang `.agents/skills/` và kiểm tra tự động bằng [`SkillMirrorTests`](../../tests/TrustCabinet.Web.Tests/SkillMirrorTests.cs)) và **4 Subagents** chuyên trách trong `.claude/agents/`.

### 5.1. Danh sách 12 Skills đang sử dụng

| Skill | Giai đoạn dùng | Nhiệm vụ & Kiểm chứng cưỡng chế | Nguồn |
|---|---|---|---|
| `add-endpoint` | Bước 3–4 (BE + FE contract) | Thêm/sửa `/api/...` đủ 4 tầng Clean Architecture, bảo mật server-side, hằng số `MSGnn`, tests & docs | [SKILL.md](../../.claude/skills/add-endpoint/SKILL.md) |
| `add-migration` | Bước 3 (Schema DB) | Tạo EF Core migration đúng chuẩn code-first, giữ nguyên migration cũ, cập nhật `02-erd.md` | [SKILL.md](../../.claude/skills/add-migration/SKILL.md) |
| `frontend-ui-design` | Bước 5 (FE) | Thiết kế màn hình thống nhất (form, bảng, 4 trạng thái, `Select.tsx`, ổn định layout, copy tiếng Việt) | [SKILL.md](../../.claude/skills/frontend-ui-design/SKILL.md) |
| `minimize-text` | Bước 5 (FE) | Tinh gọn chữ trên màn hình kiểu AI-eCabinet: 1 dòng/hàng, chip/icon, chi tiết phụ đưa vào tooltip/`(i)` | [SKILL.md](../../.claude/skills/minimize-text/SKILL.md) |
| `sloplint` | Bước 5–6 (FE) | Quét DOM & mã nguồn bắt các dấu hiệu "AI slop" (gradient/glow thừa, KPI tile, side stripe, chữ hoa rải rác) | [SKILL.md](../../.claude/skills/sloplint/SKILL.md) |
| `verify-ui-in-browser` | Bước 6 (Verify UI) | Dựng app local, đăng nhập các vai trò seed, thao tác form/list thật, chụp ảnh, kiểm tra DB | [SKILL.md](../../.claude/skills/verify-ui-in-browser/SKILL.md) |
| `check-responsive` | Bước 6 (Verify UI) | Kiểm màn hình ở `390px` (phone/touch), `1200px`, `1440px`: không tràn ngang, nút chạm ≥ 40px | [SKILL.md](../../.claude/skills/check-responsive/SKILL.md) |
| `jira-deviation-note` | Bước 6–7 (Đồng bộ Jira) | Đối chiếu `git diff` với ticket/UC/BR, soạn comment chuẩn `[BE\|FE] Thay đổi so với ticket/UC` trình người duyệt trước khi post | [SKILL.md](../../.claude/skills/jira-deviation-note/SKILL.md) |
| `qa-ticket` | Bước 8 (QA sau BA Final Review) | Tách AC + bảng `role × action`, viết kịch bản Playwright vào `tests/qa/plans/`, đánh giá ảnh & xuất `[qa-bot]` | [SKILL.md](../../.claude/skills/qa-ticket/SKILL.md) |
| `doc-audit` | Bước 8 (BA Final Review) | Rà soát từng khẳng định, bảng, số liệu, sơ đồ trong tài liệu nộp đối chiếu code chạy thật | [SKILL.md](../../.claude/skills/doc-audit/SKILL.md) |
| `ship-pr` | Bước 7 (Mở PR) | Chạy toàn bộ check của CI, kiểm tra `docs/` đi cùng commit, soạn commit tiếng Việt & PR tiếng Anh | [SKILL.md](../../.claude/skills/ship-pr/SKILL.md) |
| `github-stacked-prs` | Bước 7 (PR phụ thuộc) | Xếp chồng & restack PR bằng `gh stack` khi có nhiều PR phụ thuộc nhau | [SKILL.md](../../.claude/skills/github-stacked-prs/SKILL.md) |

### 5.2. Danh sách 4 Subagents chuyên trách

| Subagent | Quyền công cụ | Vai trò kiểm chứng độc lập | Nguồn |
|---|---|---|---|
| `authz-reviewer` | Chỉ đọc (`Read, Grep, Glob`) | Kiểm tra phân quyền server-side, lọc dòng trong list endpoint, quy tắc `401`/`403`/`404`, chống lộ dữ liệu `"Mật"`, không lộ secret | [authz-reviewer.md](../../.claude/agents/authz-reviewer.md) |
| `docs-sync-reviewer` | Chỉ đọc + git read-only | Kiểm tra mọi thay đổi code (endpoint, `MSGnn`, migration, scope, ADR, thư mục mới) đã cập nhật `docs/` trong cùng commit chưa | [docs-sync-reviewer.md](../../.claude/agents/docs-sync-reviewer.md) |
| `ef-migration-reviewer` | Chỉ đọc + git read-only | Kiểm tra migration cũ bất biến, không drift `ModelSnapshot`, không `OrganizationId`, quy định dữ liệu cá nhân/biometric Voice ID (Luật 91/2025/QH15) | [ef-migration-reviewer.md](../../.claude/agents/ef-migration-reviewer.md) |
| `integration-test-writer` | Chỉ ghi trong `tests/` | Viết xUnit integration test cho endpoint mới/sửa trên PostgreSQL & Redis thật (`TrustCabinet.Web.Tests`), cấm sửa code production | [integration-test-writer.md](../../.claude/agents/integration-test-writer.md) |

### 5.3. Bốn mẫu Prompt thực tế nhóm sử dụng

#### Mẫu 1 — Giao AI triển khai Backend Endpoint & Test tích hợp

```text
Đọc `AGENTS.md`, `docs/DEVELOPMENT_WORKFLOW.md`, `docs/02-design/11-quy-chuan-clean-architecture.md`
và kích hoạt skill `add-endpoint`.
Nhiệm vụ: triển khai endpoint cho ticket SCRUM-33 (UC-72, UC-73, UC-74, UC-75) theo đặc tả trong
`docs/01-requirements/05-use-case-specifications.md` và hợp đồng `docs/03-api/17-du-thao-bien-ban.md`.
Yêu cầu:
1. Đặt toàn bộ business logic trong `Application/Summaries/MinutesService.cs`, endpoint ở `Web/Endpoints/MinutesEndpoints.cs` chỉ map HTTP và mã `MSGnn` (khai báo constant từ `docs/03-api/00-danh-muc-ma-thong-bao.md`).
2. Kiểm tra quyền phía server: người ngoài cuộc họp nhận 404, sai vai nhận 403 `MSG428`, xử lý xung đột cập nhật (409 `MSG401`) và trạng thái.
3. Gọi subagent `integration-test-writer` bổ sung integration tests chạy trên PostgreSQL thật cho happy path, phân quyền và race condition.
4. Chạy `dotnet build TrustCabinet.sln -warnaserror` và `dotnet test TrustCabinet.sln` rồi báo cáo kết quả thực tế.
```

#### Mẫu 2 — Giao AI triển khai Frontend & Verify trên trình duyệt thật

```text
Đọc `AGENTS.md` và dùng lần lượt 5 skills: `frontend-ui-design`, `minimize-text`, `sloplint`,
`verify-ui-in-browser` và `check-responsive`.
Nhiệm vụ: tích hợp màn hình "Tìm giờ họp" và hộp thoại "Tạo cuộc họp nháp" (FE-15, SCRUM-137) dùng API
trong `frontend/src/api/`, types trong `frontend/src/types/`.
Yêu cầu:
1. Đủ 4 trạng thái (loading, có khung giờ, lỗi validation `MSG277`, lỗi server); dropdown chọn vai trò dùng `components/Select.tsx`, giữ đúng CSS tokens trong `global.css`.
2. Khởi chạy stack local, đăng nhập bằng tài khoản Organizer seed, tạo nháp có đổi Chủ toạ sang người khác, chụp ảnh ở desktop (1440px, 1200px) và điện thoại (390px) để tự kiểm tra không tràn ngang và không mất nút.
3. Chạy `npm run lint`, `npm test`, `npm run build` và `sloplint` trước khi báo xong.
```

#### Mẫu 3 — Chạy Subagent Review độc lập trước khi mở PR

```text
Trước khi dùng skill `ship-pr` mở PR từ nhánh hiện tại vào `app`, hãy chạy song song 3 subagents chỉ đọc:
1. `authz-reviewer`: rà soát toàn bộ endpoint trong `git diff origin/app...HEAD` về kiểm tra quyền, lọc list server-side và nguy cơ rò rỉ cuộc họp/tài liệu Mật.
2. `docs-sync-reviewer`: đối chiếu `git diff` xem `docs/03-api/`, `00-danh-muc-ma-thong-bao.md`, `02-erd.md` và ADR đã cập nhật khớp code chưa.
3. `ef-migration-reviewer`: nếu có thay đổi entity/migration, kiểm tra tính bất biến của migration cũ và tuân thủ `02-erd.md`.
Chỉ liệt kê lỗi theo mức độ kèm file:line và lý do; không tự ý sửa code khi chưa báo cáo.
```

#### Mẫu 4 — QA độc lập theo Ticket & xuất bằng chứng `[qa-bot]`

```text
Kích hoạt skill `qa-ticket` để kiểm thử độc lập ticket SCRUM-xxx trên bản build local đang chạy từ `app`.
1. Đọc mô tả ticket, UC Specification và Business Rules liên quan; lập danh sách AC kiểm được và bảng ma trận quyền `role × action`.
2. Viết kịch bản Playwright vào `tests/qa/plans/` theo mẫu `smoke.mjs`, chạy `node tests/qa/run.mjs plans/<ticket>.mjs` trên cả desktop và mobile.
3. Mở từng ảnh chụp trong `tests/qa/out/` bằng `read_file` để tự kiểm chứng trực quan (chữ, số liệu, toast, bảng); nếu có bất kỳ lỗi hiển thị hoặc sai nghiệp vụ, gắn FAIL.
4. Trình bày nháp báo cáo `[qa-bot]` kèm ảnh bằng chứng để mình duyệt trước khi post lên Jira.
```

---

## 6. Bằng chứng Verify & 3 Ticket tiêu biểu (Real Evidence)

### 6.1. Hệ thống bằng chứng kiểm chứng lưu trong repo & GitHub

| Lớp kiểm chứng | Công cụ / Quy trình | Bằng chứng lưu trữ thật |
|---|---|---|
| **1. Build & Compiler strict** | GitHub Actions (`dotnet build TrustCabinet.sln -warnaserror`, `oxlint`, `npm run build`, `unittest` cho speech worker) | [ci.yml](../../.github/workflows/ci.yml) — ví dụ các run xanh trên GitHub Actions: [`47836339633`](https://github.com/callmehai/FU-FA26-G116/actions/runs/47836339633), [`47776121477`](https://github.com/callmehai/FU-FA26-G116/actions/runs/47776121477), [`47744689480`](https://github.com/callmehai/FU-FA26-G116/actions/runs/47744689480) |
| **2. Tests kiến trúc & tính nhất quán** | xUnit chạy trên PostgreSQL 17 + Redis 8 thật; kiểm tra hướng phụ thuộc 4 project, catalogue `MSGnn`, schema EF và bản sao skill | [`ArchitectureTests.cs`](../../tests/TrustCabinet.Web.Tests/ArchitectureTests.cs), [`MessageCodeCatalogueTests.cs`](../../tests/TrustCabinet.Web.Tests/MessageCodeCatalogueTests.cs), [`DatabaseModelTests.cs`](../../tests/TrustCabinet.Web.Tests/DatabaseModelTests.cs), [`SkillMirrorTests.cs`](../../tests/TrustCabinet.Web.Tests/SkillMirrorTests.cs) |
| **3. PR Review độc lập** | Lead / Reviewer đọc diff, chạy local, gắn `CHANGES_REQUESTED` bắt lỗi thật rồi mới `APPROVED` | Lịch sử PR trên `github.com/callmehai/FU-FA26-G116/pulls`; Report 2 §I.5 ghi nhận **167 Review Defects** được bắt trước khi test |
| **4. QA Automation & Visual Proof** | Bộ chạy Playwright độc lập mỗi tiêu chí một phiên sạch (desktop + phone) | [tests/qa/README.md](../../tests/qa/README.md), 30 file trong [tests/qa/plans/](../../tests/qa/plans/), 17 ảnh mẫu trong [slides-test/README.md](../08-reports/evidence/slides-test/README.md) |
| **5. Report 5 & Comment `[qa-bot]`** | Tổng hợp kết quả Round 1 & Round 2, link thư mục ảnh Drive và `[qa-bot]` trên Jira | [test-reports/README.md](../08-reports/test-reports/README.md) (trên `app` tại `65a059e6`: `5.1` 623 UTC, `5.2` 558 UI, `5.2.2` 823 API, `5.3` 57 System FR, `5.4` 41 NFR; Round 1 có 9 UTC và 4 case API `Failed`, mở bug `SCRUM-284`) |

---

### 6.2. Ba Case Study tiêu biểu minh họa đầy đủ vòng đời Người + AI

#### Case Study 1 — `SCRUM-33` (FE-12: Trình duyệt, duyệt ban hành, trả lại và đính chính biên bản)

1. **Bước 1–2 (Đặc tả & Review đặc tả trước khi code):**
   - Nhánh đặc tả mở tại [PR #279](https://github.com/callmehai/FU-FA26-G116/pull/279). Reviewer người thật (`callmehai`) gắn **`CHANGES_REQUESTED`** bắt 7 lỗi đặc tả: Q2 PO đã chốt nhưng vẫn ghi là câu hỏi mở; UC-58 mở quyền tải biên bản cho mọi người đọc, trái hợp đồng `MSG397`; §6 API không ghi `history` phải lọc theo quyền trên server và chưa có đường đọc bản `Superseded`; UC-83 EX-2/EX-3 trùng điều kiện; UC-61/64/65 ghi `403` cho mọi người trong khi sequence dùng đúng luật `403`/`404`; UC-59/BR-413 chưa có mã cho trường hợp không tạo lại bản đính chính; và UC-65 thiếu EX `MSG401` cho bản cũ. Sau khi sửa ở commit `5505d08d`, PR mới được `APPROVED`.
2. **Bước 3–7 (AI + Dev code BE/FE/Migration & Review chặt trước merge):**
   - Triển khai code + migration tại [PR #297](https://github.com/callmehai/FU-FA26-G116/pull/297). Reviewer (`callmehai`) chạy kiểm tra local (kể cả kịch bản race condition 2 Chủ tọa duyệt cùng lúc → `409/MSG429`, lưu đua gửi duyệt, 2 bản đính chính song song → `MSG434`) rồi gắn **`CHANGES_REQUESTED`** vì hai việc chặn merge: xung đột dòng "Mã tiếp theo" trong danh mục mã (PR #299 đã lấy `MSG463`–`MSG466`, nên phải rebase và giữ `MSG467`) và CI chưa chạy lần nào trên PR có migration. Hai warning `set-state-in-effect` ở `MinutesPanel.tsx` chỉ là góp ý không chặn. Sau khi rebase ở `fffdbd5c`, CI xanh và PR được `APPROVED`.
3. **Bước 8 (BA Final Review, QA & tiến hóa nghiệp vụ):**
   - Kịch bản kiểm thử lưu tại [`tests/qa/plans/fe-12.mjs`](../../tests/qa/plans/fe-12.mjs) và [`tests/qa/plans/sys-wf04.mjs`](../../tests/qa/plans/sys-wf04.mjs) (bằng chứng ảnh Drive ghi trong [WF-04.json](../08-reports/test-reports/cases/system/WF-04.json)).
   - BA Final Review đồng bộ Report 3, 7 sequence diagram, class diagram FE-12 tại [PR #321](https://github.com/callmehai/FU-FA26-G116/pull/321) và sổ bàn giao [41-pr297-scrum-33-duyet-ban-hanh-bien-ban.md](../notes/ban-giao-ba-final-review/41-pr297-scrum-33-duyet-ban-hanh-bien-ban.md).
   - Sau đó khi PO cập nhật quy tắc "Chủ toạ tự sửa biên bản sau cùng thì tự ban hành luôn", nhóm ghi lại thành [ADR-0101](../05-decisions/0101-chu-toa-tu-sua-bien-ban-thi-duyet-luon.md) và triển khai tại [PR #613](https://github.com/callmehai/FU-FA26-G116/pull/613).
   - Review sau PR #613 chỉ ra điều kiện "người viết sau cùng" vô nghĩa (Chủ toạ bấm Lưu một lần không đổi gì là đạt), nên PO chốt lại ngày 12/12/2026: Chủ toạ ban hành bất cứ lúc nào sau khi họp kết thúc và bỏ cột lưu người sửa sau cùng — [ADR-0106](../05-decisions/0106-chu-toa-ban-hanh-bien-ban-sau-hop.md) thay ADR-0101.

#### Case Study 2 — `SCRUM-142` & `SCRUM-137` (FE-15: Chia sẻ lịch làm việc & Tìm giờ họp)

1. **Bước 1–2 (Đặc tả & Wireframe):**
   - Đặc tả sơ bộ và 8 sequence diagram ở [PR #282](https://github.com/callmehai/FU-FA26-G116/pull/282) bị Reviewer (`callmehai`) gắn **`CHANGES_REQUESTED`** chỉ ra 5 lỗi: `BR-419` nhắc tới tính năng uỷ quyền đã bỏ, `UC-12c` tự mâu thuẫn với POST-4, thiếu BR giới hạn khoảng ngày chia sẻ, và chiều cặp chia sẻ `BR-423` chưa rõ — sửa xong mới được `APPROVED`. Wireframe v12 chốt tại [PR #337](https://github.com/callmehai/FU-FA26-G116/pull/337).
2. **Bước 3–7 (Review bắt lỗi logic mà AI dễ bỏ sót):**
   - Khi code BE tại [PR #315](https://github.com/callmehai/FU-FA26-G116/pull/315), Reviewer (`callmehai`) gắn **`CHANGES_REQUESTED`** phát hiện **lỗi nghiệp vụ nghiêm trọng** trong `CalendarShareStopper.cs:22-27`: câu SQL chỉ lọc `status = 'Effective'` mà thiếu điều kiện `end_date >= today`, khiến việc vô hiệu hóa tài khoản làm dừng nhầm cả các chia sẻ lịch đã hết hạn từ trước và gửi thông báo sai. Tác giả sửa SQL theo giờ Việt Nam, bổ sung test `CalendarShareStopTests` cho cả hai chiều rồi mới được `APPROVED` (`74ccb61a`).
3. **Bước 8 (BA Final Review & QA):**
   - BA Final Review hoàn tất ở [PR #322](https://github.com/callmehai/FU-FA26-G116/pull/322); test tích hợp lưu ở `tests/TrustCabinet.Web.Tests/CalendarSharing/SlotDraftEndpointTests.cs`, QA plan ở [`tests/qa/plans/fe-15.mjs`](../../tests/qa/plans/fe-15.mjs), và bổ sung chọn mức độ mật có chú thích ở [PR #606](https://github.com/callmehai/FU-FA26-G116/pull/606).

#### Case Study 3 — `SCRUM-284` & `SCRUM-204` (Kiểm chứng chéo đầu ra AI trong sửa lỗi & làm báo cáo test)

1. **Phát hiện lỗi thật từ QA & Unit Test:** Trong Round 1 của Report 5, 9 UTC ở `RoomTake.DeleteTake` và 4 case API (`TRANS_API_IT15`, `IT45`–`IT47` cũ) bị đánh **`Failed`** (`SCRUM-284`) do cắt lệch mốc thời gian/từ khi xóa một lượt ghi âm mic phòng.
2. **Sửa lỗi kèm test hồi quy (`PR #583`):** Nhóm sửa logic cắt lượt và bổ sung test hồi quy tại [PR #583](https://github.com/callmehai/FU-FA26-G116/pull/583) và [`RoomTakeEndpointTests.cs`](../../tests/TrustCabinet.Web.Tests/Recordings/RoomTakeEndpointTests.cs).
3. **Con người chặn ngược kết quả AI tổng hợp báo cáo (`PR #617`):** Khi chạy lại Round 2 (`SCRUM-204`) ở [PR #617](https://github.com/callmehai/FU-FA26-G116/pull/617) (commit có `Co-Authored-By:` của AI), thành viên `khanh-clumsy` review độc lập và gắn **`CHANGES_REQUESTED`** vì phát hiện: (a) công thức sheet `Test Statistics` trong `Report5.2.2` vẫn trỏ Round 1 nên hiện `4 Failed` dù thực tế đã pass; (b) 11 case API còn trống cột Round 2, và `Minutes.Approve/UTC005` thiếu `round2` khiến `Statistics` 5.1 ra `99.84%` thay vì `100%`; (c) 6 tham chiếu ID ở `WF-04.json` bị lệch sau khi chèn case mới. PR #617 chỉ được chính reviewer đó approve và merge ngày 08/12/2026, sau khi đã sửa cả ba điểm. Đây là bằng chứng trực tiếp cho thấy nhóm **không nhận nguyên văn output của AI** mà luôn đối chiếu số liệu và công thức trước khi merge.

---

## 7. Gợi ý trích xuất sang Report 2 và Slide bảo vệ (`SCRUM-216`)

- **Report 2 (`SCRUM-289`):** Xem [Report-2_Project_Management_Plan.md](../08-reports/Report-2_Project_Management_Plan.md) (mục `I.2`, `I.4`, `I.5`, `I.6`, `II.2.7`, `II.4` RACI cột `AI (R*)`, `II.6.3`) — tổng hợp rõ các hạng mục AI tham gia tạo nháp và **155 person-days** nỗ lực của con người dành cho kiểm chứng (verify).
- **Slide bảo vệ (`SCRUM-216`):** Có thể đưa trực tiếp 3 slide từ tài liệu này:
  1. **Quy trình 8 bước & Sơ đồ AI Workflow:** dùng ảnh [ai-workflow.png](ai-workflow.png).
  2. **Cách kiểm soát AI (Inputs + Skills + Subagents + Human Gate):** trích Mục 3, Mục 4 và Mục 5.
  3. **Bằng chứng kiểm chứng thực tế:** số liệu `1.388` commit (`393` commit, 28%, có AI đồng tác giả), `41` PR bị trả về `CHANGES_REQUESTED`, `167` Review Defects được chặn trước test, `102` ADR, `30` QA Playwright plans, kèm case study `PR #315` (`CalendarShareStopper`) hoặc `PR #617`.

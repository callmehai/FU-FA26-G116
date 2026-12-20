# Kịch bản thuyết trình phần PMP (Report 2) và thuyết minh Use Case Diagram

> **Dùng cho:** buổi bảo vệ, phần *Project Management Plan* của deck Canva SEP490-G116 (slide 16 -> 24) và phần thuyết minh
> *Use Case Diagram* khi hội đồng hỏi hoặc khi chuyển sang phần yêu cầu.
> **Nguồn số liệu:** [Report 2](../08-reports/Report-2_Project_Management_Plan.md), [Quy trình sử dụng AI](../17-ai-workflow/01-quy-trinh-su-dung-ai.md),
> [Master Use Case Inventory](../01-requirements/00-master-use-case-inventory.md), [UC Diagram theo actor](../14-uc-diagram/README.md),
> [DEVELOPMENT_WORKFLOW](../DEVELOPMENT_WORKFLOW.md). Số trang theo số in trên slide.
> **Cách đọc:** chữ thường là lời nói; **[Chuyển slide]** là lúc bấm; *chữ nghiêng* là ghi chú cho người nói, không đọc ra.
> **Tổng thời lượng phần A:** khoảng 7 phút (đã rút gọn Project Tools, đào sâu AI Development Flow, AI Skills & Subagents, và Capacity Planning). Phần B (UC Diagram) khoảng 3-4 phút nếu trình bày đủ, 1 phút nếu rút gọn.

---

# PHẦN A — PROJECT MANAGEMENT PLAN

## Slide 16 — Mở đầu phần PMP (khoảng 20 giây)

"Sau phần giới thiệu, em xin trình bày kế hoạch quản lý dự án, tức Report 2. Phần này trả lời bốn câu hỏi:
nhóm làm theo quy trình và lịch nào, dùng công cụ gì, vận hành AI Development Workflow cùng Capacity Planning ra sao,
và bảo đảm chất lượng, quản lý công việc bằng cách nào."

*Ba ý chính nhắc hội đồng: (1) mô hình lặp và lịch 15 tuần, (2) AI Development Workflow và Capacity Planning, (3) chất lượng và quản lý công việc trên Jira.*

## Slide 17 — Quy trình: Iterative Incremental (khoảng 50 giây)

"Nhóm chọn **mô hình lặp tăng dần**, và **lập kế hoạch triển khai theo từng chức năng** thay vì chia cứng thành các pha tuần tự cho cả hệ thống.
Ở mức tổng thể 15 tuần, dự án có một tuần lập kế hoạch ban đầu, giai đoạn phát triển tăng dần theo từng nhóm chức năng,
và hai tuần cuối để triển khai, nghiệm thu và bàn giao.

Bên trong giai đoạn phát triển, nhóm làm **cuốn chiếu theo từng chức năng (Use Case)** chứ không đợi xong hết một bước cho cả vòng mới sang bước tiếp theo:
chức năng nào chốt xong yêu cầu trên Jira là backend thiết kế cơ bản và cài đặt ngay, frontend tích hợp ngay khi có API, tester kiểm thử ngay khi chạy được,
rồi BA rà soát đối chiếu tài liệu với bản chạy thực tế. Cuối mỗi mốc, nhóm đều có bản chạy được để Product Owner xem và phản hồi.

Nhóm chọn cách làm này vì hai lý do. Thứ nhất, có những phần kỹ thuật chưa chắc chắn, như phòng họp trực tuyến và nhận diện người nói tiếng Việt,
không thể ước lượng đúng ngay từ đầu, nên cần làm sớm và kiểm chứng bằng bản chạy được. Thứ hai, yêu cầu được chốt dần
theo từng chức năng, nên lập kế hoạch và hoàn thiện từng chức năng giúp sửa thiết kế sớm khi chi phí còn thấp."

*Nếu bị hỏi vì sao không Waterfall: yêu cầu chốt dần theo từng chức năng và có rủi ro kỹ thuật cao ở phòng họp, AI.*
*Ghi chú nếu trên slide vẫn hiện khung 6 vòng lặp từ Report 2: giải thích 6 vòng đó là các mốc gom nhóm tính năng để theo dõi tiến độ tổng thể, còn cách vận hành thực tế của nhóm là lập kế hoạch và làm cuốn chiếu theo từng chức năng.*

## Slide 18 — Lịch 15 tuần (khoảng 60 giây)

"Đây là lịch từ 14/9 đến 27/12/2026, tổng cộng 15 tuần và 7 giai đoạn.

Thứ tự đi **từ nền tảng đến phần khó rồi đến phần quản trị**. Vòng một là đăng nhập và phân quyền, vì mọi tính năng sau đều dựa vào đó.
Vòng hai là cuộc họp, chương trình, thành phần, tài liệu và thông báo. Vòng ba là ghi âm, gỡ băng, nhận diện người nói và dự thảo AI.
Vòng bốn dành riêng cho phòng họp trực tuyến. Vòng năm là biểu quyết và biên bản. Vòng sáu là báo cáo và lịch làm việc.
Hai tuần cuối là nghiệm thu, sửa lỗi và đóng dự án.

Nhóm cố ý đưa hai phần rủi ro cao nhất, âm thanh và phòng họp, vào giữa lịch để còn thời gian xử lý nếu có vấn đề."

*Số nhớ: 15 tuần, 7 giai đoạn, 6 vòng, 375 pd tổng, đệm 75 pd, giao việc 300 pd; 20 pd cho tuần lập kế hoạch, 40 pd mỗi vòng và giai đoạn triển khai.*

## Slide 19 — Công cụ (khoảng 15 giây)

"Về công cụ, hệ thống sử dụng bộ công cụ này để phát triển trên .NET và React, quản lý dự án trên Jira,
quản lý mã nguồn và CI/CD trên GitHub, lưu trữ tài liệu trên Google Drive và triển khai bằng Docker trên AWS Lightsail."

**[Chuyển slide ngay sang AI Development Flow]**

*Nếu hỏi vì sao Lightsail: đơn giản, chi phí thấp, dự án không có ngân sách riêng, một server thử nghiệm là đủ.*

## Slide 20 — AI Development Flow (khoảng 40 giây)

"Với AI Development Flow, nguyên tắc của nhóm rất rõ ràng: **con người quyết định và chịu trách nhiệm**, còn AI chỉ hỗ trợ viết nháp
dựa trên đặc tả, kiến trúc và hợp đồng API đã thống nhất - mọi đầu ra đều phải qua kiểm thử tự động, review và QA trước khi merge.

Theo sơ đồ 4 làn bên trái, mỗi ticket Jira đi qua **4 chặng khép kín**:

- **Chặng 1 - Spec & API:** chốt yêu cầu trên Jira, đặc tả Use Case cơ bản và hợp đồng API trước.
- **Chặng 2 - Backend & CI:** Dev cùng AI làm Backend và viết test, bắt buộc pass build và xUnit trên CI.
- **Chặng 3 - Frontend & UI:** làm Frontend và kiểm tra trực tiếp trên trình duyệt thật ở cả máy tính lẫn điện thoại.
- **Chặng 4 - Review & QA:** review độc lập trên GitHub PR, BA đối chiếu lại tài liệu và Tester QA pass hết mới chốt `Done`."

*Chỉ tay vào 4 cột của sơ đồ bên trái khi nói 4 chặng; không cần đọc chữ nhỏ trong từng ô. Chốt ý: AI không tự merge và không tự chốt Done.*

## Slide 21 — AI Skills & Subagents (khoảng 45 giây)

"Thay vì prompt tự do, nhóm đóng gói quy chuẩn dự án thành **12 project skill** và **4 subagent** lưu trực tiếp trong repo,
được kiểm tra đồng bộ tự động bằng `SkillMirrorTests`. Khi thuyết trình mình nói theo 4 nhóm:

- **Backend & DB (2 skills):** `add-endpoint` và `add-migration`, giữ chuẩn Clean Architecture 4 tầng, phân quyền phía server và mã lỗi `MSGnn`.
- **Frontend & UI (5 skills):** `frontend-ui-design`, `minimize-text`, `sloplint`, `verify-ui-in-browser` và `check-responsive`, để đồng nhất giao diện, giảm chữ thừa, chống giao diện kiểu AI và kiểm tra tốt ở màn hình điện thoại 390px.
- **Delivery & QA (5 skills):** `jira-deviation-note`, `ship-pr`, `github-stacked-prs`, `qa-ticket` và `doc-audit`, để ghi chú lệch lên Jira, mở PR sạch, chạy Playwright QA và đối chiếu báo cáo với code.
- **Review Subagents (4 agents):** 3 subagent chỉ đọc (`authz-reviewer`, `docs-sync-reviewer`, `ef-migration-reviewer`) soi lỗi trước khi mở PR, cùng `integration-test-writer` chuyên viết integration test trên PostgreSQL thật."

*Không cần đọc thuộc lòng hết 16 tên tiếng Anh khi đứng trước hội đồng; chỉ cần nêu số lượng từng nhóm và 1-2 ví dụ tiêu biểu (như `sloplint`, `qa-ticket`, `authz-reviewer`).*

## Slide 22 — Capacity Planning (khoảng 40 giây)

"Về **Capacity Planning**: 5 thành viên trong 15 tuần có tổng **375 người-ngày**. Nhóm giữ **20% dự phòng** (75 người-ngày)
cho họp hành, sửa lỗi sau review và lịch học môn khác; công suất cam kết thực tế là **300 người-ngày**
(113 triển khai tính năng, 91 kiểm thử và ổn định, 58 yêu cầu và thiết kế, 38 tài liệu và PMP).

Điểm đáng chú ý là **hơn một nửa công suất thực tế - 155 trên 300 người-ngày (52%)** - được dành cho kiểm định và review của con người.

Dữ liệu thật từ Git và GitHub cho thấy: **28% số commit** trên nhánh `app` có AI đồng tác giả (393 trên 1.388 commit),
**161 trên 568 PR** có AI hỗ trợ (trong đó 41 PR bị trả về sửa trước khi duyệt), **167 lỗi** được chặn ngay từ khâu review trước khi test,
cùng **30 kịch bản kiểm thử tự động Playwright QA**.

Chốt lại: **AI giúp tăng tốc khâu nháp, còn con người chịu trách nhiệm 100% chất lượng đầu ra.**"

*Chỉ vào 3 ô số to ở hàng trên (`375 -> 300 -> 155 pds / 52%`), sau đó đọc câu chốt trong khung xanh dưới cùng.*

## Slide 23 — Quản lý chất lượng (khoảng 50 giây)

"Chất lượng được kiểm soát qua **sáu bước**, theo thứ tự.

Bước một, **yêu cầu rõ ràng**: mỗi Use Case có tiêu chí chấp nhận ghi trên Jira trước khi làm.
Bước hai, **thực hiện**: backend và frontend cùng tích hợp Use Case.
Bước ba, **review**: có người xem lại thay đổi trước khi merge.
Bước bốn, **kiểm thử**: tester kiểm tra luồng chính, các trường hợp biên và lỗi quan trọng.
Bước năm, **kiểm thử lại**: lỗi đã sửa được kiểm tra lại.
Bước sáu, **hoàn thành**: chỉ khi tài liệu, test và Jira đều xong.

Một Use Case chưa đủ cả ba thứ đó thì chưa được tính là Done."

*Mục tiêu đã đặt trong Report 2: độ phủ unit test từ 70% trở lên (thực tế 72%), hoàn thành yêu cầu từ 90% (thực tế 93%).*

## Slide 24 — Quản lý công việc (khoảng 45 giây)

"Nhóm quản lý công việc trên Jira: mỗi Use Case là một ticket, đi qua sáu trạng thái: To Do, Business Analyst, Backend, Frontend, Testing, rồi Done.
Hai ảnh bên dưới là danh sách task và bảng tổng hợp thật trên Jira của nhóm.

Trên luồng có các mũi tên quay lại: khi kiểm thử phát hiện lỗi hoặc thấy yêu cầu chưa rõ, ticket được trả về đúng vai trò phụ trách (Frontend, Backend hoặc BA) để sửa rồi kiểm thử lại.

Tester là người xác nhận cuối cùng trước khi chuyển sang Done. Cách làm này giúp nhóm bám sát tiến độ và rõ trách nhiệm của từng vai trò."

**[Kết phần A — chuyển sang yêu cầu hoặc phần tiếp theo]**
"Đó là kế hoạch quản lý dự án. Tiếp theo, em xin trình bày phạm vi chức năng thông qua các Use Case Diagram."

---

# PHẦN B — THUYẾT MINH USE CASE DIAGRAM

> Dùng khi chuyển sang phần yêu cầu (Report 3 §I.4.3) hoặc khi hội đồng hỏi "phạm vi chức năng gồm những gì".
> Sơ đồ nằm ở [docs/14-uc-diagram](../14-uc-diagram/README.md): một file `trustcabinet-use-cases.drawio`, **mỗi actor một trang**, PNG xuất từ từng trang.
> Trong RACI của Report 2, "Use case diagram và main workflow" do BA (KhanhPG) chịu trách nhiệm chính.

## B1. Giới thiệu chung (khoảng 60 giây)

"Hệ thống có **15 tính năng, từ FE-01 đến FE-15**, được đặc tả thành **81 Use Case** (UC-01 đến UC-81). Các thao tác nhỏ cùng một màn hình
đã được gộp thành một Use Case, ví dụ *Quản lý tài khoản* gồm tạo, cập nhật và vô hiệu hóa.

Nhóm vẽ **mỗi actor một sơ đồ**, để người đọc thấy ngay actor đó làm được gì, thay vì một hình lớn rối.
Có **bảy actor là người**: System Admin, Member, Approver, Chair, Secretary, Participant và Guest.
Và **hai actor hệ thống bên ngoài**: OAuth Provider cho đăng nhập Google, và Resend Email để gửi thư.
Gỡ băng, Voice ID, phòng họp LiveKit, cơ sở dữ liệu và kho tệp đều chạy trong hệ thống của nhóm nên **không** vẽ là actor.

Có hai điểm cần nói rõ về cách đọc. Thứ nhất, **Chair và Secretary là vai trò trong cuộc họp**, kế thừa từ Participant. Còn Approver và System Admin
kế thừa Member, vì cả hai đều có quyền tạo cuộc họp. Thứ hai, nhóm dùng quan hệ `extend` rất chặt: chỉ còn **bảy** quan hệ, và nhóm không dùng `include` chỉ vì cần đăng nhập.
Các thao tác chỉ tình cờ bắt đầu từ một màn hình, như sửa hay gửi duyệt, đều được nối thẳng với actor."

*Ghi chú thiết kế: nhãn trên hình là tên tiếng Anh của UC gộp, không ghi số UC; tra số ở inventory. Mỗi trang vẽ actor hai lần (trái và phải khung hệ thống) cho ảnh gần vuông.*

## B2. Từng sơ đồ theo actor (mỗi actor 20–30 giây)

**1. System Admin** — *quản trị hệ thống (FE-01, FE-02, FE-03, FE-07)*
"Quản trị viên quản lý tài khoản: xem, tạo, cập nhật, vô hiệu hóa, đặt lại mật khẩu và gán vai trò hệ thống. Quản lý vai trò và quyền:
xem ma trận, cấu hình quyền, tạo và xóa vai trò. Xem nhật ký kiểm toán. Ngoài ra là xem kho tài liệu của tài khoản đã vô hiệu hóa (chỉ đọc, mỗi lần đọc đều ghi nhật ký),
và thu giọng mẫu hộ người khác khi có quyền. Vai trò Quản trị mặc định cũng được tạo cuộc họp nên làm được việc của Member."

**2. Member** — *người tổ chức cuộc họp (FE-04, FE-06, FE-15)*
"Member tạo cuộc họp, cập nhật hoặc dời lịch, gửi duyệt, công bố và hủy cuộc họp. Thêm và quản lý thành phần tham dự, kể cả mời khách ngoài.
Với lịch làm việc, Member quản lý chia sẻ lịch và tìm giờ họp phù hợp."

**3. Approver** — *phê duyệt viên (FE-04)*
"Approver duyệt hoặc từ chối yêu cầu duyệt cuộc họp được giao cho mình, **trừ cuộc họp do chính mình tạo**, để bảo đảm có người duyệt độc lập.
Vai trò này cũng tạo được cuộc họp như Member."

**4. Chair** — *chủ tọa (FE-04 đến FE-12)*
"Chair điều hành cuộc họp: bắt đầu, kết thúc, đặt và hoàn thành mục nghị sự, ghi kết luận, chuyển quyền chủ tọa cho người khác.
Trong phòng họp, Chair điều phối, ví dụ tắt mic người khác và mời người giơ tay phát biểu.
Về biểu quyết, Chair tạo, mở, đóng và ghi kết luận. Về biên bản, Chair **duyệt và ban hành hoặc trả lại có lý do**. Đây là chỗ chốt trách nhiệm: biên bản được ban hành bởi Chair, không qua chữ ký số."

**5. Secretary** — *thư ký (FE-05 đến FE-12)*
"Secretary là actor có nhiều Use Case nhất vì làm phần nghiệp vụ nặng. Thư ký quản lý mục nghị sự, thành phần, điểm danh, tài liệu cuộc họp và ghi chú thời gian thực.
Về âm thanh, thư ký ghi âm phòng họp hoặc tải tệp audio, chạy gỡ băng, sửa bản gỡ băng và gán người nói.
Về dự thảo, thư ký sinh và chỉnh tóm tắt, sinh và chỉnh biên bản nháp, rồi **gửi duyệt cho Chair**."

**6. Participant** — *người dự họp (FE-06, FE-07, FE-08, FE-11, FE-12)*
"Participant phản hồi lời mời, xem chương trình và thành phần, xem và bình luận tài liệu, vào phòng họp, dùng micro, camera, chat, giơ tay xin phát biểu.
Khi có biểu quyết, người dự xác nhận đã đọc tài liệu rồi bỏ phiếu. Sau họp, người dự xem biên bản đã ban hành. Quản lý câu nói đã ghi của mình
là `extend` của việc vào phòng họp."

**7. Guest** — *khách ngoài, không có tài khoản*
"Guest chỉ truy cập **đúng một cuộc họp** qua thư mời và mã xác minh email (UC-04). Khách không có tài khoản, nên không có kho tài liệu cá nhân hay thông báo riêng.
Phạm vi cụ thể của khách trong phòng họp: xem trang đúng sơ đồ Guest trong file draw.io trước khi nói."

*Sơ đồ "System Overview" (actor nối với gói Feature thay vì từng UC) vẫn còn trong file draw.io nhưng đã bỏ khỏi Report 3 §I.4.3 từ 26/11/2026, nên không dùng khi bảo vệ trừ khi cần minh họa nhanh.*

## B3. Bảy quan hệ `extend` (nhắc nếu hội đồng hỏi về UML)

| UC mở rộng | UC nền | Ý nghĩa |
|---|---|---|
| Keep Meeting in a Floating Window | Join Meeting Room | Giữ phòng họp trong cửa sổ nổi khi đang ở trong phòng |
| Register to Speak | Join Meeting Room | Giơ tay xin phát biểu, chủ tọa mời theo lượt |
| Manage My Recorded Speech | Join Meeting Room; View & Play Meeting Recordings | Quản lý câu nói đã ghi của chính mình |
| Comment on Meeting Document | View Meeting Documents | Bình luận khi đang xem tài liệu |
| View Participant Response Status | View Meeting Participants | Thêm nhãn phản hồi vào danh sách đang xem |
| Mark Notifications as Read | View Notifications | Đánh dấu đã đọc khi đang xem thông báo |

*Bảng liệt kê 6 dòng nhưng đủ 7 quan hệ, vì Manage My Recorded Speech mở rộng hai UC nền.*

## B4. Câu hỏi hội đồng có thể hỏi về UC Diagram

- **Vì sao Chair và Secretary khác Participant?** Vì họ là vai trò trong cuộc họp; vai trò hệ thống chỉ có ba (Thành viên, Phê duyệt viên, Quản trị viên). Chair, Secretary khái quát hóa lên Participant nên có mọi việc của người dự họp, cộng thêm việc điều hành.
- **Vì sao gỡ băng và Voice ID không phải actor?** Vì chạy trong hệ thống của nhóm, không phải hệ thống bên ngoài gọi vào hay được gọi ra. Chỉ OAuth Provider và Resend Email nằm ngoài ranh giới.
- **Ký số biên bản có không?** Không. PO bỏ ngày 14/11/2026, kể cả chữ ký mô phỏng. Biên bản do Chair duyệt và ban hành.
- **Tính năng nào ngoài phạm vi?** Theo dõi nhiệm vụ và hạn hoàn thành, ký số HSM, phụ đề thời gian thực, bridge tới nền tảng họp ngoài, multi-tenancy, ứng dụng di động.

---

# PHẦN C — CHUẨN BỊ HỎI ĐÁP VỀ PMP

**1. Tiến độ thực tế so với kế hoạch thế nào?**
Số liệu trong Report 2 (mục I.5): hoàn thành yêu cầu **93%** (mục tiêu 90%), độ phủ unit test **72%** (mục tiêu 70%), dùng đúng **300/300** người-ngày.
**Timeliness 70% so với mục tiêu 90%**: đây là chỉ số thấp nhất; nên nói thẳng là một số sản phẩm giao trễ hạn dự kiến, và nhóm dùng vùng đệm 20% để không đẩy việc sang vòng sau.

**2. Vì sao Review Defects là 167 trong khi kế hoạch chỉ 30?**
*Chỉ số này vượt xa mục tiêu; hãy chuẩn bị trước.* Gợi ý cách nói: lỗi được bắt ở bước review tài liệu và pull request (bao gồm rà soát đầu ra có AI hỗ trợ) là lỗi bắt **sớm**, trước khi test, nên chi phí sửa thấp.
**Hãy xác nhận cách diễn giải này với Test Lead (HuyNT) trước buổi bảo vệ**, vì tài liệu Report 2 ghi nhận số lượng mà không kết luận một nguyên nhân duy nhất.

**3. Nếu trễ thì làm gì?**
Thời hạn đóng dự án 27/12 không dời được; nhóm điều chỉnh **phạm vi** chứ không dời lịch (xem mục Constraints của Report 2). Tính năng bắt buộc (FE-01 → FE-13) làm trước, FE-14 và FE-15 là Should-have.

**4. Ai quyết định thay đổi yêu cầu?**
Product Owner (Đinh Văn Tới, TrustSoft). Giảng viên hướng dẫn (Nguyễn Quang Hưng) chỉ hướng dẫn học thuật và review, không quyết định yêu cầu sản phẩm. Thay đổi phạm vi đi qua kiểm soát thay đổi chính thức.

**5. Vì sao dùng hai nhánh `app` và `main`?**
`app` là nhánh chính, mọi pull request đi vào `app` và tự triển khai lên server thử nghiệm. `main` là bản demo cũ đã đóng băng. Mã vào `app` chỉ qua pull request có review, CI xanh và lead duyệt; không push trực tiếp.

**6. Phân công thế nào khi chỉ có năm người?**
Mỗi người giữ một vai trò chịu trách nhiệm (lead) nhưng cả hai tầng backend và frontend đều có người cùng viết mã, vì năm người không thể chia thành các nhóm chuyên môn riêng lẻ. Lead nghĩa là chịu trách nhiệm quyết định, review và chất lượng của mảng đó, không phải làm một mình.
Team Leader và Frontend Lead: Trần Việt Hải; BA và UI/UX: Phạm Gia Khánh; Backend Lead: Hoàng Đức Lộc; Test Lead: Nguyễn Trường Huy; Kiến trúc: Nguyễn Quang Huy.

**7. Dữ liệu và AI có ra khỏi hệ thống không?**
Không với gỡ băng và dự thảo biên bản: chạy trên máy của nhóm, âm thanh không ra ngoài. Giọng nói dùng nhận diện là dữ liệu sinh trắc nhạy cảm, chỉ lưu mã hóa, dưới sự đồng ý có thể rút lại (Luật Bảo vệ dữ liệu cá nhân 91/2025/QH15).

**8. Dùng AI hỗ trợ code thì làm sao chứng minh nhóm làm chủ và kiểm soát chất lượng?**
Nhóm có 3 lớp bằng chứng thật trên repo và GitHub: (1) **41 trên 161 PR** có AI hỗ trợ bị reviewer người thật gắn `CHANGES_REQUESTED` trước khi duyệt; (2) **167 review defects** được chặn sớm trước khi vào kiểm thử chính thức; (3) **155 trên 300 người-ngày (52%)** được dành cho khâu kiểm định của con người. Hai case study điển hình để kể ngay: `PR #315` (`CalendarShareStopper.cs` thiếu điều kiện `end_date >= today`, reviewer bắt lỗi logic SQL mà AI bỏ sót) và `PR #617` (reviewer chặn công thức `Report5.2.2` trỏ nhầm Round 1 trước khi merge).

**9. Kế hoạch giao tiếp và quản lý rủi ro đâu, sao không đưa lên slide?**
Hai phần này vẫn có đầy đủ trong **Report 2** (Mục `II.5` có 4 lịch họp cố định: họp tiến độ T2/T4/T6 21:00, lập kế hoạch đầu vòng, xác nhận yêu cầu ngày 1-3 và họp GVHD thứ Năm; Mục `I.6` có 6 rủi ro `R01-R06` gồm phòng họp trực tuyến, nhận diện người nói, môi trường AI, phạm vi, cân bằng tải và rủi ro đầu ra AI). Trên slide, nhóm ưu tiên đào sâu **AI Development Flow, AI Skills & Subagents và Capacity Planning** theo góp ý review để tập trung vào phần hội đồng quan tâm nhất.

---

# GHI CHÚ KHI TẬP

- Slide Quality hiện có **6 bước**; bản Report 2 mô tả Quality theo các cấp kiểm thử (đơn vị, tích hợp, hệ thống, nghiệm thu). Nếu hỏi, nối sáu bước với các cấp đó: "kiểm thử" ở slide gồm unit, integration, system; "hoàn thành" gồm nghiệm thu với PO.
- Ảnh Jira trên slide Task Management là ảnh chụp thật của nhóm; sẵn sàng mở Jira để chứng minh nếu được hỏi.
- Số liệu trên lấy từ **Report 2 (13/12/2026)** và [01-quy-trinh-su-dung-ai.md](../17-ai-workflow/01-quy-trinh-su-dung-ai.md); nếu Report đổi, cập nhật lại tại đây.

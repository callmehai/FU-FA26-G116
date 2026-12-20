# Kịch bản thuyết trình PMP, Use Case Diagram và Phụ lục Q&A — Phạm Gia Khánh

> **Dùng cho:** buổi bảo vệ đồ án SEP490-G116, gồm 3 cụm slide:
> - **Phần A:** *Project Management Plan* (**slide 15 → 22**)
> - **Phần B:** *Use Case Diagram theo actor* (**slide 26 → 32**)
> - **Phần D:** *Phụ lục hỏi đáp sau Thank you!* (**slide 62 → 68**, in `Page 63 → 69` — chỉ mở khi hội đồng hỏi)
> **Người trình bày:** Phạm Gia Khánh (Business Analyst · UI/UX).
> **Nguồn slide:** [`docs/08-reports/source/TrustCabinet_Report.pptx`](../08-reports/source/TrustCabinet_Report.pptx) (bản 68 slide, cập nhật ngày 19/12/2026).
> **Nguồn số liệu:** [Report 2 – Project Management Plan](../08-reports/Report-2_Project_Management_Plan.md) (cập nhật ngày 13/12/2026), [DEVELOPMENT_WORKFLOW.md](../DEVELOPMENT_WORKFLOW.md), [UC Diagram theo actor](../14-uc-diagram/README.md) và [Master Use Case Inventory](../01-requirements/00-master-use-case-inventory.md).
> **Quy ước đọc:** chữ thường là **lời nói**; **[Chuyển slide]** là lúc bấm sang slide kế tiếp; *chữ nghiêng* là chỉ dẫn sân khấu / ghi chú nhớ nhanh, không đọc ra.
> **Tổng thời lượng:** **Phần A (PMP, slide 15 → 22):** ~7 phút; **Phần B (Use Case Diagram, slide 26 → 32):** ~4 phút 45 giây. **Phần D (Phụ lục Q&A, slide 62 → 68):** 40–55 giây/slide, chỉ mở khi được hỏi.

---

## Tổng quan thời lượng

| Slide | Tiêu đề trên slide | Thời lượng | Trọng tâm |
|---|---|---|---|
| 15 | `II. PROJECT MANAGEMENT PLAN` | ~20s | Nối mạch từ Out of Scope, mở 4 trục nội dung của PMP |
| 16 | `ITERATIVE INCREMENTAL MODEL` | ~55s | Cách vận hành cuốn chiếu theo từng chức năng & 2 lý do chọn mô hình |
| 17 | `PROJECT TIMELINE` | ~55s | Lịch 15 tuần, chiến lược đẩy phần rủi ro cao vào giữa lịch |
| 18 | `PROJECT TOOLS` | ~45s | 5 nhóm công cụ trên slide & kiểm soát chất lượng tự động bằng CI |
| 19 | `COMMUNICATION PLAN` | ~50s | 4 lịch họp cố định giúp chốt yêu cầu sớm & nhận phản hồi mỗi tuần |
| 20 | `RISK MANAGEMENT PLAN` | ~60s | 4 rủi ro chính trên slide (Impact / Likelihood) & phương án dự phòng |
| 21 | `QUALITY MANAGEMENT` | ~45s | Quy trình 6 bước bảo đảm chất lượng & các chỉ số thực tế |
| 22 | `TASK MANAGEMENT` | ~55s | Luồng ticket Jira, các mũi tên phản hồi ngược & chốt Done |

**Tổng cộng:** ~425 giây (~7 phút 05 giây).

---

# PHẦN A — KỊCH BẢN CHI TIẾT (SLIDE 15 → 22)

## Slide 15 — `II. PROJECT MANAGEMENT PLAN` (~20 giây)

*Đợi anh Hoàng Đức Lộc chốt xong Slide 14 (`05. Out of Scope`), bước lên nhận mic.*

**Lời nói:**
"Cảm ơn Lộc. Sau khi đã rõ bài toán và phạm vi sản phẩm, em xin trình bày phần II — **Project Management Plan**, tức kế hoạch quản lý dự án theo Report 2. Phần này trả lời bốn câu hỏi chính: nhóm làm theo **quy trình và lịch trình** nào, dùng bộ **công cụ** gì, **phối hợp và kiểm soát rủi ro** ra sao, và **bảo đảm chất lượng cùng tiến độ** bằng cách nào."

**[Chuyển slide 16]**

---

## Slide 16 — `ITERATIVE INCREMENTAL MODEL` (~55 giây)

*Chỉ vào sơ đồ vòng lặp ở giữa slide khi nhắc đến "lặp tăng dần" và "bản chạy được".*

**Lời nói:**
"Về quy trình phát triển, nhóm áp dụng **mô hình Iterative Incremental** — lặp và tăng trưởng. Hiểu ngắn gọn: thay vì chạy tuần tự một lượt từ đầu đến cuối rồi mới giao sản phẩm như Waterfall, nhóm chia dự án thành các chu kỳ ngắn. Ở mỗi vòng, hệ thống được **cộng thêm một phần chức năng chạy được** (tăng trưởng), đồng thời **nhận phản hồi và tinh chỉnh** cho vòng sau (lặp).

Ở mức tổng thể 15 tuần, dự án gồm một tuần lập kế hoạch ban đầu, sáu vòng lặp phát triển theo nhóm tính năng, và hai tuần cuối cho triển khai, nghiệm thu và bàn giao.

Trong thực tế vận hành, nhóm làm **cuốn chiếu theo từng chức năng (Use Case)** chứ không đợi xong hết một pha cho cả vòng: yêu cầu nào chốt xong trên Jira là backend thiết kế và cài đặt ngay, frontend tích hợp ngay khi có API, tester kiểm thử ngay khi chạy được, rồi BA rà soát lại tài liệu cho khớp với bản chạy thật. Cuối mỗi vòng đều có bản chạy được để Product Owner xem và góp ý.

Nhóm chọn mô hình này vì hai lý do. Thứ nhất, dự án có những phần kỹ thuật rủi ro cao và khó ước lượng chính xác từ đầu — như **phòng họp trực tuyến** và **nhận diện người nói tiếng Việt** — nên cần làm sớm và kiểm chứng bằng bản chạy thật. Thứ hai, yêu cầu chi tiết được chốt dần theo từng chức năng cùng Product Owner, nên làm theo vòng giúp sửa thiết kế sớm khi chi phí còn thấp."

*Ghi chú nếu hội đồng hỏi vì sao không dùng Waterfall: yêu cầu chi tiết chốt dần theo từng tính năng và có rủi ro kỹ thuật cao ở phòng họp, AI. Nếu hội đồng hỏi về khung 6 vòng trên hình: 6 vòng là mốc gom nhóm tính năng để theo dõi tiến độ tổng thể, bên trong vẫn cuốn chiếu theo từng Use Case.*

**[Chuyển slide 17]**

---

## Slide 17 — `PROJECT TIMELINE` (~55 giây)

*Quét tay từ trái sang phải trên trục timeline từ Initial Planning đến Deployment; nhấn tay vào Iteration 3 và Iteration 4.*

**Lời nói:**
"Đây là lịch trình thực hiện trong **15 tuần**, từ ngày **14/09 đến 27/12/2026**, gồm 1 tuần lập kế hoạch ban đầu, 6 vòng lặp — mỗi vòng 2 tuần — và 2 tuần cuối để triển khai, nghiệm thu và bàn giao.

Nhóm sắp xếp thứ tự **từ nền tảng, đến nghiệp vụ lõi, rồi đến phần rủi ro cao nhất**, cuối cùng mới là các tính năng quản trị và hỗ trợ:
- **Iteration 1** (21/09 – 04/10): **Identity & Access** — đăng nhập và phân quyền, vì mọi tính năng sau đều phụ thuộc vào nền tảng này.
- **Iteration 2** (05/10 – 18/10): **Meetings, Documents & Notifications** — quản lý cuộc họp, chương trình nghị sự, thành phần tham dự, tài liệu và thông báo.
- **Iteration 3** (19/10 – 01/11): **Audio & AI** — ghi âm, gỡ băng, nhận diện người nói và dự thảo biên bản bằng AI.
- **Iteration 4** (02/11 – 15/11): dành trọn cho **Online Meeting Room**.
- **Iteration 5** (16/11 – 29/11): **Voting & Minutes** — biểu quyết và quy trình duyệt, ban hành biên bản.
- **Iteration 6** (30/11 – 13/12): **Reports & Calendar** — báo cáo thống kê và lịch làm việc.
- **Deployment** (14/12 – 27/12): nghiệm thu với PO, sửa lỗi, ổn định hệ thống và bàn giao.

Điểm chủ đích của nhóm là **đẩy hai phần rủi ro kỹ thuật lớn nhất — Audio/AI và phòng họp trực tuyến — vào giữa lịch**, để nếu phát sinh vấn đề vẫn còn đủ thời gian xử lý và không làm vỡ hạn bàn giao."

*Số nhớ nhanh (chỉ nói khi cần hoặc được hỏi): tổng **375 person-days**, dành riêng **75 person-days (20%)** làm vùng đệm (buffer), cam kết giao việc **300 person-days** — gồm 20 pd cho tuần Initial Planning và 40 pd cho mỗi Iteration / Deployment.*

**[Chuyển slide 18]**

---

## Slide 18 — `PROJECT TOOLS` (~45 giây)

*Đi lần lượt qua 5 nhóm đang hiển thị trên slide.*

**Lời nói:**
"Để vận hành lịch trình đó, nhóm chuẩn hóa bộ công cụ thành **năm nhóm**:

- Thứ nhất là **Technologies**: backend viết bằng **ASP.NET Core 10** và **EF Core**, frontend dùng **React 19**, **TypeScript** và **Vite**.
- Thứ hai là **Data & Security**: dữ liệu lưu trên **PostgreSQL 17**, **Redis** lưu refresh token phiên đăng nhập, xác thực bằng **Google Sign-In và JWT**.
- Thứ ba là **Source Control & Quality**: mã nguồn trên **GitHub**, kiểm thử bằng **xUnit** cho backend và **Oxlint** cho frontend. **GitHub Actions** tự động chạy kiểm tra trên mỗi pull request — đặc biệt backend bật chế độ coi cảnh báo trình biên dịch là lỗi (`-warnaserror`), nên mã lỗi không thể đi vào nhánh chính.
- Thứ tư là **Project & Documentation**: **Jira** theo dõi tiến độ công việc, **Google Drive** lưu trữ bộ báo cáo và sơ đồ phát hành.
- Cuối cùng là **Deployment**: đóng gói bằng **Docker** và triển khai lên server thử nghiệm trên **AWS Lightsail**."

*Ghi chú nếu hội đồng hỏi vì sao chọn Lightsail: cấu hình đơn giản, chi phí thấp, phù hợp ngân sách đồ án không có kinh phí API/cloud lớn.*

**[Chuyển slide 19]**

---

## Slide 19 — `COMMUNICATION PLAN` (~50 giây)

*Chỉ lần lượt 4 dòng của bảng Communication Plan trên slide.*

**Lời nói:**
"Về kế hoạch giao tiếp, nhóm duy trì **bốn loại cuộc họp cố định** để tránh lệch thông tin giữa các thành viên, Product Owner và giảng viên hướng dẫn:

1. **Team Progress** — thứ Hai, thứ Tư, thứ Sáu lúc **21 giờ**, cả nhóm tham gia để báo cáo tiến độ, cập nhật Jira và nêu sớm vướng mắc hoặc rủi ro.
2. **Iteration Planning** — ngày đầu tiên của mỗi vòng lặp, cả nhóm chốt mục tiêu vòng, ước lượng công sức và phân việc cho BA, Backend, Frontend và Test.
3. **Requirement Confirmation** — trong ba ngày đầu mỗi vòng, giữa **PO, BA và Test Lead**, nhằm chốt yêu cầu và tiêu chí chấp nhận **trước khi bắt đầu viết code**.
4. **Supervisor Meeting** — mỗi thứ Năm hằng tuần với thầy hướng dẫn để demo phần đã chạy được, rà soát tiến độ, rủi ro và nhận góp ý.

Nhờ duy trì nhịp họp cố định này, yêu cầu luôn được xác nhận trước khi làm và nhóm nhận phản hồi mỗi tuần."

*Ghi chú: Report 2 còn có Design Review, Iteration Evaluation, Technical Discussion, Document Review và trao đổi nhanh qua Messenger/Zalo — chỉ nhắc thêm nếu hội đồng hỏi.*

**[Chuyển slide 20]**

---

## Slide 20 — `RISK MANAGEMENT PLAN` (~60 giây)

*Chỉ vào cột Impact / Likelihood và Response plan theo thứ tự mức độ rủi ro trên slide.*

**Lời nói:**
"Nhóm nhận diện trước các rủi ro lớn nhất, đánh giá theo mức độ ảnh hưởng và khả năng xảy ra, và **rà soát lại ở cuối mỗi vòng lặp**. Trên slide là bốn rủi ro tiêu biểu nhất:

- Hai rủi ro nặng nhất, cùng mức **High / High**:
  - Thứ nhất là **phòng họp trực tuyến (Online meeting room)** — xử lý âm thanh, hình ảnh thời gian thực cho nhiều người khá phức tạp. Nhóm giải quyết bằng cách làm prototype sớm trên một media server mã nguồn mở đã được kiểm chứng là LiveKit, kèm phương án thu gọn nếu cần.
  - Thứ hai là **phạm vi tính năng rộng so với quy mô 5 thành viên**. Nhóm ưu tiên làm các tính năng bắt buộc (FE-01 đến FE-13) trước, giữ **20% thời gian dự phòng (75 person-days)** và sẵn sàng cắt phần tùy chọn nếu có nguy cơ trễ.
- Rủi ro thứ ba là **nhận diện người nói tiếng Việt trong bản gỡ băng** — mức **High / Medium**. Nhóm thử nghiệm sớm trên âm thanh họp thật, đồng thời thiết kế cho phép người dùng tự sửa transcript và nhãn người nói.
- Rủi ro thứ tư là **môi trường chạy AI (speech và LLM)** — mức **High / Low**, vì cả speech worker lẫn mô hình ngôn ngữ đều được tự host nội bộ, có máy dự phòng và cơ chế hạ cấp an toàn nếu server gặp sự cố."

*Ghi chú cho người nói: Trong Report 2 có đầy đủ **6 rủi ro (R01–R06)**. Ngoài 4 rủi ro trên slide còn có **R05** (phân bổ khối lượng không đều — Medium/Medium) và **R06** (sản phẩm có AI hỗ trợ không khớp yêu cầu/chuẩn nhóm — Medium/High). Chỉ nhắc nếu hội đồng hỏi.*

**[Chuyển slide 21]**

---

## Slide 21 — `QUALITY MANAGEMENT` (~45 giây)

*Lướt tay theo 6 ô từ STEP 1 đến STEP 6.*

**Lời nói:**
"Chất lượng không đợi đến cuối dự án mới kiểm tra, mà được nhóm nhúng thẳng vào **sáu bước** cho từng Use Case:

- **Bước 1 — Requirement clarity:** mỗi Use Case đều có tiêu chí chấp nhận rõ ràng trên Jira trước khi làm.
- **Bước 2 — Implementation:** Backend và Frontend phối hợp cài đặt và tích hợp Use Case.
- **Bước 3 — Peer Review:** mọi thay đổi đều được thành viên khác review trước khi merge vào nhánh chính.
- **Bước 4 — Testing:** Tester kiểm tra luồng chính, các trường hợp biên và những lỗi quan trọng.
- **Bước 5 — Retest:** mọi lỗi sau khi sửa đều được kiểm tra lại.
- **Bước 6 — Done:** một Use Case **chỉ được tính là Done** khi đủ cả ba điều kiện — **tài liệu đồng bộ, kiểm thử đạt và Jira hoàn tất**.

Nhờ quy trình này, các chỉ số chất lượng trong Report 2 đều đạt mục tiêu: **độ phủ unit test đạt 72%** (mục tiêu 70%), **mức độ hoàn thành yêu cầu đạt 93%** (mục tiêu 90%), và **tỷ lệ đúng hạn đạt 90%** (mục tiêu 90%)."

*Ghi chú: 6 bước trên slide tương ứng với 5 tầng kiểm soát trong Report 2 (Defect Prevention, Reviewing, Unit Test, Integration Test, System Test, Acceptance Test).*

**[Chuyển slide 22]**

---

## Slide 22 — `TASK MANAGEMENT` (~55 giây)

*Chỉ vào sơ đồ 6 trạng thái Jira ở phần trên (To Do → Business Analyst → Backend → Frontend → Testing → Done), nhấn mạnh các mũi tên phản hồi ngược; sau đó lướt xuống 2 ảnh chụp Jira thật ở dưới.*

**Lời nói:**
"Cuối cùng là cách nhóm quản lý công việc hằng ngày trên Jira. Mỗi Use Case là một ticket đi qua **sáu trạng thái**: **To Do → Business Analyst → Backend → Frontend → Testing → Done**. Hai hình bên dưới là ảnh chụp thực tế danh sách task và bảng tổng hợp Jira của nhóm.

Điểm quan trọng nhất trên sơ đồ là các **mũi tên phản hồi ngược**:
- Nếu Frontend thấy API thiếu hoặc sai, ticket trả về **Backend**.
- Nếu Backend phát hiện yêu cầu mâu thuẫn, ticket trả về **BA**.
- Nếu Testing phát hiện lỗi, ticket quay về đúng vai trò phụ trách (Frontend, Backend hoặc BA) để sửa rồi kiểm thử lại.

**Tester** là người xác nhận cuối cùng trước khi ticket sang **Done**. Đồng thời, mọi điểm cài đặt khác với yêu cầu ban đầu đều được ghi chú trên ticket để BA cập nhật lại tài liệu cho khớp. Nhờ vòng phản hồi khép kín này, yêu cầu, mã nguồn và tài liệu luôn đồng bộ."

**Câu chuyển sang phần III (bàn giao cho Nguyễn Quang Huy):**
"Đó là toàn bộ kế hoạch quản lý dự án của nhóm. Tiếp theo, em xin mời **Quang Huy** trình bày phần III — **Software Requirement Specification**."

**[Chuyển slide 23]**

---

# PHẦN B — THUYẾT MINH USE CASE DIAGRAM (SLIDE 26 → 32)

> **Lưu ý khi lên sân khấu:** trong bản PPTX hiện tại, Speaker Notes của slide 26 → 32 vẫn đang ghi `[Người nói: Trần Việt Hải]` (riêng Slide 29 bị lặp đoạn của Secretary). Nếu bạn nhận phần này, báo trước nhóm thống nhất và dùng bản kịch bản dưới đây.

## Tổng quan thời lượng (Phần B)

| Slide | Tiêu đề trên slide | Thời lượng | Trọng tâm |
|---|---|---|---|
| 26 | `USE CASE \| SYSTEM ADMIN` | ~75s | Giới thiệu chung 7 actor + 2 actor ngoài, quy tắc UML, và vai trò System Admin |
| 27 | `USE CASE \| MEMBER` | ~30s | Người tổ chức cuộc họp, quản lý thành phần và lịch làm việc |
| 28 | `USE CASE \| APPROVER` | ~25s | Phê duyệt độc lập yêu cầu tạo cuộc họp |
| 29 | `USE CASE \| CHAIR` | ~45s | Điều hành cuộc họp, biểu quyết, duyệt và ban hành biên bản |
| 30 | `USE CASE \| SECRETARY` | ~45s | Nghiệp vụ nặng nhất: nghị sự, tài liệu, ghi âm, gỡ băng, dự thảo biên bản |
| 31 | `USE CASE \| PARTICIPANT` | ~35s | Nền chung của Chair và Secretary, các quan hệ `<<extend>>` trong phòng họp |
| 32 | `USE CASE GUEST` | ~30s | Khách ngoài không có tài khoản, chỉ vào đúng một cuộc họp (`UC-04`) |

**Tổng cộng Phần B:** ~285 giây (~4 phút 45 giây; có thể rút còn ~4 phút 25 giây khi nói nhanh phần liệt kê).

---

## Slide 26 — `USE CASE | SYSTEM ADMIN` (~75 giây)

*Đợi Nguyễn Quang Huy kết thúc Slide 25 (`CONTEXT DIAGRAM`), bước lên nhận mic.*

**Lời nói:**
"Cảm ơn Quang Huy. Tiếp theo phần Context Diagram, em xin trình bày phạm vi chức năng của hệ thống thông qua các **Use Case Diagram**.

Toàn hệ thống gồm **15 tính năng (FE-01 đến FE-15)**, được đặc tả thành **81 Use Case (UC-01 đến UC-81)** — trong đó các thao tác nhỏ cùng một màn hình đã được gộp gọn, ví dụ *Quản lý tài khoản* bao gồm tạo, cập nhật và vô hiệu hóa.

Thay vì vẽ một sơ đồ tổng quá rối, nhóm tách **mỗi actor một trang sơ đồ**. Hệ thống có **7 actor người dùng** — System Admin, Member, Approver, Chair, Secretary, Participant và Guest — cùng **2 actor hệ thống bên ngoài** là **OAuth Provider** (đăng nhập Google) và **Resend Email** (gửi thư). Các thành phần như gỡ băng, Voice ID, phòng họp LiveKit, cơ sở dữ liệu và kho tệp đều chạy bên trong hệ thống của nhóm nên **không** vẽ là actor ngoài.

Có hai quy ước UML cần lưu ý khi đọc sơ đồ:
- Thứ nhất, **Chair và Secretary** là vai trò trong cuộc họp, kế thừa từ **Participant**. **Approver và System Admin** kế thừa **Member**, vì cả hai đều có quyền tạo cuộc họp.
- Thứ hai, nhóm áp dụng quan hệ `<<extend>>` chặt chẽ — chỉ giữ đúng **7 quan hệ** thực sự chèn hành vi vào lúc UC nền đang chạy, và **không** dùng `<<include>>` chỉ vì phải đăng nhập.

Bắt đầu với sơ đồ đầu tiên — **System Admin** (FE-01, FE-02, FE-03, FE-07). Quản trị viên thực hiện quản lý tài khoản, gán vai trò hệ thống, cấu hình ma trận phân quyền, tạo/xóa vai trò và xem nhật ký kiểm toán. Ngoài ra, quản trị viên có thể xem kho tài liệu của tài khoản đã vô hiệu hóa ở chế độ chỉ đọc (mỗi lần đọc đều ghi nhật ký) và thu giọng mẫu hộ người khác khi có quyền. Do kế thừa Member, quản trị viên mặc định cũng tạo được cuộc họp."

*UC chính nên chỉ tay trên hình: `Manage User Accounts`, `Assign System Role`, `Configure Role Permissions`, `View Audit Log`.*

**[Chuyển slide 27]**

---

## Slide 27 — `USE CASE | MEMBER` (~30 giây)

*Chỉ nhanh hai nhóm: vòng đời cuộc họp và lịch làm việc.*

**Lời nói:**
"Tiếp theo là **Member** — người dùng nội bộ tổ chức cuộc họp (FE-04, FE-06, FE-15). Member có thể tạo, cập nhật, dời lịch, gửi duyệt, công bố và hủy cuộc họp; quản lý danh sách thành phần tham dự, kể cả mời khách ngoài. Ở mảng lịch làm việc, Member quản lý chia sẻ lịch và tìm khung giờ họp phù hợp giữa các thành viên."

*UC chính nên chỉ tay: `Create Meeting`, `Submit Meeting for Approval`, `Publish Meeting`, `Manage Meeting Participants`, `Find Meeting Time`, `Manage Calendar Sharing`.*

**[Chuyển slide 28]**

---

## Slide 28 — `USE CASE | APPROVER` (~25 giây)

*Nói gọn vì sơ đồ ngắn, nhấn mạnh nguyên tắc duyệt độc lập.*

**Lời nói:**
"**Approver** là người phê duyệt cuộc họp (FE-04). Nhiệm vụ riêng của Approver là duyệt hoặc từ chối các yêu cầu duyệt cuộc họp được giao cho mình — **trừ cuộc họp do chính mình tạo**, để bảo đảm tính độc lập khi phê duyệt. Sơ đồ ngắn vì các thao tác tạo họp, xem lịch, tài liệu và vào phòng họp đều kế thừa từ Member và Participant."

*UC chính nên chỉ tay: `Review Meeting Approval`.*

**[Chuyển slide 29]**

---

## Slide 29 — `USE CASE | CHAIR` (~45 giây)

*Nhấn mạnh quyền chốt biên bản ở cuối luồng họp.*

**Lời nói:**
"**Chair** — chủ tọa — là người điều hành chính trong cuộc họp (FE-04 đến FE-12). Kế thừa toàn bộ quyền của Participant, Chair có thêm nhóm quyền điều hành: bắt đầu và kết thúc cuộc họp, đặt và hoàn thành mục nghị sự, ghi kết luận, chuyển quyền chủ tọa cho người khác.

Trong phòng họp trực tuyến, Chair có quyền điều phối như tắt mic người khác và mời người giơ tay phát biểu. Về biểu quyết, Chair tạo, mở, đóng biểu quyết và ghi kết luận. Điểm quan trọng nhất về mặt trách nhiệm là ở biên bản: **Chair duyệt và ban hành biên bản chính thức, hoặc trả lại có kèm lý do** — hệ thống không dùng chữ ký số."

*UC chính nên chỉ tay: `Start Meeting`, `End Meeting`, `Hand Over Chair to Another Participant`, `Moderate Meeting Room`, `Open Vote` / `Close Vote`, `Approve and Issue Meeting Minutes`, `Return Meeting Minutes for Revision`.*

**[Chuyển slide 30]**

---

## Slide 30 — `USE CASE | SECRETARY` (~45 giây)

*Vẽ tay theo đúng chuỗi xử lý sau họp để hội đồng dễ theo dõi.*

**Lời nói:**
"**Secretary** — thư ký — là actor có **nhiều Use Case nhất** vì đảm nhiệm phần nghiệp vụ nặng nhất (FE-05 đến FE-12), và cũng kế thừa Participant. Thư ký chuẩn bị chương trình nghị sự, quản lý thành phần, điểm danh, tài liệu cuộc họp và ghi chú thời gian thực.

Với luồng sau họp, chuỗi nghiệp vụ chính của thư ký đi từ: **ghi âm phòng họp hoặc tải file audio → chạy gỡ băng → rà soát và sửa bản gỡ băng, gán nhãn người nói → sinh và chỉnh tóm tắt, biên bản nháp → gửi duyệt cho Chair**."

*UC chính nên chỉ tay: `Manage Agenda Items`, `Record Attendance`, `Manage Meeting Documents`, `Record Room Audio`, `Edit Transcript & Speaker Attribution`, `Generate / Regenerate Meeting Summary`, `Generate Meeting Minutes`, `Submit Meeting Minutes for Approval`.*

**[Chuyển slide 31]**

---

## Slide 31 — `USE CASE | PARTICIPANT` (~35 giây)

*Chỉ vào các cạnh `<<extend>>` ở cột giữa để minh họa cách áp dụng UML chặt.*

**Lời nói:**
"**Participant** là người dự họp — đồng thời là **nền chung mà Chair và Secretary kế thừa** (FE-06, FE-07, FE-08, FE-11, FE-12). Participant phản hồi lời mời, xem chương trình và tài liệu, vào phòng họp dùng micro, camera, chat. Khi có biểu quyết, người dự xác nhận đã đọc tài liệu trước rồi mới bỏ phiếu; sau họp xem lại biên bản đã ban hành.

Trên sơ đồ này có các quan hệ `<<extend>>` tiêu biểu: bình luận mở rộng từ xem tài liệu; giơ tay phát biểu (`Register to Speak`) và quản lý câu nói đã ghi của mình (`Manage My Recorded Speech`) mở rộng từ việc tham gia phòng họp."

*UC chính nên chỉ tay: `Respond to Meeting Invitation`, `View Meeting Documents`, `Join Meeting Room`, `Confirm Document Read`, `Cast Vote`, `View Meeting Minutes`.*

**[Chuyển slide 32]**

---

## Slide 32 — `USE CASE GUEST` (~30 giây)

*Nhấn mạnh ranh giới bảo mật của khách ngoài.*

**Lời nói:**
"Cuối cùng là **Guest** — khách ngoài không có tài khoản. Guest là actor có phạm vi hẹp nhất: chỉ truy cập **đúng một cuộc họp** thông qua thư mời và mã xác minh email (**UC-04**). Khách không có kho tài liệu cá nhân hay thông báo riêng; trong phạm vi cuộc họp được mời, khách có thể phản hồi lời mời, xem thành phần và tài liệu, vào phòng họp, dùng chat, xác nhận đã đọc tài liệu và bỏ phiếu."

*UC chính nên chỉ tay: `Access Meeting via Guest Invitation`, `Respond to Meeting Invitation`, `Join Meeting Room`, `Confirm Document Read`, `Cast Vote`.*

**Câu chuyển sang phần tiếp theo (bàn giao cho Hoàng Đức Lộc):**
"Đó là toàn bộ phạm vi chức năng qua bảy Use Case Diagram. Tiếp theo, em xin mời **Hoàng Đức Lộc** trình bày chi tiết các **Business Flow** của hệ thống."

**[Chuyển slide 33]**

---

## Bảng tra nhanh 7 quan hệ `<<extend>>` (dự phòng khi hội đồng hỏi UML)

| UC mở rộng | UC nền | Ý nghĩa |
|---|---|---|
| `Keep Meeting in a Floating Window` | `Join Meeting Room` | Giữ phòng họp trong cửa sổ nổi khi đang ở trong phòng |
| `Register to Speak` | `Join Meeting Room` | Giơ tay xin phát biểu, chủ tọa mời theo lượt |
| `Manage My Recorded Speech` | `Join Meeting Room`; `View & Play Meeting Recordings` | Quản lý câu nói đã ghi của chính mình |
| `Comment on Meeting Document` | `View Meeting Documents` | Bình luận khi đang xem tài liệu |
| `View Participant Response Status` | `View Meeting Participants` | Hiển thị nhãn phản hồi trên danh sách thành phần |
| `Mark Notifications as Read` | `View Notifications` | Đánh dấu đã đọc khi đang xem thông báo |

*Bảng có 6 dòng nhưng đủ **7 quan hệ** vì `Manage My Recorded Speech` mở rộng từ 2 UC nền.*

---

# PHẦN C — HỎI ĐÁP (Q&A) DỰ PHÒNG CHO PHẠM GIA KHÁNH

## C1. Q&A về PMP (Report 2)

> Số liệu đối chiếu trực tiếp từ [Report 2](../08-reports/Report-2_Project_Management_Plan.md) (bản cập nhật ngày 13/12/2026).

### 1. Tiến độ và chỉ số chất lượng thực tế so với kế hoạch?
- **Effort Usage:** **300 / 300** person-days (phần cam kết); **75 pd (20%)** buffer giữ riêng để hấp thụ họp, review, sửa lỗi và lịch học các môn khác.
- **Timeliness:** **90%** (đạt đúng mục tiêu 90%).
- **Requirement Completeness:** **93%** (vượt mục tiêu 90%, ngưỡng tối thiểu > 75%).
- **Unit Test Code Coverage:** **72%** (vượt mục tiêu 70% trên logic lõi backend).

### 2. Vì sao Review Defects lên tới 167 trong khi kế hoạch chỉ là 30?
- Các dòng lỗi trong Report 2 đếm mỗi lỗi **một lần** tại tầng phát hiện (tính đến 12/12/2026):
  - **Review Defects:** **167** (kế hoạch 30) — phát hiện ở review tài liệu và pull request, gồm cả bước kiểm chứng phần có AI hỗ trợ.
  - **Unit Test Defects:** **2** (kế hoạch 40).
  - **Integration Test Defects:** **11** (kế hoạch 30).
  - **System Test Defects:** **49** (kế hoạch 15; trong đó **48 lỗi** đến từ quá trình dùng thử hệ thống thật).
  - **Acceptance Test Defects:** **1** (kế hoạch 5).
- **Cách trả lời ngắn gọn, thuyết phục:** con số 167 ở bước Review cho thấy nhóm chặn lỗi **rất sớm**, ngay khi review tài liệu và pull request — lúc chi phí sửa thấp nhất. Nhờ vậy số lỗi lọt xuống Unit Test chỉ còn 2, Integration Test còn 11, và Acceptance Test chỉ còn 1 lỗi.

### 3. Nhóm có dùng AI khi làm đồ án không? Kiểm soát chất lượng thế nào? (R06)
- Có, nhưng **AI chỉ đóng vai trò hỗ trợ nháp có kiểm soát**, không có quyền tự duyệt hay tự merge mã.
- Số liệu minh bạch trong Report 2:
  - **393 / 1.388 commit (28%)** trên nhánh `app` có gắn `Co-Authored-By` (backend 38%, tests 34%, tài liệu 30%, frontend 26%).
  - **568 pull request** đã merge, trong đó **161 PR** có ít nhất một commit có AI hỗ trợ.
  - **41 PR** bị yêu cầu sửa (`Changes Requested`) trước khi duyệt — trong đó **16 PR** có commit AI hỗ trợ.
  - Nhóm dành **155 / 300 person-days** để đọc lại, chạy thử, kiểm tra giao diện và xác minh đầu ra.
- Quy tắc bảo mật: không đưa dữ liệu tổ chức thật hay khóa bí mật lên công cụ AI bên ngoài; riêng gỡ băng, Voice ID và dự thảo biên bản của sản phẩm chạy hoàn toàn **nội bộ (self-hosted)**.

### 4. Ai quyết định thay đổi yêu cầu? Nếu trễ lịch thì xử lý sao?
- **Product Owner (anh Đinh Văn Tới, TrustSoft)** quyết định yêu cầu, độ ưu tiên và chấp nhận sản phẩm. Giảng viên hướng dẫn (thầy Nguyễn Quang Hưng) cố vấn học thuật và review, không đóng vai trò PO.
- Hạn đóng dự án **27/12/2026 không dời được**. Khi có rủi ro trễ, nhóm điều chỉnh **phạm vi** chứ không dời hạn: ưu tiên tính năng bắt buộc (**FE-01 đến FE-13**), các tính năng Should-have (**FE-14, FE-15**) điều chỉnh theo dung lượng thực tế.

### 5. Chỉ có 5 thành viên mà sao làm đủ các vai trò?
- Mỗi người giữ một vai trò chịu trách nhiệm chính (Lead) nhưng cả backend lẫn frontend đều có người cùng tham gia code — Lead nghĩa là chịu trách nhiệm quyết định, review và chất lượng mảng đó, không phải làm một mình:
  - **Trần Việt Hải:** Team Leader · Frontend Lead (tham gia FE, BE).
  - **Phạm Gia Khánh:** Business Analyst · UI/UX (tham gia FE).
  - **Hoàng Đức Lộc:** Backend Lead (tham gia BE).
  - **Nguyễn Trường Huy:** Test Lead · QA (tham gia FE, Test).
  - **Nguyễn Quang Huy:** Architect (tham gia BE, FE).

### 6. Dữ liệu cuộc họp và giọng nói (Voice ID) có ra ngoài không?
- Không đối với gỡ băng, Voice ID và dự thảo biên bản: tất cả chạy trên hạ tầng tự host của nhóm, âm thanh không gửi ra dịch vụ AI bên ngoài.
- Giọng mẫu cho Voice ID là dữ liệu sinh trắc nhạy cảm: chỉ thu khi người dùng đồng ý rõ ràng, có thể rút lại bất cứ lúc nào để xóa mẫu (tuân thủ **Luật Bảo vệ dữ liệu cá nhân 91/2025/QH15**).

---

## C2. Q&A về Use Case Diagram

### 1. Vì sao Chair và Secretary tách riêng khỏi Participant?
- Vì **Chair** và **Secretary** là vai trò trong phạm vi **từng cuộc họp**, còn vai trò hệ thống chỉ có ba (Thành viên, Phê duyệt viên, Quản trị viên). Chair và Secretary kế thừa từ Participant nên có đầy đủ thao tác của người dự họp, cộng thêm quyền điều hành hoặc thư ký của cuộc họp đó.

### 2. Vì sao gỡ băng, Voice ID và LiveKit không được vẽ là actor?
- Vì toàn bộ dịch vụ đó chạy **bên trong hạ tầng của hệ thống**, không phải hệ thống bên ngoài gọi vào hay được gọi ra. Chỉ hai dịch vụ thật sự nằm ngoài ranh giới hệ thống mới là actor: **OAuth Provider** (Google) và **Resend Email**.

### 3. Có tính năng ký số biên bản không?
- Không. Product Owner đã bỏ khỏi phạm vi ngày 14/11/2026 (kể cả chữ ký mô phỏng). Biên bản được chính thức ban hành khi **Chair duyệt và ban hành**.

### 4. Vì sao `Confirm Document Read` nối thẳng với actor thay vì `<<extend>>` / `<<include>>` `Cast Vote`?
- Vì người dự họp chủ động xác nhận đã đọc tài liệu ngay từ danh sách tài liệu **trước khi** bước vào bỏ phiếu (không phải một đoạn chèn diễn ra trong lúc đang bỏ phiếu). Ràng buộc phải đọc trước khi bỏ phiếu vẫn được giữ ở tiền điều kiện của UC bỏ phiếu (`PRE-5`).

### 5. Những gì nằm ngoài phạm vi (Out of Scope)?
- Theo dõi nhiệm vụ / hạn hoàn thành sau họp, ký số HSM, phụ đề thời gian thực, cầu nối sang nền tảng họp ngoài (Zoom/Meet), multi-tenancy, ứng dụng di động gốc (native mobile app), và đa ngôn ngữ (v1 chỉ tiếng Việt).

---

# PHẦN D — SLIDE PHỤ LỤC HỎI ĐÁP (SLIDE 62 → 68, SAU THANK YOU)

> Các slide này nằm **sau Slide 61 (`Thank you!`)** — không trình bày trong mạch chính, chỉ bấm nhảy tới khi hội đồng hỏi đúng chủ đề. Lưu ý: số thứ tự slide trong PowerPoint là **62 → 68**, còn số `Page` in góc slide là **63 → 69** (lệch 1). Trong Speaker Notes gốc của PPTX đang ghi `[Người nói: Hoàng Đức Lộc & Nguyễn Quang Huy]`, nên khi hội đồng hỏi sâu phần tinh chỉnh kỹ thuật, có thể phối hợp nhường lời cho Lộc hoặc Quang Huy.

## Bảng tra nhanh: Hội đồng hỏi gì → Bấm slide nào

| Slide (in trên hình) | Tiêu đề | Câu hỏi kích hoạt | Thời lượng |
|---|---|---|---|
| **62** (`Page 63`) | `AI MINUTES: HOW ACCURATE?` | "AI viết biên bản chính xác tới đâu? Đo thế nào?" | ~50s |
| **63** (`Page 64`) | `VOICE ID: HOW IT WORKS` | "Voice ID hoạt động thế nào? Bảo vệ dữ liệu giọng nói ra sao?" | ~45s |
| **64** (`Page 65`) | `VOICE ID: OUR IMPROVEMENTS` | "Voice ID nhóm tự làm gì hay chỉ gọi model có sẵn?" | ~55s |
| **65** (`Page 66`) | `DIARIZATION & ASR: HOW IT WORKS` | "Chuyển giọng nói thành chữ và tách người nói làm thế nào?" | ~55s |
| **66** (`Page 67`) | `DIARIZATION & ASR: OUR IMPROVEMENTS` | "Model mã nguồn mở có sẵn thì nhóm đóng góp kỹ thuật gì?" | ~55s |
| **67** (`Page 68`) | `LIVEKIT: OUR MEETING ROOM` | "Phòng họp trực tuyến dùng gì, bảo mật và chịu tải thế nào?" | ~55s |
| **68** (`Page 69`) | `AI COST = 0` | "Chi phí chạy AI mỗi tháng bao nhiêu?" | ~40s |

---

## Slide 62 (`Page 63`) — `AI MINUTES: HOW ACCURATE?` (~50 giây)

*Khi hội đồng hỏi: "Dự thảo biên bản do AI viết chính xác tới đâu? Nhóm đo bằng tiêu chí gì?"*

**Lời nói:**
"Nhóm đo chất lượng dự thảo biên bản trên **8 cuộc họp thật** và **6 cuộc họp giả lập có đáp án**, có cài sẵn chuyện ngoài lề làm bẫy. Mỗi bản nháp chạy đúng code và prompt của server.

Cách đo gồm hai bước:
- **Bước 1:** tách dự thảo thành từng ý nhỏ rồi so với lời thoại, gắn 4 nhãn: `Grounded` (có nói thật), `Invented` (AI tự thêm hoặc nói quá), `Wrong` (ngược lời thoại), và `Wrong speaker` (đúng ý nhưng sai người nói).
- **Bước 2:** chấm cả bản theo 5 tiêu chí thang 1–5: `Coverage` (đủ ý chính), `Faithfulness` (không bịa), `Right speaker`, `Decisions & tasks` (chỉ ghi kết luận/nhiệm vụ thật, đúng người phụ trách), và `Format` (đúng mẫu 3 phần, văn phong hành chính).

Kết quả cải thiện qua các vòng: từ **Vòng 1** (`63,8%` ý có căn cứ, điểm kết luận/nhiệm vụ `1,58`) lên **Vòng 5** (`80,4%` và `3,75`), và **Vòng 7** đang chạy trên server giữ `79,9%` ý có căn cứ với điểm kết luận/nhiệm vụ đạt **`4,25`**. Trên 6 cuộc giả lập có đáp án, đạt **`92,6%`** ý có căn cứ, tìm được **`13/16` nhiệm vụ** và **`0` nhiệm vụ bịa**."

*Ghi chú nếu hội đồng hỏi sâu:*
- *Vì sao Vòng 7 (`79,9%`) hơi thấp hơn Vòng 5 (`80,4%`)?* Vòng 1 và 5 chấm trên cùng 12 cuộc họp thật; Vòng 7 chỉ chấm 8 cuộc có nội dung thật. Chênh 0,5 điểm nằm trong sai số chấm (~2 điểm phần trăm). Cái tăng thật sự là điểm kết luận và nhiệm vụ (`1,58 → 4,25`).
- *Vì sao `Faithfulness` `2,75/5` thấp hơn `80%` ý có căn cứ?* Hai số đo khác nhau: `80%` đếm theo từng ý nhỏ, còn `Faithfulness` chấm cả văn bản — chỉ cần vài câu suy diễn là bị trừ điểm mạnh. Vì vậy dự thảo luôn phải qua **Thư ký duyệt** trước khi gửi Chair.

---

## Slide 63 (`Page 64`) — `VOICE ID: HOW IT WORKS` (~45 giây)

*Khi hội đồng hỏi: "Voice ID hoạt động thế nào? Dữ liệu giọng nói được bảo vệ ra sao?"*

**Lời nói:**
"Voice ID giúp máy gợi ý tên người nói trong bản ghi — **chỉ áp dụng cho người đã đồng ý**, và máy chỉ gợi ý, **Thư ký quyết định**. Quy trình gồm 4 bước:
1. **Consent:** người dùng tự bấm đồng ý trong app (nếu Thư ký thu hộ thì chính chủ xác nhận trong **30 ngày**). Rút đồng ý lúc nào cũng được, rút là mẫu giọng bị **xóa ngay**.
2. **Record:** đọc một đoạn ngắn khoảng **20 giây**, ưu tiên thu bằng chính **mic phòng họp** để cùng điều kiện với buổi họp.
3. **Make a voiceprint:** model **3D-Speaker** đổi giọng thành một dãy **512 con số** đặc trưng (vector giọng) và **lưu mã hóa**.
4. **Match in the meeting:** sau họp, mỗi giọng trong bản ghi được so độ giống (cosine, thang 0–1) với dấu vân giọng của những người dự họp đã đồng ý. Từ **`0,6` trở lên** máy điền tên; thấp hơn giữ `'Speaker N'`.

Do giọng nói là dữ liệu sinh trắc học, nhóm bảo vệ chặt: **đồng ý trước, mã hóa, lưu tối đa 6 tháng, rút đồng ý là xóa**."

*Ghi chú nếu hỏi thêm:*
- *Sao chọn ngưỡng `0,6`?* Đo trên 24 cuộc thử: ở `0,6` đúng **`97,3%`**, sai **`0,1%`**, người lạ bị gán nhầm **`0%`**.
- *Khách mời có Voice ID không?* Không — Thư ký gán tay. Dữ liệu giọng nói có ra ngoài không? Không, model chạy nội bộ.

---

## Slide 64 (`Page 65`) — `VOICE ID: OUR IMPROVEMENTS` (~55 giây)

*Khi hội đồng hỏi: "Nhóm tự làm gì hay chỉ gọi model có sẵn?"*

**Lời nói:**
"Model **3D-Speaker** chỉ trả về một con số giống nhau từ 0 đến 1. Còn **quyết định có gắn tên hay không là luật do nhóm tự viết**, tinh chỉnh qua 4 lỗi gặp phải trên ghi âm họp thật:
1. **Hai người bị gán trùng một tên:** giờ giọng thứ hai muốn nhận lại tên đó phải khớp với chính mẫu giọng của người ấy từ **`0,7` trở lên**. Một tên chỉ ứng với một người.
2. **Hai giọng na ná nhau:** chỉ tự điền tên khi điểm đạt từ **`0,6`** **và hơn người đứng thứ hai ít nhất `0,05`**. Nếu chênh quá sát, máy để `'Speaker N'` cho Thư ký chọn.
3. **Một người bị tách thành hai người nói:** nếu giọng bị tách khớp rất sát (từ **`0,8`**) với một giọng đã có tên, máy gộp về chung tên đó.
4. **Mẫu thu bằng điện thoại không khớp mic phòng:** chuyển sang thu mẫu bằng chính **mic phòng họp**, điểm khớp trong buổi họp thật tăng rõ rệt."

*Ghi chú nếu hỏi thêm: buổi thử 21/11 cho thấy người trong phòng khớp mẫu **`0,73–0,88`**, người lạ cao nhất **`0,66`**. Máy chỉ so với những người dự họp đó đã đồng ý, không quét toàn công ty.*

---

## Slide 65 (`Page 66`) — `DIARIZATION & ASR: HOW IT WORKS` (~55 giây)

*Khi hội đồng hỏi: "Chuyển giọng nói thành chữ và biết ai nói làm như thế nào?"*

**Lời nói:**
"Có hai việc tách biệt: biết **nói gì (ASR)** và biết **ai nói (diarization + Voice ID)**. Cả hai chạy hoàn toàn trên máy của nhóm, qua 5 bước:
1. **Record the meeting:** họp trực tuyến thì mỗi người một mic riêng; họp trực tiếp thì dùng chung một mic phòng.
2. **Skip silence (`Silero VAD`):** lọc khoảng lặng, cắt âm thanh thành các đoạn có người nói.
3. **Speech to text (`Gipformer`):** chuyển từng đoạn tiếng Việt thành chữ kèm mốc thời gian bắt đầu và kết thúc.
4. **Who spoke when (`3D-Speaker` diarization):** chỉ cần cho mic phòng — gom các đoạn giống nhau thành `Speaker 1, 2, 3…`.
5. **Put names on speakers (`Voice ID`):** so từng nhóm với dấu vân giọng để gợi ý tên, rồi Thư ký kiểm tra lại.

Riêng **họp trực tuyến bỏ qua bước 4 và 5**, vì mỗi mic riêng đã xác định chính xác ai đang nói. Đầu ra là bản gỡ băng có tên và mốc thời gian trên từng dòng, sẵn sàng cho AI viết dự thảo biên bản."

*Ghi chú nếu hỏi thêm:*
- *Độ chính xác:* trên 3 buổi họp thử mic xa (30–36 phút/buổi), sai từ (**WER**) khoảng **`8,4%`** (giọng đọc rõ ~5%), sai người nói (**DER**) khoảng **`13,3%`**.
- *Tốc độ:* trên máy M1, **1 giờ họp xử lý khoảng 4–6 phút**; họp online câu hiện sau khoảng 4–10 giây.
- *Sao không dùng Google/OpenAI?* Giọng là dữ liệu sinh trắc học — gửi ra ngoài là chuyển dữ liệu nhạy cảm ra nước ngoài.

---

## Slide 66 (`Page 67`) — `DIARIZATION & ASR: OUR IMPROVEMENTS` (~55 giây)

*Khi hội đồng hỏi: "Model mã nguồn mở có sẵn thì nhóm đóng góp kỹ thuật gì?"*

**Lời nói:**
"Ba model đều là mã nguồn mở, nhưng chạy mặc định trên ghi âm họp thật mic xa thì kết quả khá tệ. Nhóm đo trên các buổi họp thử 30–36 phút, bắt từng lỗi và tự hiệu chỉnh 4 điểm:
1. **Tách quá nhiều người nói:** chỉnh lại ngưỡng gom giọng trên ghi âm thật, giảm từ **`41 → 12 voices`**.
2. **Nhóm lặt vặt (tiếng ho, tiếng 'ừ'):** gộp mọi nhóm chiếm **dưới 2%** thời lượng nói vào người nói gần nhất — sai người nói giảm từ **`16,2% → 13,3%`**.
3. **Nghe sai chữ:** chuyển **Gipformer** từ bản 8-bit sang **full precision 32-bit** — sai từ giảm từ **`9,5% → 8,4%`**.
4. **Chữ bị cắt đôi và họp dài chạy chậm:** cắt câu đúng khoảng lặng **`600 ms`** theo nền ồn phòng, và gom theo khối **`30 phút`** thay vì 5 phút — một buổi 80 phút chỉ chạy ASR **`3 lần` thay vì `16 lần`**."

---

## Slide 67 (`Page 68`) — `LIVEKIT: OUR MEETING ROOM` (~55 giây)

*Khi hội đồng hỏi: "Phòng họp trực tuyến dùng công nghệ gì, bảo mật và chịu tải ra sao?"*

**Lời nói:**
"Phòng họp trực tuyến dùng **LiveKit** — máy chủ họp video mã nguồn mở **tự cài trên server của nhóm**, không dùng Zoom hay Google Meet nên dữ liệu cuộc họp luôn nằm trong hệ thống.

- **Cơ chế SFU:** mỗi người gửi hình và tiếng lên server **một lần**, server chuyển tiếp cho mọi người còn lại — giảm tải mạng cho máy khách, hỗ trợ tới **50 người/phòng**.
- **Bảo mật:** chỉ người được mời mới vào được. Backend kiểm tra quyền rồi cấp **vé vào phòng có hạn 10 phút**, ghi rõ quyền mic, camera và chia sẻ màn hình.
- **Mạng yếu & ghi âm:** LiveKit tự hạ chất lượng video khi mạng yếu và tự kết nối lại khi rớt; riêng phần ghi âm là nhóm tự xây, **ghi tách từng mic** để biết chính xác ai nói câu nào.
- **Kiểm thử chịu tải (12/12, server 4 vCPU, 8 GB):** chịu được khoảng **`10` phòng × `6` người (60 user)**, **`6` phòng × `8` người (48 user)**, hoặc **`8` người chia sẻ màn hình đồng thời** với **`0% packet loss`**."

---

## Slide 68 (`Page 69`) — `AI COST = 0` (~40 giây)

*Khi hội đồng hỏi: "Chi phí chạy AI mỗi tháng bao nhiêu?"*

**Lời nói:**
"Toàn bộ 4 việc AI trong hệ thống đều dùng **model mã nguồn mở tự host**, **không gọi API ngoài** nên **chi phí AI = `0 USD/tháng`**:
- Chuyển giọng nói tiếng Việt: **Gipformer 1.5 (Zipformer)** — giấy phép **MIT**.
- Lọc khoảng lặng: **Silero VAD** — giấy phép **MIT**.
- Voice ID & tách người nói: **3D-Speaker ERes2Net** — giấy phép **Apache-2.0**.
- Dự thảo biên bản (LLM): **Qwen2.5 7B Instruct** — giấy phép **Apache-2.0**.

Server AWS hiện tại chỉ thuê tạm để demo và cho hội đồng kiểm thử trong phạm vi đồ án. Khi triển khai thật cho công ty, hệ thống chạy hoàn toàn **in-house trên máy chủ nội bộ**: không cloud, không API key, âm thanh và biên bản không bao giờ rời khỏi công ty."

---

## Checklist trước khi lên sân khấu
- [ ] Bật Speaker Notes ở chế độ Presenter View trên máy chiếu/laptop — bản kịch bản này đầy đủ và khớp số liệu Report 2 ngày 13/12/2026.
- [ ] **Lưu ý deck PPTX hiện tại:** Speaker Notes ở **slide 26 → 32** vẫn đang ghi `[Người nói: Trần Việt Hải]` và note **slide 29** đang bị lặp đoạn `SECRETARY`. Thống nhất phân vai trước khi trình bày (nếu cần có thể sửa note trong PPTX).
- [ ] **Nhảy nhanh slide Q&A (62 → 68):** nhớ số `Page` in trên hình (`63` độ chính xác AI biên bản, `64–65` Voice ID, `66–67` ASR & Diarization, `68` LiveKit, `69` Chi phí AI = 0) để gõ số chuyển thẳng khi hội đồng hỏi.
- [ ] Canh nhịp Phần A: giữ **Slide 16 & 17** khoảng 55s mỗi slide, không đọc hết chữ trên bảng Slide 19 & 20 mà chỉ nêu ý chính và cách xử lý.
- [ ] Canh nhịp Phần B: **Slide 26** nói gọn phần quy ước UML để kịp sang 6 actor còn lại; nhấn mạnh chuỗi xử lý của **Secretary** ở Slide 30 và giới hạn **UC-04** của **Guest** ở Slide 32.
- [ ] Đứng lệch sang một bên khi chỉ timeline (Slide 17), luồng Jira (Slide 22) và sơ đồ UC, tránh che màn chiếu.
- [ ] Chốt đúng tên người nhận mạch: cuối Slide 22 mời **Quang Huy** sang phần III (`Software Requirement Specification`); cuối Slide 32 mời **Hoàng Đức Lộc** sang `Business Flow`.

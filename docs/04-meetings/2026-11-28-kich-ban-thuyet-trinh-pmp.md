# Kịch bản thuyết trình phần PMP (Report 2) và thuyết minh Use Case Diagram

> **Dùng cho:** buổi bảo vệ, phần *Project Management Plan* của deck Canva SEP490-G116 (slide 16 → 23) và phần thuyết minh
> *Use Case Diagram* khi hội đồng hỏi hoặc khi chuyển sang phần yêu cầu.
> **Nguồn số liệu:** [Report 2](../08-reports/Report-2_Project_Management_Plan.md), [Master Use Case Inventory](../01-requirements/00-master-use-case-inventory.md),
> [UC Diagram theo actor](../14-uc-diagram/README.md), [DEVELOPMENT_WORKFLOW](../DEVELOPMENT_WORKFLOW.md). Số trang theo số in trên slide.
> **Cách đọc:** chữ thường là lời nói; **[Chuyển slide]** là lúc bấm; *chữ nghiêng* là ghi chú cho người nói, không đọc ra.
> **Tổng thời lượng phần A:** khoảng 8 phút. Phần B (UC Diagram) khoảng 3–4 phút nếu trình bày đủ, 1 phút nếu rút gọn.

---

# PHẦN A — PROJECT MANAGEMENT PLAN

## Slide 16 — Mở đầu phần PMP (khoảng 20 giây)

"Sau phần giới thiệu, em xin trình bày kế hoạch quản lý dự án, tức Report 2. Phần này trả lời bốn câu hỏi:
nhóm làm theo quy trình nào và theo lịch nào, nhóm dùng công cụ gì, nhóm phối hợp và kiểm soát rủi ro ra sao,
và nhóm bảo đảm chất lượng bằng cách nào."

*Ba ý chính nhắc hội đồng: (1) mô hình lặp, (2) lịch 15 tuần và cách phối hợp, (3) rủi ro và chất lượng.*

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

## Slide 19 — Công cụ (khoảng 40 giây)

"Về công cụ, nhóm chia thành ba nhóm.

Thứ nhất là **nền tảng**: backend ASP.NET Core 10, frontend React 19 với TypeScript và Vite, dữ liệu lưu trên PostgreSQL 17, và Redis cho phiên đăng nhập.

Thứ hai là **kiểm thử và kiểm soát tự động**: xUnit để viết test, Oxlint để kiểm tra mã giao diện, và GitHub Actions chạy tất cả mỗi khi có pull request.
Cấu hình của nhóm coi cảnh báo của trình biên dịch là lỗi, nên mã lỗi không vào được nhánh chính.

Thứ ba là **quản lý và triển khai**: Jira quản lý công việc, Google Drive lưu tài liệu, và hệ thống chạy bằng Docker kèm Caddy trên AWS Lightsail.

Nghĩa là mọi thay đổi đều phải qua kiểm tra tự động trước khi tới người dùng."

*Nếu hỏi vì sao Lightsail: đơn giản, chi phí thấp, dự án không có ngân sách riêng, một server thử nghiệm là đủ.*

## Slide 20 — Kế hoạch giao tiếp (khoảng 50 giây)

"Nhóm có bốn loại cuộc họp chính, mỗi loại có người tham gia, mục đích và thời điểm cố định.

Một, **họp tiến độ** vào thứ Hai, thứ Tư, thứ Sáu lúc 21 giờ, cả nhóm tham gia: báo cáo tiến độ, cập nhật Jira, nêu vướng mắc và rủi ro.

Hai, **họp lập kế hoạch** vào ngày đầu của mỗi vòng lặp: đặt mục tiêu vòng, ước lượng công sức, giao việc cho BA, backend, frontend và tester.

Ba, **xác nhận yêu cầu** trong ba ngày đầu của vòng, giữa PO, BA và Test Lead: chốt yêu cầu và tiêu chí chấp nhận trước khi bắt đầu viết mã.

Bốn, **họp với giảng viên hướng dẫn** vào mỗi thứ Năm: demo phần đã chạy được, xem lại tiến độ và rủi ro, nhận góp ý.

Nhờ vậy yêu cầu được chốt trước khi làm, và có phản hồi mỗi tuần."

*Ngoài bốn cuộc họp trên slide, Report 2 còn có Design Review, Iteration Evaluation, Technical Discussion, Document Review và Quick Communication (Messenger, Zalo). Chỉ nhắc nếu được hỏi.*

## Slide 21 — Quản lý rủi ro (khoảng 60 giây)

"Nhóm nhận diện các rủi ro lớn nhất và đánh giá theo khả năng xảy ra và mức ảnh hưởng. Slide nêu bốn rủi ro tiêu biểu.

Hai rủi ro nặng nhất, cùng ở mức cao-cao, là **phòng họp trực tuyến** và **phạm vi tính năng rộng so với quy mô nhóm**.
Phòng họp có độ phức tạp kỹ thuật cao: kết nối, âm thanh hình ảnh nhiều người. Nhóm xử lý bằng cách làm bản thử sớm trên một media server đã được kiểm chứng,
và có sẵn phương án thu gọn phòng họp nếu chất lượng chưa đủ. Với phạm vi rộng, nhóm làm các tính năng bắt buộc trước, giữ 20% thời gian dự phòng
và cắt tính năng tùy chọn nếu trễ.

Rủi ro thứ ba là **nhận diện người nói tiếng Việt**, ảnh hưởng cao, khả năng trung bình. Nhóm thử sớm trên âm thanh họp thật,
và cho phép người dùng tự sửa bản gỡ băng và nhãn người nói.

Rủi ro thứ tư là **môi trường chạy AI**, ảnh hưởng cao nhưng khả năng thấp, vì mô hình đã chạy tại chỗ trên máy của nhóm, và có máy dự phòng.

Rủi ro nào cũng có phương án dự phòng, và được xem lại ở cuối mỗi vòng lặp."

*Trong Report 2 phần I.6 có 5 rủi ro (R01–R05); rủi ro thứ năm là phân bổ khối lượng không đều giữa các thành viên (Trung bình / Trung bình). Slide gộp lại bốn cái để dễ đọc. Mức Prob/Impact trong Report: R01 Cao/Cao, R02 Trung bình/Cao, R03 Thấp/Cao, R04 Cao/Cao, R05 Trung bình/Trung bình.*

## Slide 22 — Quản lý chất lượng (khoảng 50 giây)

"Chất lượng được kiểm soát qua **sáu bước**, theo thứ tự.

Bước một, **yêu cầu rõ ràng**: mỗi Use Case có tiêu chí chấp nhận ghi trên Jira trước khi làm.
Bước hai, **thực hiện**: backend và frontend cùng tích hợp Use Case.
Bước ba, **review**: có người xem lại thay đổi trước khi merge.
Bước bốn, **kiểm thử**: tester kiểm tra luồng chính, các trường hợp biên và lỗi quan trọng.
Bước năm, **kiểm thử lại**: lỗi đã sửa được kiểm tra lại.
Bước sáu, **hoàn thành**: chỉ khi tài liệu, test và Jira đều xong.

Một Use Case chưa đủ cả ba thứ đó thì chưa được tính là Done."

*Mục tiêu đã đặt trong Report 2: độ phủ unit test từ 70% trở lên (thực tế 72%), hoàn thành yêu cầu từ 90% (thực tế 93%).*

## Slide 23 — Quản lý công việc (khoảng 45 giây)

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

**2. Vì sao Review Defects là 142 trong khi kế hoạch chỉ 30?**
*Chỉ số này vượt xa mục tiêu; hãy chuẩn bị trước.* Gợi ý cách nói: lỗi được bắt ở bước review tài liệu và pull request là lỗi bắt **sớm**, trước khi test, nên chi phí sửa thấp.
Unit test chỉ 1 lỗi (kế hoạch 40) cho thấy lỗi đã bị chặn từ review. **Hãy xác nhận cách diễn giải này với Test Lead (HuyNT) trước buổi bảo vệ**, vì tài liệu không ghi nguyên nhân.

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

---

# GHI CHÚ KHI TẬP

- Slide Tools vẫn in "Page 21" (Canva không tự đổi số trang); nếu hội đồng để ý, nói là số trang theo bản gốc.
- Slide Quality hiện có **6 bước**; bản Report 2 chỉ mô tả Quality theo các cấp kiểm thử (đơn vị, tích hợp, hệ thống, nghiệm thu). Nếu hỏi, nối sáu bước với năm cấp đó: "kiểm thử" ở slide gồm unit, integration, system; "hoàn thành" gồm nghiệm thu với PO.
- Ảnh Jira trên slide Task Management là ảnh chụp thật của nhóm; sẵn sàng mở Jira để chứng minh nếu được hỏi.
- Tên và số liệu ở trên lấy từ Report 2 bản 26/11/2026; nếu Report đổi, cập nhật lại tại đây.

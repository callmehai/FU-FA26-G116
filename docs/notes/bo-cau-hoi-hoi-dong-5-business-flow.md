# Bộ Câu Hỏi Phản Biện Hội Đồng — 5 Luồng Nghiệp Vụ Chính (BF-01 → BF-05)

> **Góc nhìn phản biện:** Thành viên Hội đồng Bảo vệ Đồ án Tốt nghiệp (ngành Kỹ thuật Phần mềm) — đọc **đúng 5 sơ đồ Swimlane `BF-01` → `BF-05`** trong phần *Main Business Flow* (chưa biết code hay quy tắc ngầm bên trong), đặt câu hỏi xoáy trực diện vào các lỗ hổng trên sơ đồ, xung đột quyền hạn, ngoại lệ thực tế và mâu thuẫn liên luồng.
>
> **Nguồn sơ đồ đã đọc:**
> - `BF-01`: System Access & Administration
> - `BF-02`: Meeting Preparation, Approval & Participant Coordination
> - `BF-03`: Meeting Execution & Decision Making
> - `BF-04`: Post-Meeting Processing & Formal Records
> - `BF-05`: Meeting Document Sharing & Review

---

## Flow 1 — System Access & Administration (`BF-01`)

**Swimlanes trên sơ đồ:** `System Admin` | `User` | `TrustCabinet` | `OAuth Provider`

### 1. Logic & tính liền mạch của flow
1. **Chuỗi khởi tạo cứng nhắc & thiếu luồng cấp mật khẩu lần đầu:** Trên sơ đồ, 4 bước của `System Admin` nối tuần tự từ `Create / Manage Custom Role` → `Configure Role Permissions` → `Create / Update User Account` → `Assign System Role` rồi `User` sang thẳng `Enter Email & Password`. Thực tế thêm một nhân sự mới vào vai trò có sẵn thì Admin có phải đi qua 2 bước đầu không? Quan trọng hơn: khi Admin tạo tài khoản mới, **mật khẩu ban đầu sinh ra ở đâu và chuyển cho User bằng cách nào**? Nếu User quên mật khẩu thì thoát ở đâu khi trên sơ đồ không hề có nhánh khôi phục mật khẩu?
   - *Câu hỏi vặn lại (Follow-up):* Nếu nói Admin đặt mật khẩu tạm rồi gửi cho nhân viên, vậy Admin biết mật khẩu của nhân viên à? Còn nếu gửi link đặt mật khẩu qua email thì tại sao `OAuth Provider` có swimlane riêng trên `BF-01` mà dịch vụ Email lại không xuất hiện?
2. **Thứ tự kiểm tra Rate-Limit ngược đời & vòng lặp không lối thoát:** Nhìn nhánh sai mật khẩu: `Credentials Valid? [No]` → `Show Error` → `Per-Minute Limit Exceeded?` → `Show Rate-Limit Error` → nối thẳng mũi tên quay về `Enter Email & Password`. Tại sao hệ thống lại đi kiểm tra mật khẩu trước rồi mới xét vượt giới hạn mỗi phút? Nếu kẻ tấn công bắn hàng nghìn request/phút, hệ thống vẫn tốn tài nguyên băm/so khớp mật khẩu xong mới xét rate-limit sao? Và tại sao nhánh Google lỗi thì đi tới `End`, còn nhánh Email/Password lỗi lại vẽ vòng lặp vĩnh viễn không có đường kết thúc?
3. **Lộ trạng thái tài khoản qua thứ tự rẽ nhánh:** Sơ đồ kiểm tra `Credentials Valid? [Yes]` trước rồi mới kiểm tra `Account Active? [No]`. Điều này có nghĩa là nếu một tài khoản đã bị vô hiệu hóa, nhập sai mật khẩu sẽ nhận lỗi khác với nhập đúng mật khẩu — vô tình xác nhận cho bên ngoài biết mật khẩu đó là **đúng** dù tài khoản đang khóa. Nhóm bảo vệ thiết kế này thế nào?

### 2. Phân quyền & vai trò (Role/Actor)
4. **Quyền lực tuyệt đối của `System Admin` (Ai canh giữ người gác cổng?):** `System Admin` vừa tự tạo Custom Role, tự cấu hình quyền, tự gán Role, và hệ thống chỉ `Write Audit Log`. Nếu `System Admin` tự cấp cho mình mọi quyền nghiệp vụ để vào đọc tài liệu/biên bản cuộc họp **Mật** của Ban Giám đốc, hoặc một Admin vô hiệu hóa tài khoản của Admin còn lại (thậm chí tự gỡ nhầm quyền quản trị của chính mình), hệ thống chặn thế nào? Chính `System Admin` có xóa hoặc sửa được `Audit Log` không?

### 3. Ngoại lệ & Edge cases nghiệp vụ
5. **Đổi quyền / khóa tài khoản khi phiên làm việc đang sống:** Bước cuối của hệ thống là `Sign In & Load Role Permissions` (nạp quyền lúc đăng nhập). Nếu một User đã đăng nhập từ sáng và đang ở trong phòng họp (`BF-03`) hoặc chuẩn bị duyệt cuộc họp (`BF-02`), đúng lúc đó `System Admin` thu hồi quyền hoặc chuyển `Account Active = No` thì phiên đang mở bị cắt ngay lập tức hay User vẫn thao tác tiếp được cho tới khi hết hạn phiên?
6. **Liên kết Google Account (`Linked to Internal Account?`):** Hệ thống đối chiếu danh tính từ `OAuth Provider` với tài khoản nội bộ theo tiêu chí nào (email trùng khớp tự động hay phải liên kết thủ công trước)? Nếu nhân sự dùng Google Workspace công ty bị thu hồi email rồi cấp lại cho người mới trùng tên viết tắt, hoặc tài khoản nội bộ ban đầu tạo bằng mật khẩu nay bấm `Sign in with Google` lần đầu thì hệ thống tự gộp hay từ chối?

### 4. Tính thực tế của bài toán
7. **Hiệu quả của giới hạn theo phút (`Per-Minute Limit`) thay vì khóa tài khoản:** Tại sao nhóm chỉ chặn theo phút mà không khóa tài khoản sau N lần sai liên tiếp? Nếu kẻ tấn công rải đều mỗi phút thử 3–4 mật khẩu (dưới ngưỡng rate-limit mỗi phút) suốt cả đêm thì cơ chế của nhóm có chặn được dò mật khẩu (slow brute-force) không?

---

## Flow 2 — Meeting Preparation, Approval & Participant Coordination (`BF-02`)

**Swimlanes trên sơ đồ:** `Member (Meeting Creator)` | `Chair / Secretary` | `TrustCabinet` | `Approver` | `Participant / Guest` | `Resend Email`

### 1. Logic & tính liền mạch của flow
1. **Nhánh tìm giờ chung (`Find Common Time Slot?`) bỏ rơi thông tin bắt buộc của cuộc họp:** Ở nhánh `No`, ô `Create Meeting` yêu cầu nhập đủ `(schedule, mode, location, sensitivity, participants)`. Nhưng ở nhánh `Yes`, `Member` chỉ nhập `(invitees, duration, date range)` rồi chọn khung giờ `Select Slot & Confirm Draft` là nhảy thẳng vào `Save Meeting as Draft`! Vậy bản nháp sinh từ nhánh tìm giờ lấy **tiêu đề, hình thức họp (Online/Offline/Hybrid), phòng họp, độ mật và ai làm Chair** ở đâu ra?
2. **Nghịch lý "Con gà - Quả trứng" ở lane `Chair / Secretary`:** Ngay sau `Save Meeting as Draft`, luồng nhảy sang lane `Chair / Secretary` để `Manage Participants` → `Assign Meeting Roles (Chair, Secretary, Member)` → `Prepare Agenda` → `Add Documents`. Nhưng trên sơ đồ không hề có bước thông báo cho Chair/Secretary lúc lưu nháp — làm sao họ biết có bản nháp mà vào chuẩn bị? Nghiêm trọng hơn: đến tận bước `Publish Meeting` ở gần cuối luồng hệ thống mới kiểm tra `Chair & Secretary Assigned? [No]` → đẩy sang `Chair / Secretary` để `Assign Missing Meeting Role`. Nếu lúc đó **chưa có cả Chair lẫn Secretary**, ai là người đứng ở cái lane `Chair / Secretary` đó để tự gán vai trò còn thiếu?
3. **Vòng lặp bị từ chối (`Approve Meeting? [No]`) bỏ qua người soạn nội dung và khóa cứng người duyệt:** Khi bị từ chối, luồng đi `Notify Creator` → `Edit Meeting` (`Member`) → quay thẳng về `Submit for Approval`, bỏ qua cả lane `Chair / Secretary` lẫn ô `Select Approver`. Nếu `Approver` từ chối vì **chương trình nghị sự sơ sài, thiếu tài liệu tờ trình hoặc mời thừa Guest** (những thứ thuộc lane `Chair / Secretary`), hoặc `Approver` cũ nghỉ phép cần chọn người duyệt khác, thì `Member` xử lý kiểu gì?
4. **Vị trí phi thực tế của `Reschedule` và `Cancel`:** Trên sơ đồ, `Reschedule Needed?` và `Cancel Meeting?` chỉ xuất hiện ở cuối luồng, **sau khi** người tham dự đã `Accept / Decline Invitation`. Thế cuộc họp đang ở `Draft`, đang nằm chờ `WaitingApproval`, vừa `Approved`, hoặc vừa `Published` nhưng chưa ai mở mail phản hồi thì không được phép hủy hay dời lịch sao?

### 2. Phân quyền & vai trò (Role/Actor)
5. **Lỗ hổng quản trị "Tự chọn người duyệt" (`Select Approver`):** Tại sao `Member (Meeting Creator)` lại được tự chọn `Approver` cho cuộc họp của mình? Nếu người tạo cuộc họp đồng thời có quyền duyệt và **tự chọn chính mình làm `Approver`**, hoặc cố tình chọn một người duyệt không liên quan để lách quy trình phê duyệt cuộc họp Mật / tốn kém phòng họp thì hệ thống ngăn chặn xung đột lợi ích này thế nào?
6. **Chia cắt quyền hạn bất hợp lý giữa `Meeting Creator` và `Chair`:** Ngoài đời thực, Chủ tọa (`Chair` — thường là cấp lãnh đạo chủ trì cuộc họp) là người quyết định họp lúc nào, hoãn hay hủy. Nhưng trên `BF-02`, toàn bộ quyền `Submit for Approval`, `Publish Meeting`, `Reschedule Meeting` và `Cancel Meeting` chỉ nằm trong lane `Member (Meeting Creator)` (một chuyên viên tạo lịch ban đầu). Nếu chuyên viên đó nghỉ ốm đúng ngày cần dời lịch hoặc công bố cuộc họp khẩn, cả Chủ tọa lẫn Thư ký đều bó tay đứng nhìn sao?

### 3. Ngoại lệ & Edge cases nghiệp vụ
7. **Dời lịch nhưng khóa phản hồi tham dự:** Sau bước `Reschedule Meeting` → `Send Schedule Update Emails`, mũi tên đi thẳng xuống `Cancel Meeting?` mà **không** quay lại `Accept / Decline Invitation`. Tức là một đại biểu đã bấm *Accept* lịch họp sáng thứ Tư, giờ bị dời sang sáng thứ Bảy (họ đi công tác), hệ thống vẫn giữ nguyên trạng thái họ sẽ tham dự (*Accepted*) và không cho đổi sang *Declined* sao? Ngược lại người từng bận ở giờ cũ nhưng rảnh ở giờ mới cũng không được sửa lại thành *Accepted*?
8. **Thay đổi nội dung sau khi đã `Approved` (Lách cửa hậu phê duyệt):** Sau khi `Approver` đã gật đầu duyệt (`Set Meeting to Approved`), trước hoặc sau khi `Publish`, `Chair / Secretary` có được phép thêm bớt `Guest` bên ngoài, đổi độ mật, sửa toàn bộ `Agenda` hoặc `Member` dời giờ họp sang tuần khác **mà không cần quay lại `Approver` duyệt lại** không? Nếu cho sửa tự do sau khi duyệt thì bước `Approve Meeting` sinh ra để duyệt cái gì?
9. **Rò rỉ lịch kín khi `Find Common Time Slot`:** Hệ thống dựa vào đâu để biết ai rảnh ai bận ở bước `Slot Fits Everyone?`? Nếu Lãnh đạo A có một cuộc họp **Mật** từ 9h–11h, một nhân viên bình thường dùng chức năng tìm giờ chung nhét tên Lãnh đạo A vào để dò xem khung nào hệ thống báo bận (`Show Slots with Most People Free`), vậy có làm lộ lịch sinh hoạt/lịch họp kín của lãnh đạo không?
10. **Lỗi dịch vụ ngoài (`Resend Email`) và số phận của `Guest`:** Khi bấm `Publish` hoặc `Cancel`, nếu `Resend Email` chết hoặc email của `Guest` bị nhập sai 1 ký tự nên bounce, cuộc họp vẫn mang trạng thái `Published` chứ? Nhân sự nội bộ còn mở app xem được, chứ `Guest` không có tài khoản nội bộ (phụ thuộc 100% vào link xác minh email) sẽ bị kẹt hoàn toàn ngoài cổng — lúc đó ai biết mail lỗi để sửa email Guest và gửi lại?

---

## Flow 3 — Meeting Execution & Decision Making (`BF-03`)

**Swimlanes trên sơ đồ:** `Participant / Guest` | `Chair` | `TrustCabinet` | `Secretary`

### 1. Logic & tính liền mạch của flow
1. **Điểm danh và ghi âm đóng cứng một lần ở đầu buổi:** Trên sơ đồ, `Record Official Attendance` và `Start Room Recording` là hai bước tuần tự diễn ra đúng một lần trước khi vào vòng lặp `Agenda`. Thực tế họp hành luôn có người vào muộn sau 30 phút, người xin về sớm trước khi biểu quyết, hoặc cuộc họp có phần thảo luận nhạy cảm cần **tạm dừng ghi âm** giữa chừng rồi bật lại. Luồng tuần tự một chiều này xử lý các tình huống động đó ra sao?
2. **Họp Online nhưng lại bắt Thư ký `Start Room Recording`:** Nhìn nhánh `Online / Hybrid Meeting? [Yes]` → `Join Online Meeting Room` → đi thẳng xuống `Secretary: Start Room Recording (attendees informed)` → `Record Speech & Transcribe`. Nếu cuộc họp thuần **Online** (100% ngồi tại nhà qua mạng, không có phòng họp vật lý nào cả), "Room Recording" ở đây là ghi cái gì? Và cụm từ `(attendees informed)` kiểm chứng thế nào — nếu một người tham dự tuyên bố **không đồng ý cho ghi âm giọng nói của mình** thì Thư ký có bật ghi âm được không, hay phải đuổi người đó ra khỏi phòng?
3. **Bẫy vòng lặp `More Agenda Items?` trước khi `End Meeting`:** Theo mũi tên sơ đồ, chỉ khi `Complete Agenda Item` và `More Agenda Items? [No]` thì mới đi tới được `End Meeting`. Trong thực tế:
   - Nếu cuộc họp hết giờ, Chủ tọa muốn kết thúc sớm khi vẫn còn 2 mục Agenda chưa bàn tới (hoặc đang mở dở một cuộc biểu quyết chưa đóng), hệ thống có chặn nút `End Meeting` không?
   - Nếu cuộc họp khẩn không nhập mục Agenda nào từ đầu (0 mục), hoặc một mục đã bấm `Complete` nhưng 5 phút sau phát hiện cần bàn bổ sung muốn mở lại thì luồng chạy tiếp thế nào?

### 2. Phân quyền & vai trò (Role/Actor)
4. **Mâu thuẫn giữa Kiểm phiếu tự động (`Tally Votes`) và Kết luận chủ quan của Chủ tọa (`Record Vote Conclusion`):** Hệ thống đã tự `Tally Votes & Show Result`, nhưng ngay sau đó `Chair` lại tự chọn kết luận `Passed / Not Passed / Deferred`. Hội đồng hỏi thẳng: Nếu kết quả kiểm phiếu là **10% Đồng ý – 90% Không đồng ý**, hệ thống có cho phép `Chair` bấm chọn kết luận là **`Passed` (Thông qua)** không?
   - *Câu hỏi vặn lại (Follow-up):* Nếu trả lời là "Cho phép vì Chủ tọa có quyền quyết định cuối cùng", vậy tổ chức biểu quyết trên hệ thống chỉ để tham khảo cho vui chứ không có ràng buộc nghiệp vụ nào à? Còn nếu trả lời là "Hệ thống chặn", vậy công thức quá bán (50%+1 trên tổng người mời, trên số người có mặt điểm danh, hay trên số phiếu hợp lệ) được quy định thế nào?
5. **Quyền bỏ phiếu của `Guest` (Khách mời ngoài tổ chức):** Sơ đồ xếp chung `Participant / Guest` vào ô `Confirm Reading Vote Documents & Cast Vote`. Trong quản trị doanh nghiệp/cơ quan, khách mời bên ngoài (đối tác, chuyên gia tư vấn, nhà thầu) được mời vào báo cáo tại sao lại được **bỏ phiếu biểu quyết** quyết định nội bộ ngang hàng thành viên chính thức? Hệ thống tách bạch quyền bầu của `Guest` với `Participant` ở đâu?
6. **Điểm nghẽn đơn lẻ (Single Point of Failure) ở vai trò `Chair`:** Gần như mọi thao tác điều khiển trên `BF-03` (`Start Meeting`, `Start Agenda Item`, `Open Vote`, `Close Vote`, `Record Vote Conclusion`, `Complete Agenda Item`, `End Meeting`) đều khóa cứng vào duy nhất lane `Chair`. Nếu đang họp Online mà `Chair` mất điện/đứt cáp quang văng khỏi phòng (hoặc bận đột xuất ủy quyền miệng cho cấp phó ngồi cạnh điều hành tiếp), cuộc họp bị tê liệt hoàn toàn vì không ai khác bấm chuyển mục hay kết thúc họp được sao?

### 3. Ngoại lệ & Edge cases nghiệp vụ
7. **Không có điều kiện túc số (Quorum) & nghịch lý "Vắng mặt vẫn bỏ phiếu":** Kết nối `Join Online Meeting Room`, `Record Official Attendance` và `Cast Vote` trên sơ đồ hoàn toàn không có cổng kiểm tra chéo. Chuyện gì xảy ra nếu:
   - Cuộc họp 30 người chỉ có 2 người có mặt mà vẫn mở Vote thông qua nghị quyết?
   - Một người bị Thư ký tích điểm danh là **Vắng mặt (`Absent`)** (hoặc đã bấm *Decline* lời mời ở `BF-02`, hoặc chưa hề vào phòng họp Online), nhưng họ vẫn mở app trên điện thoại thấy phiên Vote đang mở và bấm `Cast Vote` từ xa — hệ thống có nhận lá phiếu đó không?
8. **Tính thực chất của bước `Confirm Reading Vote Documents` & bài toán họp Offline:**
   - Người dùng không mở file tài liệu lên xem trang nào mà chỉ tích thẳng ô "Tôi đã đọc" để bấm bỏ phiếu ngay trong 2 giây có lách qua được không?
   - Nếu cuộc họp là **In-Person (họp trực tiếp tại phòng hội trường, nhánh `Online / Hybrid? [No]`)**, các đại biểu lớn tuổi không mang laptop vào phòng họp thì họ lấy thiết bị đâu ra để bấm `Confirm Reading Vote Documents & Cast Vote` trên hệ thống? Thư ký có nhập phiếu giấy hộ được không?

---

## Flow 4 — Post-Meeting Processing & Formal Records (`BF-04`)

**Swimlanes trên sơ đồ:** `AI Drafting Service` | `TrustCabinet` | `Secretary` | `Chair` | `Authorized User`

### 1. Logic & tính liền mạch của flow
1. **Đường cụt khi cuộc họp không có bất kỳ bản ghi âm nào:** Nhìn ngay đầu luồng: `Audio File to Upload? [No]` dẫn thẳng vào `Transcribe Audio (speakers, Voice ID)`! Thế nếu cuộc họp trực tiếp (hoặc cả họp Online) **không ghi âm và cũng không có file audio nào tải lên**, đi vào `Transcribe Audio` thì hệ thống gỡ băng từ khoảng không à? Và nếu file ghi âm hỏng hoàn toàn khiến `Processing Successful? [No]` lặp mãi ở `Allow Retry`, Thư ký không có bất kỳ lối rẽ nào để **bỏ qua bước gỡ băng / bỏ qua AI** mà gõ biên bản thủ công sao?
2. **Quy trình 2 tầng chồng chéo (`Summary` rồi mới tới `Minutes`):** Tại sao Thư ký phải bấm `Generate Summary` (AI viết dự thảo 3 mục) → chính Thư ký tự bấm **`Review, Edit & Approve Summary`** → rồi ngay dưới lại bấm `Generate Minutes` (`Fill Fixed Minutes Template`) → lại `Review & Edit Minutes` → rồi mới gửi `Chair` duyệt?
   - Tại sao người soạn (`Secretary`) lại tự "Approve" bản Summary do mình vừa sửa? Ai cần cái trạng thái "Approved Summary" đó khi đằng nào ngay bước sau cũng đổ sang Minutes để sửa tiếp?
   - Nếu Thư ký sửa nội dung ở bước `Review & Edit Minutes` khác hẳn với bản `Summary` vừa duyệt ở trên, hai văn bản cùng một cuộc họp sẽ lệch nhau — lúc đó bản nào là sự thật?
3. **Vòng trả lại biên bản (`Minutes Acceptable? [No]`) cụt đường về dữ liệu gốc:** Khi `Chair` không đồng ý biên bản, mũi tên `No` chỉ quay về ô `Review & Edit Minutes` (thậm chí không thấy bước bắt buộc nhập lý do trả lại). Nếu `Chair` trả lại vì phát hiện sai người phát biểu trong `Transcript` hoặc tóm tắt `Summary` sai bản chất, Thư ký có quay ngược lên sửa lại `Transcript` / `Summary` để sinh lại biên bản được không, hay một khi đã qua bước dưới là khóa chết bước trên?

### 2. Phân quyền & vai trò (Role/Actor)
4. **Nguồn gốc hợp pháp và quyền riêng tư của `Voice ID`:** Đột nhiên ở `BF-04` xuất hiện chữ `Transcribe Audio (speakers, Voice ID)` trong khi từ `BF-01` đến `BF-03` không có bất kỳ luồng nào thu thập mẫu giọng nói hay xin sự đồng ý xử lý dữ liệu sinh trắc học giọng nói của người dùng! Mẫu giọng lấy ở đâu, ai thu, và với `Guest` bên ngoài thì nhận diện kiểu gì? Ngoài ra, ở bước `Review Transcript & Assign Speakers`, nếu Thư ký gán nhầm (hoặc cố tình gán khống) một phát ngôn gây tranh cãi cho thành viên A, thành viên A có được xem/xác nhận lời nói của mình trước khi đóng dấu ban hành không?
5. **Giá trị pháp lý của biên bản "Duyệt 1 chữ, không chữ ký":** Một biên bản cuộc họp chính thức thông thường bắt buộc có tối thiểu **chữ ký của Thư ký (người ghi biên bản) và Chủ tọa (người chủ trì)**, thậm chí chữ ký số để chống chối bỏ khi xuất file ra ngoài hệ thống. Trên `BF-04`, `Chair` chỉ bấm một nút `Approve & Issue Minutes` là hệ thống khóa bản ghi trong DB. Khi xuất biên bản này ra file gửi cơ quan kiểm tra hoặc lưu hồ sơ giấy, lấy gì chứng minh văn bản đó không bị chỉnh sửa sau khi tải về?
6. **Ai thực sự nằm trong nhóm `Authorized User` ở cuối luồng?** Lane cuối vẽ `Authorized User → Access Meeting Records`. Hãy trả lời rạch ròi từng đối tượng sau có được đọc và tải **Bản ghi âm, Bản gỡ băng, Tóm tắt và Biên bản đã ban hành** hay không (nhất là với cuộc họp **Mật**):
   - Người được mời nhưng bấm *Decline* ở `BF-02` hoặc *Absent* ở `BF-03`?
   - `Meeting Creator` và `Approver` ở `BF-02` (nếu họ không phải thành viên tham dự cuộc họp)?
   - `Guest` bên ngoài đã trực tiếp tham gia họp và bỏ phiếu ở `BF-03`?

### 3. Ngoại lệ & Edge cases nghiệp vụ
7. **Sai sót sau khi đã khóa biên bản (`Lock Issued Minutes`):** Sơ đồ chốt hạ bằng `Lock Issued Minutes` → `Notify Readers (in-app & email)` → `End`. Thực tế không hiếm cảnh vừa ban hành biên bản gửi mail xong 10 phút thì phát hiện gõ sai số tiền từ 1 tỷ thành 10 tỷ hoặc ghi thiếu tên một đại biểu. Đã `Lock` cứng rồi thì xử lý thế nào? Cho Admin chọc DB mở khóa sửa đè (mất dấu vết pháp lý) hay phải lập biên bản đính chính mới, và những người đã nhận email bản sai trước đó được thông báo thu hồi/thay thế ra sao?
8. **Chống AI "ảo giác" (Hallucination) làm sai lệch quyết định cuộc họp:** `AI Drafting Service` viết `Three-Section Draft` từ lời nói tự nhiên trong phòng họp (nơi có rất nhiều câu bàn ra tán vào, nói đùa, đề xuất bị bác bỏ). Làm sao hệ thống đảm bảo AI không lấy nhầm một ý kiến cá nhân lúc tranh luận để viết thành **kết luận cuộc họp**, hoặc bịa sai con số biểu quyết vốn đã được hệ thống chốt cứng ở `BF-03`?
9. **Trùng lặp nguồn âm thanh:** Ở `BF-03` hệ thống đã `Record Speech & Transcribe` trực tiếp trong lúc họp; sang đầu `BF-04` Thư ký lại chọn `Audio File to Upload? [Yes]` và tải thêm 1 file ghi âm toàn buổi họp lên. Hệ thống gộp hai nguồn này thế nào để bản gỡ băng không bị nhân đôi từng câu nói?

---

## Flow 5 — Meeting Document Sharing & Review (`BF-05`)

**Swimlanes trên sơ đồ:** `Chair / Secretary` | `TrustCabinet` | `Participant / Guest`

### 1. Logic & tính liền mạch của flow
1. **Lỗ hổng đi đường tắt qua `Personal Library` bỏ qua bước Validate:** Nhìn rất rõ trên sơ đồ: nhánh `Upload from Computer` phải đi qua `Validate Format, Size & Quota` → `File Valid?`, nhưng nhánh `Select from Personal Library` lại **nối thẳng vào `Save / Update Meeting Documents`**, bỏ qua hoàn toàn bước kiểm tra! Nếu mỗi cuộc họp có hạn mức dung lượng tối đa (Meeting Quota), người dùng chỉ cần đẩy 50 file nặng lên kho cá nhân rồi chọn gắn sang cuộc họp là vượt rào kiểm tra Quota cuộc họp sao? Và bản thân `Personal Library` được tải lên, giới hạn dung lượng và dọn rác ở luồng nào?
2. **Kiểm tra quyền xong nhưng không có nhánh chặn (`Check Access & Serve Document`):** Ô `Check Access & Serve Document` vẽ dạng hành động tuần tự nối thẳng xuống `Comment / Confirm Read?`, không hề có nút quyết định `Access Granted? [Yes/No]`. Vậy khi một người không đủ quyền (ví dụ người vừa bị gỡ khỏi cuộc họp, hoặc Guest bấm link cũ của cuộc họp đã thu hồi) mở tài liệu thì hệ thống phản ứng thế nào?
3. **Đánh tráo tài liệu sau khi người tham dự đã `Confirm Read`:** Ô `Save / Update Meeting Documents` cho phép **Update** tài liệu, trong khi ở `BF-03` việc `Confirm Reading Vote Documents` là điều kiện bắt buộc trước khi bỏ phiếu. Chuyện gì xảy ra nếu 10 thành viên đã bấm `Confirm Read` và `Comment` vào bản dự thảo A lúc 8h sáng, nhưng lúc 8h55 (5 phút trước khi mở Vote) `Secretary` bấm **Update** thay nội dung file A thành bản B có điều khoản bất lợi:
   - Hệ thống có tự động hủy trạng thái `Read Confirmation` cũ để bắt mọi người đọc lại bản B trước khi bỏ phiếu không?
   - Các `Comment` đã góp ý cho bản A có bị lệch ngữ cảnh khi nằm trên bản B không?

### 2. Phân quyền & vai trò (Role/Actor)
4. **Nút cổ chai ở `Chair / Secretary` đối với người báo cáo chuyên môn (`Presenter`):** Tại sao một thành viên được giao trình bày mục nghị sự số 3 (hoặc chính `Meeting Creator` ở `BF-02`) lại không có quyền tự tải tài liệu báo cáo của mình lên mục đó trên `BF-05`, mà mọi tài liệu của cả chục phòng ban đều phải gửi ngoài luồng (Zalo/Email) cho `Chair / Secretary` tải hộ?
5. **Phân quyền xem, tải về và bình luận tài liệu đối với cuộc họp Mật & `Guest`:** Khi cuộc họp đặt độ nhạy cảm là **Mật** (hoặc Nội bộ), `Participant` và `Guest` mở tài liệu ở bước `Open Meeting Documents` là xem trực tiếp trên trình duyệt hay được tải file gốc về máy? Nếu cho tải file về máy cá nhân thì nhãn "Họp Mật" có còn tác dụng bảo vệ tài liệu không? Và `Guest` bên ngoài có đọc được hết toàn bộ chuỗi `Comment` tranh luận nội bộ của nhân viên công ty trên tài liệu đó không?

### 3. Ngoại lệ & Edge cases nghiệp vụ
6. **Giới hạn thời điểm của `BF-05` theo vòng đời cuộc họp:** Sơ đồ `BF-05` đứng độc lập, không ghi rõ trạng thái cuộc họp ở đầu vào. Vậy khi cuộc họp đang chờ `Approver` duyệt (`WaitingApproval`), khi phiên biểu quyết gắn tài liệu đó đang mở (`Open Vote`), hoặc khi cuộc họp đã `Ended` / đã ban hành biên bản khóa cứng ở `BF-04`, người ta có còn được thêm/sửa/xóa tài liệu, gỡ link khỏi Vote hoặc viết thêm `Comment` mới vào tài liệu nữa không?
7. **Mối liên kết giữa `Personal Library` và `Meeting Documents` khi xóa gốc:** Khi chọn `Select from Personal Library` gắn vào cuộc họp, dữ liệu file được nhân bản độc lập cho cuộc họp hay dùng chung một file gốc? Nếu sau cuộc họp, nhân viên dọn dẹp kho cá nhân và bấm **Xóa file** trong `Personal Library`, tài liệu nằm trong hồ sơ lưu trữ chính thức của cuộc họp có bị biến mất theo không?

---

## Phần Tổng Hợp Liên Flow (`BF-01` ↔ `BF-02` ↔ `BF-03` ↔ `BF-04` ↔ `BF-05`)

> *Đây là nhóm câu hỏi "chốt hạ" ở Bước 4 của Hội đồng, đánh thẳng vào các khoảng trống chuyển giao và sự mâu thuẫn khi ghép cả 5 sơ đồ lại thành một hệ thống duy nhất.*

### Câu tổng hợp 1 — "Khoảng trống vô hình" của đối tượng Biểu quyết (`Draft Vote` sinh ra ở đâu?)
Khi ghép `BF-02`, `BF-05` và `BF-03` lại với nhau xuất hiện một điểm đứt gãy rất rõ:
- Ở `BF-02` (chuẩn bị họp): chỉ có chuẩn bị `Participants`, `Roles`, `Agenda`, `Documents` — **hoàn toàn không có bước tạo dự thảo biểu quyết (`Draft Vote`)**.
- Sang `BF-05` (tài liệu): bỗng dưng có nút rẽ nhánh `Link to Agenda / Draft Vote?` (gắn tài liệu vào dự thảo biểu quyết).
- Sang `BF-03` (trong cuộc họp): `Chair` chỉ có hành động `Open Vote` chứ không có bước soạn câu hỏi, phương án chọn, phiếu kín/công khai hay đối tượng được bầu.
👉 **Hỏi:** Rốt cuộc một phiên biểu quyết được khởi tạo ở thời điểm nào, ai được tạo, cấu hình những gì, và nếu ngay giữa cuộc họp (`BF-03`) phát sinh tranh luận cần tạo nóng một cuộc biểu quyết mới chưa chuẩn bị trước thì luồng xử lý ra sao?

### Câu tổng hợp 2 — Sự biến mất và bất nhất về quyền lực giữa các Actor qua từng giai đoạn
Theo dõi đường đi của các vai trò xuyên suốt 5 luồng:
- `Member (Meeting Creator)` nắm toàn quyền sinh sát ở `BF-02` (chọn người duyệt, gửi duyệt, công bố, dời lịch, hủy họp), nhưng sang `BF-03`, `BF-04`, `BF-05` thì **biến mất hoàn toàn**. Điều gì xảy ra nếu ở bước `Manage Participants` của `BF-02`, `Chair / Secretary` gỡ luôn `Meeting Creator` ra khỏi cuộc họp hoặc không gán vai trò gì cho họ?
- `Guest` xuất hiện từ `BF-02`, được vào phòng họp, đọc tài liệu, bình luận và **bỏ phiếu biểu quyết** như thành viên ở `BF-03` và `BF-05`, nhưng sang `BF-04` lại biến mất. Một người được trao quyền bỏ phiếu quyết định tại sao lại bị cắt quyền xem biên bản ghi nhận kết quả biểu quyết đó (hoặc nếu cho xem thì cơ chế định danh phiên của Guest kéo dài bao lâu sau khi họp xong)?
- Nếu `System Admin` ở `BF-01` vô hiệu hóa tài khoản của `Chair` duy nhất (hoặc `Approver` duy nhất, hoặc `Meeting Creator`) **đúng lúc cuộc họp đang nằm lưng chừng giữa `BF-02` → `BF-03` → `BF-04`**, ai là người có quyền giải cứu cuộc họp và biên bản đang bị kẹt cứng ở trạng thái trung gian?

### Câu tổng hợp 3 — Tính toàn vẹn và đồng bộ trạng thái "Khóa hồ sơ" sau cuộc họp
Một cuộc họp đi trọn 5 flow tạo ra một chuỗi dữ liệu ràng buộc chặt với nhau: *Điểm danh (`BF-03`) + Tài liệu & Xác nhận đã đọc (`BF-05`) + Kết quả kiểm phiếu & Kết luận nghị sự (`BF-03`) + Bản ghi âm, Bản gỡ băng & Tóm tắt AI (`BF-04`) → đổ vào Biên bản (`BF-04`)*.
👉 **Hỏi:**
1. Trước thời điểm `Chair` bấm `Approve & Issue Minutes` ở `BF-04`, nếu Thư ký quay lại sửa danh sách điểm danh, sửa kết luận mục nghị sự hoặc gỡ tài liệu ở `BF-05` trong khi bản `Summary` và nháp `Minutes` đã sinh ra từ dữ liệu cũ, hệ thống có phát hiện dữ liệu nguồn đã bị lệch (stale) để cảnh báo/cập nhật lại biên bản không?
2. Sau khi `Lock Issued Minutes` ở cuối `BF-04`, trạng thái khóa này chỉ khóa riêng văn bản `Minutes` hay **đóng băng toàn bộ hồ sơ vệ tinh** (`Attendance`, `Agenda Conclusion`, `Transcript`, `Summary`, `Documents`, `Comments`)? Và nếu có chính sách xóa dữ liệu âm thanh/gỡ băng sau một thời gian để bảo vệ dữ liệu cá nhân thì tính toàn vẹn tra cứu lịch sử cuộc họp về sau được giữ như thế nào?

---

## Khung Chấm Điểm Phản Biện Của Hội Đồng (Thang 10)

> Dùng bảng này khi nhóm tập dượt trả lời từng Flow để tự chấm hoặc gửi câu trả lời vào chat cho Hội đồng chấm thật:

| Tiêu chí đánh giá | Trọng tâm soi xét của Hội đồng | Thang điểm | Điểm đạt | Nhận xét / Lỗ hổng còn sót |
|---|---|---:|---:|---|
| **1. Tính rõ ràng của nghiệp vụ** | Phân biệt rạch ròi vai trò hệ thống vs vai trò trong cuộc họp; giải thích rõ mục đích từng bước (tại sao cần cả Summary lẫn Minutes, tại sao Chair kết luận riêng sau kiểm phiếu...). | 10 | … / 10 | |
| **2. Độ chặt chẽ của flow** | Giải thích thuyết phục các điểm chuyển giao giữa các lane, điều kiện rẽ nhánh theo trạng thái cuộc họp (`Draft` → `WaitingApproval` → `Approved` → `Published` → `InProgress` → `Ended` / `Cancelled`). | 10 | … / 10 | |
| **3. Khả năng xử lý ngoại lệ** | Có phương án rõ ràng cho các ca gãy luồng: hủy/dời lịch, rớt mạng/mất quyền giữa chừng, không có audio, lỗi gửi email, sửa đổi sau khi duyệt/ban hành, chống trùng lặp và xung đột thao tác. | 10 | … / 10 | |
| **4. Cách bảo vệ quan điểm** | Trả lời thẳng trọng tâm, không vòng vo; dám nhìn nhận thẳng những gì nhóm **chủ động cắt giảm phạm vi (out-of-scope)** kèm lý do thực tế hợp lý thay vì chống chế. | 10 | … / 10 | |

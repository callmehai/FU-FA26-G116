# Kịch Bản Họp Nhóm Test Thu Transcript — Chuẩn Bị Bài Thuyết Trình Bảo Vệ Lần 1.1

- **Dự án:** TrustCabinet — Hệ thống quản lý họp không giấy tờ hỗ trợ AI (SEP490-G116)
- **Mục đích file:** Kịch bản hội thoại để 5 thành viên đọc/diễn khi test tính năng ghi âm cuộc họp (FE-09), chuyển giọng nói thành văn bản kèm nhận diện người nói Voice ID (FE-10) và tạo biên bản họp nháp bằng AI (FE-12). Nội dung cuộc họp là cả nhóm ôn lại các luồng chính và các quy tắc nghiệp vụ quan trọng để trả lời hội đồng.
- **Thời lượng dự kiến:** ~40 phút (khoảng 36–44 phút với tốc độ nói chuyện tiếng Việt tự nhiên ~220–240 âm tiết/phút, đã tính khoảng nghỉ chuyển lượt giữa 5 người).
- **Thành phần tham gia (5 người):**
  1. **Trần Việt Hải** — Team Leader, Frontend Lead (Chủ tọa cuộc họp)
  2. **Phạm Gia Khánh** — Business Analyst, UI/UX (Thư ký cuộc họp)
  3. **Nguyễn Quang Huy** — Architecture, Member (Backend / Frontend)
  4. **Hoàng Đức Lộc** — Backend Lead
  5. **Nguyễn Trường Huy** — Test Lead, Quality Assurance

> **Hướng dẫn khi thu âm test:** Cả nhóm là bạn cùng nhóm đồ án, nói chuyện xuồng xã như đang họp online với nhau, xưng "tui/mình – ông/bà" hoặc gọi tên. Không cần đọc đúng từng chữ, miễn giữ đủ ý và các con số, mốc ngày, tên người. Cứ cười, nói chen, nói gối đầu nhau, thêm "ờ", "ừ", "à" cho tự nhiên. Chỗ có dấu `...` hoặc xuống dòng thì nghỉ 1–2 giây.

---

## Phần 1: Mở đầu và chốt cách chia bài thuyết trình (00:00 – 04:00)

**Trần Việt Hải:** Alo alo, mọi người nghe được tui không? Tui thấy hình Lộc đơ đơ.

**Hoàng Đức Lộc:** Nghe rõ nè. Chắc tui mở nhiều tab quá máy nó đuối. Để tui tắt bớt.

**Trần Việt Hải:** Ờ tắt đi ông. Khánh, Quang Huy, Trường Huy có đủ không?

**Phạm Gia Khánh:** Có có, tui nghe rõ hết. Mà tiếng ông Lộc hơi nhỏ hơn mọi người nha.

**Nguyễn Quang Huy:** Tui vô rồi. Nãy ăn cơm dở nên vô trễ mấy chục giây, thông cảm nha.

**Nguyễn Trường Huy:** Tui đây. Mưa gì to quá trời, tui ngồi quán cà phê, nghe tiếng mưa trên mái tôn ồn dữ lắm. Nếu mic tui rè thì mọi người nhắc nha.

**Trần Việt Hải:** Nghe ổn mà, tiếng mưa nhỏ xíu. Thôi vô việc nha. Hôm nay mình họp để chốt bài thuyết trình với cái demo cho buổi bảo vệ lần 1.1. Khánh bật ghi âm giúp tui luôn, tiện thể mình test cái ghi âm với nhận diện giọng nói của mình.

**Phạm Gia Khánh:** Rồi, tui bấm ghi âm rồi đó. Mọi người nhớ bấm xác nhận cái thông báo ghi âm trên màn hình nha, không bấm là tiếng mình không gửi lên được đâu.

**Hoàng Đức Lộc:** Tui bấm đồng ý rồi. Tối nay tui về sẽ coi bản chữ máy chép lại với cái biên bản AI viết, xem có đúng mấy gì mình nói không.

**Nguyễn Quang Huy:** Tui cũng bấm rồi. Mà nghe tiếng tui có bị vọng không? Tui đeo tai nghe mà thấy hơi lạ lạ.

**Phạm Gia Khánh:** Không vọng đâu ông, nghe bình thường.

**Trần Việt Hải:** Ok. Giờ tui nói luôn mục đích buổi này. Hội đồng cho mình khoảng hai mươi phút nói với demo, rồi hỏi đáp thêm tầm mười lăm phút. Mà mình biết hội đồng sẽ hỏi nhiều nhất về nghiệp vụ, kiểu "ai được làm gì, tại sao quy định vậy". Nên hôm nay mình không bàn kỹ thuật nhiều. Mình đi lại từng luồng chính của dự án, với những quy tắc nghiệp vụ mới và quan trọng, để ai cũng trả lời được cùng một kiểu.

**Phạm Gia Khánh:** Hay đó. Tui cũng thấy mấy quy tắc này nhiều quá, có người nhớ chỗ này mà quên chỗ kia.

**Nguyễn Trường Huy:** Tui đồng ý. Hôm trước tui đọc lại thấy cũng hơn trăm quy tắc, chắc không ai thuộc hết. Mình chọn mấy cái quan trọng nhất thôi.

**Trần Việt Hải:** Ừ. Tui chia bài thuyết trình trước nha. Slide tám phút, demo mười hai phút. Slide thì Khánh nói bài toán với phạm vi, Quang Huy với Lộc nói gọn cách hệ thống chạy, Trường Huy nói kết quả kiểm thử. Còn demo là chạy xuyên suốt một cuộc họp từ lúc lên lịch tới lúc ra biên bản. Phần hôm nay mình bàn chính là cái ruột của demo đó.

**Hoàng Đức Lộc:** Demo ba máy như đã tính hả? Tui giữ vai thành viên, Trường Huy vai khách mời.

**Trần Việt Hải:** Ừ, tui vai chủ tọa, Khánh vai thư ký. Quang Huy ngồi canh sự cố. Chi tiết lát cuối buổi mình chốt. Giờ vô phần đầu: bài toán với phạm vi.

---

## Phần 2: Bài toán, phạm vi và những thứ đã cắt (04:00 – 09:00)

**Trần Việt Hải:** Khánh nói thử xem, bài toán của mình tóm lại là gì?

**Phạm Gia Khánh:** Tui tóm ba ý. Một là tài liệu họp ở công ty khách hàng đang rải khắp nơi. Lịch một chỗ, file một chỗ trong nhóm chat, ghi chú mỗi người một kiểu. Hai là bỏ phiếu trong họp toàn nói miệng hoặc gõ chữ "đồng ý", sau này không có bằng chứng ai chọn gì. Ba là làm biên bản mất nhiều thời gian, thư ký vừa nghe vừa gõ, một hai ngày mới gửi được mà vẫn sót.

**Nguyễn Quang Huy:** Hồi đi khảo sát tui nhớ có chị trợ lý kể là tìm một file họp cũ mất nguyên buổi sáng.

**Phạm Gia Khánh:** Ừ, tui có ghi lại. Nên TrustCabinet gom hết vào một chỗ, từ lúc xin họp, tới họp, tới biên bản ban hành.

**Hoàng Đức Lộc:** Hội đồng sẽ hỏi: sao không mua công cụ có sẵn trên mạng cho nhanh?

**Phạm Gia Khánh:** Mình trả lời hai ý. Một, mấy công cụ đó đẩy tiếng nói và nội dung họp lên máy của bên khác, trong khi công ty khách hàng cần giữ kín, nhất là họp loại Mật. Mình thì xử lý hết trong hệ thống của mình, âm thanh với giọng nói không gửi ra ngoài. Hai, mấy công cụ đó chỉ ghi chú, không có chuyện xin duyệt lịch họp, không có bỏ phiếu có kết luận của chủ tọa, không có bước duyệt rồi ban hành biên bản.

**Nguyễn Trường Huy:** Khánh ơi, nhắc chút chuyện số tính năng nha. Các báo cáo một tới bốn thống nhất mười lăm tính năng. Nhưng báo cáo hai có một câu đánh máy nhầm, với bộ báo cáo năm của tui có chỗ còn ghi mười sáu vì giữ cái trang tổng quan cá nhân đã bỏ. Trên slide nói mười lăm nha.

**Phạm Gia Khánh:** Ừ, mười lăm là chuẩn, trang tổng quan cá nhân bỏ rồi, tui ghi vào nhật ký thay đổi. Tui chia mười lăm tính năng thành năm nhóm cho dễ nhìn: đăng nhập và phân quyền; tổ chức cuộc họp; ghi âm và chép giọng nói thành chữ; bỏ phiếu và biên bản; cuối cùng là thông báo, báo cáo thống kê và lịch làm việc.

**Nguyễn Quang Huy:** Mấy thứ anh Tới, tức là chủ sản phẩm, cho cắt hồi giữa tháng mười một thì mình có nói trên slide không?

**Trần Việt Hải:** Nhắc một dòng thôi, đừng giấu. Mình chủ động nói thì thấy nhóm kiểm soát phạm vi chặt. Những thứ không làm gồm: ký biên bản bằng chữ ký số, theo dõi giao việc và hạn chót, trang tổng quan cá nhân, khóa tài khoản khi nhập sai mật khẩu. Biên bản chỉ dừng ở bước chủ tọa duyệt rồi ban hành.

**Phạm Gia Khánh:** Với chuyện khóa tài khoản, nếu hội đồng hỏi thì mình giải thích: anh Tới góp ý là khóa như vậy dễ bị người xấu lợi dụng, cố tình nhập sai để khóa tài khoản đồng nghiệp. Mình chỉ giới hạn số lần đăng nhập trong mỗi phút.

**Hoàng Đức Lộc:** Còn chuyện giao việc thì sao? Hội đồng hay hỏi "biên bản có ai làm gì, hạn bao giờ không".

**Phạm Gia Khánh:** Biên bản có mục nhiệm vụ nhưng chỉ là chữ thôi. Hệ thống không gán người phụ trách, không đặt hạn, không theo dõi tiến độ. Đó là quy định rõ ràng từ đầu, để mình tập trung vào việc họp và biên bản.

**Nguyễn Trường Huy:** Tui nhớ thêm một chuyện: báo cáo ghi năm loại người dùng cấp hệ thống, rồi trong mỗi cuộc họp có thêm vai riêng. Khánh chốt trên slide cho khớp nha, đừng để chỗ ghi năm chỗ ghi bảy.

**Phạm Gia Khánh:** Tui ghi rồi. Mà cái này cũng là một quy tắc quan trọng mình nên nói luôn: vai trong cuộc họp độc lập với vai hệ thống. Một người có thể là thành viên bình thường của hệ thống nhưng là chủ tọa của một cuộc họp cụ thể. Cuộc họp nào thì vai đó.

**Trần Việt Hải:** Ừ, cái này chốt luôn. Ai cũng nhớ nha: vai hệ thống một chuyện, vai trong cuộc họp một chuyện. Giờ qua luồng đầu tiên.

---

## Phần 3: Luồng một — từ lúc xin họp tới lúc cuộc họp sẵn sàng (09:00 – 16:00)

**Trần Việt Hải:** Luồng một là vòng đời cuộc họp trước khi họp. Khánh kể xem, một cuộc họp đi qua những bước nào?

**Phạm Gia Khánh:** Bước đầu là một thành viên tạo cuộc họp, lúc đó nó ở trạng thái nháp. Người tạo điền tiêu đề, giờ bắt đầu, giờ kết thúc, loại họp là thường, nội bộ hay mật. Giờ bắt đầu phải sau thời điểm hiện tại, giờ kết thúc phải sau giờ bắt đầu. Khi nháp thì sửa thoải mái. Xong thì gửi đi xin duyệt, lúc đó trạng thái là chờ duyệt, và trong lúc chờ thì không sửa thông tin chung được nữa.

**Nguyễn Quang Huy:** Một chuyện hội đồng hay hỏi: ai duyệt?

**Phạm Gia Khánh:** Mỗi lần xin duyệt có đúng một người duyệt hợp lệ, và chỉ người đó mới được duyệt hay từ chối. Không có người duyệt thì không gửi được. Duyệt thì cuộc họp sang trạng thái đã duyệt. Từ chối thì bắt buộc nhập lý do, cuộc họp quay về trạng thái bị từ chối, người tạo sửa rồi gửi lại.

**Hoàng Đức Lộc:** Đã duyệt rồi thì họp liền hả?

**Phạm Gia Khánh:** Chưa. Còn bước công bố nữa. Chỉ người tạo cuộc họp mới được công bố, và chỉ khi nó đã duyệt, đồng thời có đúng một chủ tọa và ít nhất một thư ký đang hoạt động. Công bố xong mới gửi lời mời cho mọi người, lúc đó họ mới thấy cuộc họp trong lịch.

**Trần Việt Hải:** Tui hỏi thêm: sau khi công bố, ai muốn dời lịch thì sao?

**Phạm Gia Khánh:** Chỉ người tạo mới đổi được giờ hoặc địa điểm, và giờ mới phải sau thời điểm hiện tại. Dời xong thì mọi người tự động được báo.

**Nguyễn Trường Huy:** Tui bổ sung bên kiểm thử: mọi thay đổi trạng thái đều được ghi lại, ai làm, lúc nào, từ trạng thái nào sang trạng thái nào, lý do là gì. Và lịch sử này chỉ ghi thêm, không ai sửa hay xóa được. Hội đồng mà hỏi "làm sao biết ai đã làm gì" thì mình chỉ vào chỗ này.

**Phạm Gia Khánh:** Đúng. Với lại chuyện hủy. Chỉ người tạo mới hủy được cuộc họp, và chỉ trước khi nó bắt đầu. Hủy là kết thúc luôn, cuộc họp thành chỉ đọc. Ngoài ra nếu quá hai mươi bốn giờ sau giờ bắt đầu mà chưa ai bấm bắt đầu họp, hệ thống tự hủy.

**Hoàng Đức Lộc:** Còn chiều ngược lại, cuộc họp đang diễn ra mà quên bấm kết thúc?

**Phạm Gia Khánh:** Cũng hai mươi bốn giờ sau giờ kết thúc dự kiến thì hệ thống tự kết thúc. Bình thường thì chỉ chủ tọa mới bấm kết thúc, và khi kết thúc thì phòng họp trực tuyến đóng lại.

**Nguyễn Quang Huy:** Giờ qua chuyện người tham dự. Ai được quản lý danh sách?

**Phạm Gia Khánh:** Chỉ thư ký và chủ tọa của cuộc họp đó. Đáng nói là người tạo cuộc họp không có quyền riêng gì với danh sách. Mỗi người tham dự có đúng một vai: chủ tọa, thư ký hoặc thành viên. Một cuộc họp chỉ có tối đa một chủ tọa. Trước khi công bố thì thư ký gán hoặc đổi chủ tọa. Sau khi công bố thì chỉ chủ tọa hiện tại mới nhường vai cho một người khác, và người cũ thành thành viên.

**Trần Việt Hải:** Còn người nhận lời mời thì sao? Họ trả lời kiểu gì?

**Phạm Gia Khánh:** Người được mời trả lời một lần, chọn tham dự hoặc từ chối, không đổi lại được. Có một điểm hay mà hội đồng dễ hỏi: người chưa trả lời thì tính là sẽ tham dự. Còn từ chối chỉ làm cuộc họp biến khỏi lịch của người đó, chứ không mất quyền xem tài liệu hay quyền truy cập.

**Nguyễn Trường Huy:** Mà trả lời lời mời với điểm danh là hai chuyện khác nhau đúng không?

**Phạm Gia Khánh:** Đúng. Trả lời lời mời là trước họp. Điểm danh chính thức là lúc họp, do thư ký ghi. Hai cái độc lập nhau, đổi vai cũng không làm đổi hai thứ này.

**Hoàng Đức Lộc:** Giờ tới khách mời, phần hội đồng chắc thích hỏi.

**Phạm Gia Khánh:** Khách mời là người bên ngoài, không có tài khoản. Họ được mời riêng cho từng cuộc họp, bằng email. Muốn vào phải chứng minh mình đúng là chủ email đó, thông qua mã gửi về hòm thư. Vào được rồi thì chỉ truy cập đúng cuộc họp đó, và phiên của khách chỉ có hiệu lực mười hai giờ, không gia hạn. Hết hạn sớm hơn nếu khách tự thoát, bị thu hồi lời mời, hoặc cuộc họp kết thúc.

**Nguyễn Quang Huy:** Khách làm được những gì?

**Phạm Gia Khánh:** Gần như quyền của người tham dự bình thường, trừ mấy thứ: không điều hành phòng họp, không có kho tài liệu cá nhân, không chia sẻ tài liệu, và không tải tài liệu của họp nội bộ. Khách cũng không bao giờ làm được chủ tọa hay thư ký. Và một email chỉ được mời một lần trong một cuộc họp, người trong hệ thống thì không mời kiểu khách.

**Trần Việt Hải:** Tui thêm một ý về cách trả lời khi không có quyền. Nếu ai đó không được xem một cuộc họp hay một tài liệu cụ thể, hệ thống báo là không tìm thấy, chứ không báo là cấm. Vì báo cấm tức là xác nhận cái đó có tồn tại.

**Hoàng Đức Lộc:** Đúng, thầy hay hỏi chỗ này. Chỉ mấy chỗ cố định như danh sách người dùng thì mới báo thẳng là không có quyền, vì cái đó ai cũng biết có tồn tại.

**Nguyễn Trường Huy:** Còn xem được cuộc họp ở trạng thái nào thì tui nhớ thế này. Thành viên bình thường chỉ thấy từ lúc công bố trở đi. Chủ tọa, thư ký và người tạo thấy mọi trạng thái. Người duyệt thấy từ lúc có người gửi xin duyệt, không bao giờ thấy bản nháp.

**Phạm Gia Khánh:** Ừ, đúng vậy.

---

## Phần 4: Luồng hai — trong lúc họp: điểm danh, chương trình, tài liệu, giơ tay, bỏ phiếu (16:00 – 23:00)

**Trần Việt Hải:** Luồng hai là lúc cuộc họp đang diễn ra. Bắt đầu trước. Ai bấm bắt đầu họp?

**Phạm Gia Khánh:** Chủ tọa hoặc thư ký đang hoạt động, và chỉ khi cuộc họp đã công bố, đồng thời có đủ chủ tọa và thư ký. Vào họp thì thư ký ghi điểm danh, mỗi người là có mặt hoặc vắng mặt. Người chưa ghi thì để trống, không tính là vắng. Điểm danh chính thức chỉ thư ký ghi và sửa, chỉ trong lúc đang họp.

**Nguyễn Quang Huy:** Vậy vào phòng họp trực tuyến có tính là điểm danh không?

**Phạm Gia Khánh:** Không. Vào phòng hay rớt mạng không làm đổi điểm danh. Phòng họp chỉ cho người được mời và khách hợp lệ vào, chỉ người tạo hay người duyệt thôi thì chưa đủ.

**Hoàng Đức Lộc:** Chương trình họp thì vận hành sao?

**Phạm Gia Khánh:** Thư ký hoặc chủ tọa thêm, sửa, xóa, đổi thứ tự các mục, từ lúc nháp tới lúc đang họp. Sau khi họp kết thúc thì khóa. Còn việc bắt đầu hay hoàn thành từng mục thì chỉ chủ tọa. Cùng lúc chỉ một mục đang chạy, và phải bắt đầu rồi mới hoàn thành được. Mục nào chưa bắt đầu thì mới xóa được. Mỗi mục có tối đa một kết luận, do chủ tọa hoặc thư ký ghi.

**Trần Việt Hải:** Tài liệu họp thì sao? Hội đồng sẽ hỏi chuyện tài liệu mật.

**Phạm Gia Khánh:** Tài liệu chỉ nhận PDF và Word. File tải lên thì không bao giờ đổi, không có phiên bản. Muốn đổi thì tải file mới lên thay. Chỉ chủ tọa hoặc thư ký thêm hay gỡ tài liệu của cuộc họp, và gắn tài liệu vào từng mục chương trình. Ai xem được cuộc họp thì đọc được tài liệu, và ai đọc được thì bình luận được tới khi họp kết thúc, sau đó chỉ đọc.

**Nguyễn Trường Huy:** Phần mật?

**Phạm Gia Khánh:** Tài liệu của cuộc họp Mật chỉ đọc trực tuyến, không tải về được. Khách đọc tài liệu họp nội bộ cũng chỉ đọc trực tuyến, không tải. Và những lần xem tài liệu mật, tải tài liệu họp nội bộ đều được ghi vào nhật ký hệ thống, mà nhật ký này không ai sửa hay xóa được.

**Hoàng Đức Lộc:** Còn gỡ tài liệu ra khỏi cuộc họp thì file có mất không?

**Phạm Gia Khánh:** Không. Gỡ khỏi cuộc họp thì file vẫn còn trong kho cá nhân và các cuộc họp khác. Bình luận cũ vẫn giữ làm lịch sử, nhưng nếu thêm lại tài liệu thì bắt đầu mới, không hiện bình luận cũ.

**Trần Việt Hải:** Giờ tới phát biểu. Luồng giơ tay làm sao?

**Phạm Gia Khánh:** Mỗi người có tối đa một yêu cầu phát biểu. Chỉ chủ tọa sắp xếp thứ tự, mời, từ chối hay đóng lượt. Lịch sử phát biểu lưu cùng cuộc họp nhưng không phải việc phải làm, cũng không biến thành nhiệm vụ.

**Nguyễn Quang Huy:** Chủ tọa còn một quyền nữa là tắt mic người khác đúng không?

**Phạm Gia Khánh:** Đúng, và người bị tắt có thể bật lại. Ngoài ra tin nhắn chat trong phòng không được lưu.

**Hoàng Đức Lộc:** Giờ tới phần bỏ phiếu, tui thấy đây là phần nghiệp vụ nhiều quy tắc nhất.

**Phạm Gia Khánh:** Ừ. Thư ký hoặc chủ tọa tạo phiên bỏ phiếu nháp, chọn công khai hay kín, ít nhất hai lựa chọn khác nhau, chọn vai nào được bỏ phiếu, và gắn tài liệu nếu cần. Phiên bỏ phiếu thuộc cuộc họp chứ không thuộc từng mục chương trình. Chỉ chủ tọa mới mở phiếu, chỉ khi đang họp, và một lúc chỉ một phiên đang mở.

**Nguyễn Trường Huy:** Danh sách người được bỏ phiếu chốt lúc nào?

**Phạm Gia Khánh:** Chốt ngay lúc mở, dựa trên vai được chọn và quyền xem của từng người lúc đó, chứ không dựa vào điểm danh. Sau đó ai đổi vai cũng không làm đổi danh sách. Mỗi người bỏ một phiếu cho một lựa chọn, không đổi hay rút lại được. Mở rồi thì không sửa nội dung nữa. Nếu phiên có tài liệu, người bỏ phiếu phải xác nhận đã đọc hết tài liệu mới được bỏ.

**Trần Việt Hải:** Còn khác nhau giữa công khai và kín?

**Phạm Gia Khánh:** Phiếu kín thì hệ thống không bao giờ gắn người bỏ với lựa chọn, kể cả việc xác nhận đọc tài liệu, chỉ công bố tổng số. Phiếu công khai thì sau khi đóng, hiện lựa chọn của từng người. Chỉ chủ tọa đóng phiên và kiểm phiếu, tỉ lệ tính trên số phiếu đã bỏ.

**Hoàng Đức Lộc:** Có điểm này mình phải nói rõ cho hội đồng: kết quả đạt hay không đạt do ai quyết?

**Phạm Gia Khánh:** Do chủ tọa. Chủ tọa ghi kết luận là thông qua, không thông qua, hoặc hoãn, và ghi rồi thì không đổi. Hệ thống không tự suy ra kết luận từ số phiếu. Lý do là có những quyết định trong họp không chỉ tính theo số đông.

**Nguyễn Quang Huy:** Họp kết thúc mà phiếu còn mở thì sao?

**Phạm Gia Khánh:** Kết thúc họp không tự đóng phiếu, phiếu đã bỏ vẫn giữ. Chủ tọa vẫn đóng và kiểm phiếu được sau đó. Còn phiên nháp chưa từng mở thì bị xóa khi họp kết thúc.

---

## Phần 5: Luồng ba — ghi âm, giọng nói, AI viết biên bản và duyệt ban hành (23:00 – 31:00)

**Trần Việt Hải:** Luồng ba là phần mình nổi bật nhất. Ghi âm trước. Ai ghi, ghi lúc nào?

**Phạm Gia Khánh:** Chỉ thư ký ghi âm, tải file âm thanh lên, hay xóa bản ghi. Ghi âm chỉ khi cuộc họp đang diễn ra. Với họp trực tiếp tại chỗ thì ghi âm cả phòng hoặc tải file lên, với họp trực tuyến thì hệ thống ghi tiếng của từng người khi mic của họ đang bật. Cách ghi do chế độ cuộc họp quyết định, người dùng không tự chọn.

**Nguyễn Trường Huy:** Quan trọng nhất là chuyện báo trước đúng không?

**Phạm Gia Khánh:** Đúng. Trước khi ghi, người tham dự phải được báo. Thư ký xác nhận đã báo, và hệ thống lưu thời điểm với mục đích. Cho nên trong bản demo, mọi người đều bấm xác nhận thông báo như mình vừa làm đầu buổi họp.

**Hoàng Đức Lộc:** Dữ liệu ghi âm giữ bao lâu?

**Phạm Gia Khánh:** Một trăm tám mươi ngày kể từ lần ghi đầu tiên, sau đó hệ thống tự xóa bản ghi, chữ chép lại và từng câu nói. Ghi thêm sau đó không kéo dài thời hạn. Thư ký xóa bản ghi thì âm thanh với bản chữ cũng mất theo.

**Nguyễn Quang Huy:** Ai nghe lại được, ai tải về được?

**Phạm Gia Khánh:** Chủ tọa, thư ký và người tham dự nghe lại được. Nhưng tải bản ghi hay xuất bản chữ thì chỉ chủ tọa hoặc thư ký, và không bao giờ với cuộc họp Mật. Khách chỉ xem lại câu nói của chính mình.

**Trần Việt Hải:** Còn quyền riêng tư của từng người, họ rút câu nói được không?

**Phạm Gia Khánh:** Được. Mỗi người rút lại câu nói của mình, thư ký thì xóa được bất kỳ câu nào. Chủ tọa hoặc thư ký còn có thể loại một câu khỏi biên bản kèm lý do, mà không xóa, và chỉ hai người đó đọc được câu bị loại.

**Hoàng Đức Lộc:** Giờ tới nhận diện giọng nói. Đây là thứ nhạy cảm, hội đồng chắc chắn hỏi.

**Phạm Gia Khánh:** Giọng nói dùng để nhận ra người là dữ liệu sinh trắc học, rất nhạy cảm. Nên mình quy định: cần một lần đồng ý riêng, tách biệt với đồng ý ghi âm. Nếu nội dung thông báo đổi thì phải đồng ý lại. Rút lại sự đồng ý hoặc tài khoản bị vô hiệu hóa thì toàn bộ mẫu giọng, gợi ý và tên do hệ thống tự điền bị xóa hết. Tên do thư ký gán bằng tay thì giữ.

**Nguyễn Quang Huy:** Mỗi người có bao nhiêu mẫu giọng?

**Phạm Gia Khánh:** Hai bộ dưới cùng một sự đồng ý: tối đa năm mẫu tự thu và tối đa năm mẫu thu hộ. Chỉ chủ nhân mới nghe lại được mẫu tự thu. Người có quyền thu hộ chỉ thu của người đã đồng ý, và hỏi lại người đó ở mỗi lần thu.

**Nguyễn Trường Huy:** Máy gợi ý tên người nói thế nào, có bao giờ gán bậy không?

**Phạm Gia Khánh:** Máy chỉ so với những người trong danh sách cuộc họp mà đã đồng ý. Gợi ý chỉ thư ký thấy, và không bao giờ gợi ý cho khách. Nếu giọng khớp rõ với một người đã đồng ý và có trong danh sách, hệ thống điền tên tự động. Còn không thì chỉ hiện dạng gợi ý, và thư ký quyết định. Khi chạy lại việc chép chữ, tên thư ký gán tay, chữ đã sửa, câu đã chuyển đều được giữ lại theo câu hoặc giọng tương ứng.

**Trần Việt Hải:** Câu hay bị hỏi: âm thanh có bị gửi ra ngoài không?

**Phạm Gia Khánh:** Không. Âm thanh và mẫu giọng chỉ xử lý bên trong hệ thống, không gửi ra dịch vụ nào bên ngoài. Bản ghi gộp chỉ để nghe và tải, không bao giờ chép thành chữ.

**Hoàng Đức Lộc:** Còn AI viết biên bản thì sao?

**Phạm Gia Khánh:** Chỉ chủ tọa hoặc thư ký được yêu cầu AI viết, sửa và rà soát, và chỉ khi cuộc họp đã kết thúc và có ít nhất một câu nói được ghi lại. Người khác đọc bản nháp AI chỉ sau khi nó đã được rà soát. AI chỉ viết dựa trên bản ghi cuộc họp, nó không tự viết điểm danh, không đoán tên, không tự viết kết quả bỏ phiếu. Và AI là mô hình chạy ngay trong hệ thống của nhóm, không có chữ nào gửi ra ngoài.

**Nguyễn Trường Huy:** Nhắc lại chút: hồi tuần mười mình từng có cấu hình cho họp thường gọi AI bên ngoài. Ngày hai mươi sáu, hai mươi bảy tháng mười một bỏ rồi. Giờ tất cả cuộc họp, thường hay mật, đều dùng AI chạy tại chỗ. Lên bảo vệ không ai nhắc lại chuyện gọi AI bên ngoài nha.

**Hoàng Đức Lộc:** Nhất trí. Câu trả lời duy nhất là: mọi cuộc họp đều xử lý bằng AI chạy tại chỗ.

**Trần Việt Hải:** Còn mẫu biên bản? Có cho tùy chỉnh mẫu không?

**Phạm Gia Khánh:** Không. Biên bản theo đúng một mẫu cố định, theo quy định văn thư của nhà nước, mình không làm quản lý mẫu. Chỉ chủ tọa và thư ký đọc, sửa bản nháp, sau khi cuộc họp kết thúc. Người khác chỉ thấy biên bản đã ban hành. Biên bản của họp Mật thì không tải về Word hay PDF được.

**Nguyễn Quang Huy:** Giờ duyệt biên bản. Luồng chuẩn thế nào?

**Phạm Gia Khánh:** Chỉ thư ký gửi biên bản đi xin duyệt, sau khi cuộc họp kết thúc. Chỉ chủ tọa duyệt hoặc trả lại, và trả lại thì phải ghi lý do. Duyệt là ban hành ngay lập tức, cuộc họp vẫn ở trạng thái đã kết thúc. Biên bản đã ban hành thì không bao giờ bị sửa. Nếu cần chỉnh thì tạo một bản sửa lại từ bản đã ban hành, và tại một thời điểm chỉ có tối đa một bản sửa chưa ban hành.

**Hoàng Đức Lộc:** Ai đọc được biên bản đã ban hành?

**Phạm Gia Khánh:** Mọi người đọc được cuộc họp đều đọc và tải được, trừ khách. Bản nháp chỉ chủ tọa và thư ký thấy. Và hệ thống ghi nhật ký mỗi lần ban hành biên bản.

---

## Phần 6: Những phần còn lại, kiểm thử, tập trả lời hội đồng (31:00 – 36:00)

**Trần Việt Hải:** Còn mấy phần nhỏ mà mình cần nhớ: lịch làm việc, báo cáo, nhắc họp. Khánh nói gọn.

**Phạm Gia Khánh:** Lịch làm việc cho phép chia sẻ lịch bận rảnh để người khác tìm giờ trống. Có hai mức: mức một chỉ cho thấy các cuộc họp thường, mức hai thấy cả họp thường và nội bộ. Họp Mật thì không bao giờ chia sẻ. Người xem chỉ thấy bận, rảnh, không rõ, hoặc không chia sẻ, chứ không thấy tiêu đề, địa điểm, người dự hay mức mật.

**Nguyễn Quang Huy:** Người chưa chia sẻ thì sao?

**Phạm Gia Khánh:** Tính là không rảnh cũng không bận, tức là không rõ. Với cuộc họp của chính người tìm thì luôn tính là bận. Chỉ những cuộc họp đã gửi duyệt trở đi mà người đó có vai mới tính là bận. Người đã từ chối, cùng các cuộc họp nháp, bị từ chối hay bị hủy, thì không tính.

**Hoàng Đức Lộc:** Còn báo cáo thống kê?

**Phạm Gia Khánh:** Người dùng nội bộ xem và xuất báo cáo, khách thì không. Báo cáo chỉ đếm những cuộc họp người đó được đọc. Phần đầu trang chỉ hiện số, còn bảng tra cứu thì hiện tên người hay mã và tiêu đề cuộc họp, và vẫn chỉ cho những cuộc họp người xem được đọc.

**Trần Việt Hải:** Còn nhắc họp?

**Phạm Gia Khánh:** Khi cuộc họp đã công bố sắp bắt đầu trong mười lăm phút, người tham dự có tài khoản nhận một thông báo trong hệ thống và một email nhắc. Khách nhận một email nhắc, kể cả họ chưa trả lời lời mời. Dời lịch thì nhắc lại.

**Nguyễn Quang Huy:** Hệ thống còn tự dọn dữ liệu cũ nữa đúng không?

**Phạm Gia Khánh:** Đúng. Thông báo đã đọc xóa sau chín mươi ngày, mọi thông báo xóa sau một trăm tám mươi ngày, mã xác thực của khách xóa sau một ngày khi hết hạn, và nội dung email đã gửi xóa sau ba mươi ngày. Việc gửi thông báo hỏng cũng không làm hỏng hành động chính, ví dụ gửi email lỗi thì cuộc họp vẫn được công bố bình thường.

**Trần Việt Hải:** Ok. Giờ tới Trường Huy cập nhật kiểm thử. Nói gọn thôi.

**Nguyễn Trường Huy:** Tui nói ba ý. Một là số liệu: hơn hai nghìn trường hợp kiểm thử, đạt trên chín mươi lăm phần trăm. Có đúng một lỗi chưa đạt là SCRUM-215, tui đang xử lý. Hai là có bốn việc dọn trước bảo vệ: đồng bộ số tính năng về mười lăm trong các báo cáo, sửa phần mở đầu báo cáo năm còn ghi bảy phần chưa làm trong khi các bảng ghi đều đạt, sửa tám trường hợp kiểm thử bị chép nhầm nội dung, và cho hiện rõ cột kết quả. Ba là kiểm thử với khách hàng, anh Tới chưa trả lời, tám tiêu chí còn trống. Chiều mai mình gửi bản đang chạy cho anh Tới dùng thử, tui soạn sẵn kịch bản tám bước, ảnh làm khoảng ba mươi phút.

**Trần Việt Hải:** Ok. Anh Tới chiều mai rảnh không? Đừng để gửi rồi mới biết ảnh đi công tác.

**Nguyễn Trường Huy:** Hôm qua tui nhắn rồi, ảnh nói rảnh. Sáng mai tui nhắn lại cho chắc.

**Phạm Gia Khánh:** Bên tui ở báo cáo một tới bốn cũng có mấy việc dọn: mục lục báo cáo ba bị lệch số trang, mấy hình giao diện bị lỗi ô vuông ở biểu tượng nhỏ, hình sơ đồ ở báo cáo bốn quá rộng, và thiếu mô tả năm bảng dữ liệu mới. Tui với Quang Huy chia nhau làm.

**Nguyễn Quang Huy:** Ừ, tối nay tui viết phần mô tả năm bảng, với sửa số trang ở cuối trang báo cáo bốn.

**Trần Việt Hải:** Giờ tập nhanh bốn câu hỏi khó. Câu một về chữ ký số, ai trả lời?

**Phạm Gia Khánh:** Tui. Biên bản sau khi chủ tọa duyệt và ban hành thì bị khóa, mọi thay đổi đều có nhật ký chỉ ghi thêm. Chữ ký số cần thiết bị riêng của nhà cung cấp, nằm ngoài phạm vi và ngân sách đồ án, và anh Tới đồng ý bỏ để mình tập trung vào AI viết biên bản với phòng họp trực tuyến.

**Nguyễn Trường Huy:** Nhớ nói "anh Tới đồng ý" nha, đừng nói như nhóm tự ý cắt.

**Phạm Gia Khánh:** Rồi.

**Trần Việt Hải:** Câu hai: AI có bịa không, và ai chịu trách nhiệm?

**Hoàng Đức Lộc:** Tui trả lời. AI chỉ được đưa đúng dữ liệu của cuộc họp, và không được tự viết điểm danh hay kết quả bỏ phiếu, nên không có chỗ để bịa số. Hơn nữa AI chỉ viết bản nháp, thư ký phải rà soát, chủ tọa phải duyệt mới ban hành. Nếu hội đồng hỏi "AI có thể sai không" thì mình nhận là có thể, nên thiết kế để con người luôn là người chốt cuối.

**Nguyễn Quang Huy:** Câu ba về giọng nói: hai người giọng giống nhau hoặc khách chưa đăng ký thì sao?

**Hoàng Đức Lộc:** Tui với Quang Huy trả lời. Nhận diện giọng chỉ để gợi ý. Máy chỉ tự điền tên khi giọng khớp rõ với người đã đồng ý. Khách thì không bao giờ được gợi ý, ghi là "Người nói một", "Người nói hai". Thư ký luôn sửa lại được trước khi cho AI viết biên bản.

**Nguyễn Trường Huy:** Mà tụi mình đang test đúng chuyện này. Hai đứa Huy giọng gần nhau, xem máy nhận ra không.

**Nguyễn Quang Huy:** Haha, nếu nó nhầm thì mình có ví dụ thật để kể.

**Trần Việt Hải:** Câu bốn: sao bỏ phiếu mà chủ tọa tự ghi kết luận, không tính theo số phiếu?

**Phạm Gia Khánh:** Tui trả lời. Vì trong họp có quyết định không chỉ theo số đông, ví dụ chủ tọa quyết hoãn để lấy thêm thông tin. Hệ thống ghi nhận cả số phiếu lẫn kết luận của chủ tọa, hai thứ riêng. Và kết luận đã ghi thì không đổi, để có bằng chứng sau này.

**Trần Việt Hải:** Tui thấy trả lời thẳng như vậy nghe chững chạc. Nhớ thêm một điều: phần hỏi đáp, ai phụ trách mảng nào thì người đó trả lời chính. Nghiệp vụ, phạm vi thì Khánh. Cách hệ thống chạy thì Quang Huy. AI với phòng họp thì Lộc. Kiểm thử thì Trường Huy. Câu nào không rõ thì tui nhận. Tránh cảnh hai người cùng tranh nói, hoặc bốn người im lặng nhìn nhau.

**Phạm Gia Khánh:** Haha, cảnh bốn người im lặng nhìn nhau thì tui thấy rất có khả năng xảy ra.

---

## Phần 7: Chốt cách demo, bỏ phiếu lịch tổng duyệt và phân công việc (36:00 – 40:00)

**Trần Việt Hải:** Giờ chốt nhanh kịch bản demo mười hai phút, bám đúng ba luồng mình vừa ôn. Bước một: Khánh tạo cuộc họp "Chốt kế hoạch phát hành phiên bản 2.0", loại nội bộ, mời tui làm chủ tọa, Lộc làm thành viên, Trường Huy làm khách mời, gửi duyệt. Bước hai: Lộc duyệt, tui công bố, Trường Huy vào bằng mã gửi qua email và cho thấy khách không thấy tài liệu nội bộ để tải. Bước ba: cả ba vô phòng họp trực tuyến, Lộc giơ tay, tui mời phát biểu. Khánh bấm ghi âm, cả ba xác nhận, nói chừng hai mươi giây, rồi tui tạo phiếu "Đồng ý phát hành bản 2.0 vào ngày 15/12 không", mở phiếu, hai máy kia bỏ phiếu, tui đóng phiếu và ghi kết luận. Bước bốn: kết thúc họp, xem bản chữ có tên người nói, Khánh tạo biên bản nháp bằng AI, sửa một dòng, gửi duyệt, tui duyệt và ban hành.

**Nguyễn Quang Huy:** Lúc nói hai mươi giây, mỗi người nhắc tên mình một lần cho máy nhận ra dễ hơn nha.

**Trần Việt Hải:** Ừ, nhưng đừng nhắc lố nghe như điểm danh. Còn dự phòng thì như Lộc nói: chạy thật trước, có cuộc họp làm sẵn, và video quay trước. Ai thấy sự cố thì nói "để tui kiểm tra lại", tui chuyển phương án.

**Hoàng Đức Lộc:** Ok. Tui sẽ cho AI chạy thử một lần trước giờ bảo vệ hai tiếng cho nó nóng máy, chuẩn bị đoạn ghi âm dự phòng ngắn, và một cuộc họp mẫu đã có sẵn chữ với tên người nói.

**Trần Việt Hải:** Rồi. Giờ bỏ phiếu một việc nhỏ. Lịch tổng duyệt: phương án A là tám giờ tối mai họp online chạy thử qua chính hệ thống, phương án B là hai giờ chiều ngày kia gặp trực tiếp ở trường, test luôn với máy chiếu. Mọi người chọn cái nào?

**Phạm Gia Khánh:** Tui chọn B. Cần cắm thử máy chiếu xem màn hình hiện ra sao, với thử tình huống tắt loa hai máy phụ coi có bị hú không.

**Nguyễn Quang Huy:** Tui cũng chọn B. Nhưng tối mai khoảng chín giờ mình vẫn nên nộp hết bản nháp slide lên thư mục chung, để cả nhóm đọc góp ý trước.

**Hoàng Đức Lộc:** Tui chọn B, cộng thêm mốc nộp slide tối mai như Quang Huy nói. Gặp trực tiếp, ba máy chung mạng trường, giống thực tế hơn nhiều.

**Nguyễn Trường Huy:** Tui cũng chọn B. Bốn trên bốn phiếu rồi, chốt luôn B nha Hải.

**Trần Việt Hải:** Ok, tui chốt kết quả bỏ phiếu: cả nhóm thống nhất phương án B. Chiều ngày kia, mười bốn giờ, gặp trực tiếp ở phòng học tại trường để tổng duyệt cả slide với demo ba máy. Giờ tui đọc lại danh sách việc cần làm để Khánh ghi vô biên bản, lát mình đối chiếu xem AI có tóm tắt đủ năm việc này không.

**Phạm Gia Khánh:** Ông đọc đi, tui đang ghi.

**Trần Việt Hải:** Một là **Khánh**: hoàn thiện bộ mười hai slide trước chín giờ tối mai, đồng thời cập nhật mục lục PDF, sửa lỗi biểu tượng trong các hình giao diện của báo cáo ba, và đối chiếu bảng các loại người dùng cho khớp với slide.

**Phạm Gia Khánh:** Rồi, tui nhận. Hạn chót chín giờ tối mai là có bản slide hoàn chỉnh cho cả nhóm xem.

**Trần Việt Hải:** Hai là **Quang Huy**: hoàn thiện slide về cách hệ thống được xây và hạ tầng một máy chủ, đồng thời bổ sung mô tả năm bảng dữ liệu còn thiếu và sửa số trang ở cuối trang trong báo cáo bốn, hạn cũng là tối mai.

**Nguyễn Quang Huy:** Ok, tui nhận cả hai việc đó, tối mai xong trước chín giờ.

**Trần Việt Hải:** Ba là **Lộc**: chuẩn bị slide về phòng họp, ghi âm và AI chạy tại chỗ. Chuẩn bị sẵn kịch bản cho AI nóng máy, đoạn ghi âm dự phòng khoảng bốn mươi giây, và một cuộc họp mẫu đã có sẵn bản chữ kèm tên người nói trên máy chủ, trước mười hai giờ trưa ngày kia.

**Hoàng Đức Lộc:** Nhận luôn. Trưa ngày kia, trước khi ra trường tổng duyệt, dữ liệu demo sẽ sạch sẽ và sẵn sàng hết.

**Trần Việt Hải:** Bốn là **Trường Huy**: hoàn thiện slide số liệu kiểm thử, dọn sạch bốn vấn đề trong bộ báo cáo năm như vừa nói, và gửi kịch bản dùng thử cho anh Tới vào chiều mai để lấy phản hồi thật điền vào báo cáo.

**Nguyễn Trường Huy:** Tui nhận. Chiều mai tui liên hệ anh Tới luôn, để kịp có kết quả trước buổi tổng duyệt.

**Trần Việt Hải:** Năm là phần của **tui**: rà lại giao diện các màn hình trong kịch bản demo ở cỡ màn hình máy chiếu, viết danh sách thao tác từng phút cho ba máy, và kiểm tra lại toàn bộ bài thuyết trình sau khi mọi người nộp slide tối mai. Mọi người còn ý kiến hay vướng mắc gì cần bàn thêm không?

**Phạm Gia Khánh:** Bên tui rõ hết rồi, không còn vướng gì.

**Nguyễn Quang Huy:** Tui cũng ổn hết.

**Hoàng Đức Lộc:** Bên tui cũng rõ rồi. Lát tắt ghi âm xong nhớ coi bản chữ của buổi họp dài hơn ba mươi phút này, xem máy nhận ra năm giọng mình có đúng không nha.

**Nguyễn Trường Huy:** Đúng rồi, đặc biệt coi nó có phân biệt được giọng tui với giọng Quang Huy không, vì hai đứa cùng tên Huy. Tui ok hết rồi Hải.

**Trần Việt Hải:** Rồi, cảm ơn cả nhóm. Khánh bấm dừng ghi âm giúp tui nha. Hẹn mọi người tối mai chốt slide, chiều ngày kia gặp nhau tổng duyệt. Chào cả nhà!

**Phạm Gia Khánh:** Rồi, tui dừng ghi âm đây. Chào Hải và mọi người!

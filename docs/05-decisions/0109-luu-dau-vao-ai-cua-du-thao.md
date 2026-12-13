# ADR-0109: Lưu nguyên văn hồ sơ đầu vào AI của dự thảo, quản trị xem từ nhật ký hệ thống

- **Trạng thái:** Đã chấp nhận — PO (Hải) quyết định 12/12/2026; chỗ xem chuyển sang nhật ký hệ thống theo review PR #643
  của Lộc cùng ngày, Hải đồng ý ("theo lộc hết"). Điểm 5 (tab Biên bản không có nút xem, bảng có dòng tài liệu) bị thay bởi
  [ADR-0111](0111-chu-toa-thu-ky-xem-ho-so-dau-vao-ai.md) ngày 13/12/2026
- **Ngày:** 2026-12-12
- **Người quyết định:** Hải (PO)
- **Liên quan:** [ADR-0054](0054-ai-du-thao-bien-ban-chay-tai-cho.md) (AI viết dự thảo chạy tại chỗ),
  [ADR-0088](0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md), [ADR-0105](0105-ma-hoa-du-lieu-luc-luu.md) (mã hoá lúc lưu)

## Bối cảnh

Thầy hỏi AI lấy kết quả dự thảo từ đâu. Dự thảo chỉ cho thấy khoảng giờ lời thoại của từng phần mục II (`sources`), không
cho thấy AI thật sự được đưa gì. Bộ viết dự thảo gọi mô hình nhiều lần: mỗi mục nghị sự một lần (phần dài thì nhiều lần rồi
gộp), sau đó một lần viết mục I và III từ các phần đã viết, kết luận của chủ trì và câu giao việc. Kết quả biểu quyết không
qua AI, hệ thống tự chép vào mục III.

Khi hỏi cách hiển thị (bấm từng câu để xem dòng nguồn, một bảng "AI đã dùng gì", hay cả hai), PO chọn bảng: "b là đủ, chỉ cần
biết input của AI là gì (cả prompt)".

Bản đầu đặt nút "AI đã dùng gì" ở tab Biên bản cho Chủ toạ và Thư ký. Lộc review PR #643: Chủ toạ, Thư ký không phải người cần
xem cái này; bấm tạo dự thảo bằng AI thì ghi một dòng nhật ký (trước đó chưa có), và xem hồ sơ đầu vào từ chi tiết dòng đó,
bằng một nút biểu tượng dễ thấy, bảng đặt tên "Hồ sơ đầu vào AI". Hải đồng ý.

## Quyết định

1. Mỗi lần AI viết dự thảo, hệ thống giữ lại từng lần gọi mô hình: bước nào, lời nhắc gửi đi, câu trả lời nguyên văn (trước
   khi dọn Markdown, bỏ hạn bịa…) và thời gian. Kèm theo là lời nhắc hệ thống chung và bản đếm hồ sơ đã dùng: tên cuộc họp,
   số mục nghị sự và kết luận, số câu và những người nói, khoảng giờ, tên tài liệu, các dòng biểu quyết, số câu giao việc.
2. Lưu cùng dự thảo trong cột `meeting_summaries.ai_input` (JSON `SummaryInput`), **mã hoá như `content`** (ADR-0105), và
   bị thay cùng lúc với dự thảo khi AI viết lại. Viết lại thất bại thì dự thảo cũ và dữ liệu của nó cùng ở lại. Sửa tay dự thảo
   không đổi dữ liệu này: nó là của lần AI viết.
3. Mỗi lần Chủ toạ hoặc Thư ký bấm tạo (hoặc tạo lại) dự thảo, nhật ký hệ thống ghi một dòng `summary.requested`
   (*Tạo dự thảo AI*) cùng giao dịch với việc đưa vào hàng chờ. Dòng chỉ trỏ tới dự thảo (`summaryId`, và `occurredAt` trùng
   `requestedAt` của dự thảo), **không chép** lời nhắc hay câu trả lời vào nhật ký.
4. `GET /api/audit-log/{id}/ai-input` trả hồ sơ đầu vào của lần tạo mà dòng đó ghi, sau `RequireAdminUsers()` như mọi phần
   của nhật ký (`403` khi thiếu quyền, kể cả Chủ toạ, Thư ký). Dòng khác hoặc không tồn tại → `404`. Trả kèm `state`: dự thảo
   đã viết xong thì có nội dung; đang viết, thất bại, hay đã bị một lần tạo sau thay (mỗi cuộc họp một dự thảo) thì không.
   **Cuộc họp Mật không hiện nội dung** (`state: secret`), như nhật ký vốn không hiện tên gì của cuộc họp Mật.
5. Tab Biên bản không có nút xem. Trong ngăn chi tiết của dòng *Tạo dự thảo AI*, một nút biểu tượng cạnh tiêu đề mở bảng
   *Hồ sơ đầu vào AI*: bảng hồ sơ đầu vào (biểu quyết ghi rõ "không qua AI", tài liệu ghi rõ "chỉ tên tệp"), lời nhắc hệ
   thống, và từng lần gọi với lời nhắc, câu trả lời, nút sao chép.
6. Dự thảo viết trước thay đổi này không có dòng nhật ký nào để mở; không dựng lại hồ sơ từ dữ liệu hiện tại, vì lời thoại
   có thể đã đổi và các câu trả lời trung gian đã mất.

## Hệ quả

- **Dữ liệu cá nhân (Luật 91/2025/QH15):** lời nhắc chép nguyên văn lời thoại kèm tên người nói, tức là thêm một bản sao lời
  nói của người dự họp. Bản sao này chỉ phục vụ việc giải thích dự thảo, nên: mã hoá lúc lưu, chỉ quản trị xem qua nhật ký (không
  bao giờ với cuộc họp Mật), bị thay mỗi lần viết lại, và bị xoá cùng dự thảo khi cuộc họp bị xoá (khoá ngoại cascade). Câu bị loại hay
  sửa sau khi viết vẫn còn trong bản sao tới lần Tạo lại; điều này giống như dự thảo, vốn cũng viết từ lời thoại lúc đó, và
  màn hình đã báo dự thảo cũ hơn bản ghi (`transcriptChangedAt`).
- Một cuộc họp dài 2 giờ có lời nhắc tổng cộng vài trăm KB. Cột nằm cùng dòng với dự thảo nên mỗi lần đọc dự thảo cũng đọc
  và giải mã nó; ở cỡ này không đáng kể, nếu sau này lớn hơn thì tách sang bảng riêng.
- Quản trị (và người chấm, qua tài khoản quản trị) thấy đúng thứ AI đã được đưa cho từng lần tạo, nên kiểm được câu nào AI
  tự thêm. Chỉ lần tạo còn đứng mới xem được: lần trước đó bị thay cùng dự thảo. Không đổi cách AI viết.
- Chủ toạ, Thư ký không còn thấy hồ sơ này trên tab Biên bản; họ vẫn có khoảng giờ nguồn của từng phần mục II (`sources`).

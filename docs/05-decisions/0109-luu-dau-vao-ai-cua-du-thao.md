# ADR-0109: Lưu nguyên văn dữ liệu AI đã dùng để viết dự thảo, chỉ Chủ toạ và Thư ký xem

- **Trạng thái:** Đã chấp nhận — PO (Hải) quyết định 12/12/2026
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

## Quyết định

1. Mỗi lần AI viết dự thảo, hệ thống giữ lại từng lần gọi mô hình: bước nào, lời nhắc gửi đi, câu trả lời nguyên văn (trước
   khi dọn Markdown, bỏ hạn bịa…) và thời gian. Kèm theo là lời nhắc hệ thống chung và bản đếm hồ sơ đã dùng: tên cuộc họp,
   số mục nghị sự và kết luận, số câu và những người nói, khoảng giờ, tên tài liệu, các dòng biểu quyết, số câu giao việc.
2. Lưu cùng dự thảo trong cột `meeting_summaries.ai_input` (JSON `SummaryInput`), **mã hoá như `content`** (ADR-0105), và
   bị thay cùng lúc với dự thảo khi AI viết lại. Viết lại thất bại thì dự thảo cũ và dữ liệu của nó cùng ở lại. Sửa tay dự thảo
   không đổi dữ liệu này: nó là của lần AI viết.
3. `GET /api/meetings/{id}/summary/input` trả dữ liệu đó, **chỉ cho Chủ toạ và Thư ký hiện tại**. Người khác đọc được cuộc
   họp nhận `403 MSG492`, người không đọc được cuộc họp nhận `404`.
4. Tab Biên bản có nút "AI đã dùng gì" mở một bảng bên phải: bảng hồ sơ đầu vào (biểu quyết ghi rõ "không qua AI", tài liệu
   ghi rõ "chỉ tên tệp"), lời nhắc hệ thống, và từng lần gọi với lời nhắc, câu trả lời, nút sao chép.
5. Dự thảo viết trước thay đổi này không có dữ liệu (`input: null`); không dựng lại từ dữ liệu hiện tại, vì lời thoại có thể
   đã đổi và các câu trả lời trung gian đã mất. Màn hình mời Tạo lại.

## Hệ quả

- **Dữ liệu cá nhân (Luật 91/2025/QH15):** lời nhắc chép nguyên văn lời thoại kèm tên người nói, tức là thêm một bản sao lời
  nói của người dự họp. Bản sao này chỉ phục vụ việc giải thích dự thảo, nên: mã hoá lúc lưu, chỉ hai người chịu trách nhiệm
  biên bản xem, bị thay mỗi lần viết lại, và bị xoá cùng dự thảo khi cuộc họp bị xoá (khoá ngoại cascade). Câu bị loại hay
  sửa sau khi viết vẫn còn trong bản sao tới lần Tạo lại; điều này giống như dự thảo, vốn cũng viết từ lời thoại lúc đó, và
  màn hình đã báo dự thảo cũ hơn bản ghi (`transcriptChangedAt`).
- Một cuộc họp dài 2 giờ có lời nhắc tổng cộng vài trăm KB. Cột nằm cùng dòng với dự thảo nên mỗi lần đọc dự thảo cũng đọc
  và giải mã nó; ở cỡ này không đáng kể, nếu sau này lớn hơn thì tách sang bảng riêng.
- Người duyệt dự thảo thấy đúng thứ AI đã được đưa, nên kiểm được câu nào AI tự thêm. Không đổi cách AI viết.

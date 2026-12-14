# ADR-0112: Chủ toạ, Thư ký xem hồ sơ AI đã dùng ngay ở tab Biên bản; AI không nhận tên tài liệu nữa

- **Trạng thái:** Đề xuất — Lộc 13/12/2026
- **Ngày:** 2026-12-13
- **Người quyết định:** Lộc
- **Thay:** điểm 5 của [ADR-0109](0109-luu-dau-vao-ai-cua-du-thao.md) (tab Biên bản không có nút xem; bảng có dòng tài liệu).
  Các điểm khác của ADR-0109 giữ nguyên.
- **Liên quan:** [ADR-0054](0054-ai-du-thao-bien-ban-chay-tai-cho.md) (bản đầu đưa tên tài liệu cho AI như AI-eCabinet)

## Bối cảnh

ADR-0109 chỉ cho quản trị xem hồ sơ đầu vào AI, từ nhật ký hệ thống. Chủ toạ và Thư ký là người rà soát dự thảo nhưng
không biết AI đã đọc bao nhiêu câu, của ai, trong khoảng giờ nào. Lời nhắc và câu trả lời nguyên văn thì không giúp họ rà soát.

Mỗi lời nhắc tóm tắt còn có dòng `TÀI LIỆU (chỉ có tên, không có nội dung)`. AI không đọc được nội dung tài liệu, và theo Lộc
tên tài liệu trong lời nhắc đôi khi làm model bịa nội dung.

## Quyết định

1. Thẻ *Dự thảo nội dung* ở tab Biên bản có nút biểu tượng *Hồ sơ đầu vào AI*, mở bảng chỉ có phần *Hồ sơ đã dùng*: tên cuộc
   họp, chương trình, lời thoại (số câu, khoảng giờ, người nói), câu giao việc nếu có, biểu quyết. Bảng này không có lời nhắc,
   câu trả lời, thời điểm viết hay tên model.
2. Dữ liệu đi kèm `GET /api/meetings/{id}/summary`, trường `inputFacts`, chỉ Chủ toạ và Thư ký hiện tại nhận được; người khác
   luôn nhận `null`, kể cả khi dự thảo đã duyệt. Lời nhắc và câu trả lời không bao giờ có trong response này: chúng vẫn chỉ
   đọc được từ nhật ký hệ thống, theo ADR-0109.
3. AI không nhận tên tài liệu nữa: bỏ dòng `TÀI LIỆU` khỏi lời nhắc, bỏ `documents` khỏi hồ sơ lưu lại và bỏ dòng *Tài liệu*
   khỏi bảng ở cả hai chỗ.
4. Hai chỗ dùng chung một biểu tượng: đồng hồ quay ngược, nửa vòng nét đứt.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Cho Chủ toạ, Thư ký gọi `GET /api/audit-log/{id}/ai-input` | Không thêm trường | Mở nhật ký (BR-012) cho người không phải quản trị, lộ cả lời nhắc | Sai ranh giới quyền |
| Endpoint riêng cho hồ sơ đã dùng | Response dự thảo nhỏ hơn | Thêm một lần gọi và một lần kiểm tra quyền cho vài dòng dữ liệu | Response dự thảo đã có sẵn đúng quyền |
| Chỉ bỏ dòng *Tài liệu* khỏi bảng, giữ trong lời nhắc | Không đổi đầu vào của AI | Bảng không còn đúng với thứ AI nhận | Lộc chọn bỏ cả hai |

## Hệ quả

- Chủ toạ, Thư ký vốn đọc được lời thoại, chương trình và biểu quyết của cuộc họp, kể cả cuộc họp Mật, nên bảng không cho
  họ thêm dữ liệu nào.
- Dự thảo viết trước ADR-0109 không lưu hồ sơ đầu vào nên không có nút. Dự thảo viết trong thời gian giữa hai ADR vẫn còn tên
  tài liệu trong lời nhắc nguyên văn ở nhật ký, nhưng bảng không liệt kê nữa.
- Đầu vào của AI đổi nên chất lượng dự thảo có thể đổi. Chưa chạy lại bộ đo [`tests/ai/`](../../tests/ai/README.md); cần chạy trên
  máy có model trước khi so với số liệu cũ.

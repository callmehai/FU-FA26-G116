# ADR-0100: Phần II của dự thảo AI viết thành đoạn văn, bỏ bước đổi tên người nói bằng code

- **Trạng thái:** Đề xuất — Hải 03/12/2026 ("làm 1, làm được 2 như ảnh ko, bố cục đẹp"), theo phản hồi của Lộc
- **Ngày:** 2026-12-03
- **Người quyết định:** chờ PO duyệt
- **Thay:** [ADR-0098](0098-du-thao-ai-sua-nguoi-noi-bang-code.md)

## Bối cảnh

Lộc báo phần II của dự thảo cuộc "Họp ngày 28/11" tệ hơn hẳn bản đưa vào biên bản ngày 30/11. Đối chiếu trên server
ngày 03/12, đầu vào và máy chạy đều không phải lý do:

- Bản ghi được chuyển chữ lại, nhưng Voice ID gán tên y như ngày 28/11 và cuộc họp không có sửa tay nào.
- Laptop Khánh và Mac của Hải chạy cùng một file model (`qwen2.5:7b-instruct`, Q4_K_M, digest `845dbda0ea48`) với
  cùng context 4096. Dự thảo tạo trên máy Khánh lúc 11:16 vẫn mắc đúng các lỗi của bản tạo trên Mac.

Có hai lỗi:

1. **Sai người nói.** Sau bản ngày 30/11, code chỉ có một thay đổi: bước đổi tên của ADR-0098. Trong cuộc họp này Gia
   Khánh nói khoảng 74% số từ, nên lời của Khánh chứa gần đủ từ của mọi câu. Chạy đúng code đó trên bản ghi thật, câu
   "Nguyễn Quang Huy hỏi về quyền truy cập tài liệu mật" bị đổi thành "Gia Khánh hỏi về quyền truy cập tài liệu mật",
   và các câu khác cũng vậy. Kết quả là những đoạn "Gia Khánh hỏi… Gia Khánh giải thích…". Người hỏi gần như luôn nói
   ít hơn người trả lời, nên phép so số từ này nghiêng về người nói nhiều. Chính ADR-0098 cũng ghi tác dụng nằm trong
   sai số.
2. **Bố cục.** Prompt cho model tự chọn giữa đoạn văn và gạch đầu dòng. Cùng một code, có mục ra một đoạn liền, có mục
   ra dòng "Tóm tắt nội dung:" kèm 18 gạch đầu dòng. Lộc muốn mỗi mục viết liền một cụm, như dự thảo của các cuộc họp
   khác.

## Quyết định

1. Bỏ bước đổi tên người nói bằng code (`SpeakerGrounding`) của ADR-0098. Tên người nói trong phần II lấy nguyên từ
   câu model viết.
2. Mỗi mục của phần II là một đoạn văn đặt dưới tên mục:
   - prompt yêu cầu viết một đoạn liền, không gạch đầu dòng, không đánh số, không dòng tiêu đề;
   - nếu model vẫn liệt kê, code nối lại thành một đoạn: bỏ dòng mở đầu kiểu "Tóm tắt nội dung:", mỗi ý thành một
     câu, các ý của một danh sách mở bằng dấu hai chấm ("gồm:") nối bằng dấu phẩy.
3. Cuộc họp không có chương trình vẫn giữ tiêu đề từng vấn đề ("1. <vấn đề>"); dưới mỗi tiêu đề là một đoạn văn.

## Hệ quả

- Phần II luôn có cùng một bố cục: tên mục, rồi một đoạn văn.
- Lỗi gán ý cho sai người mà ADR-0098 nhắm tới vẫn còn, ở mức của vòng 6 (khoảng 11% ý). Thư ký sửa khi đọc dự
  thảo. Muốn giảm thêm thì phải đổi model hoặc đổi cách chia lời thoại, như ADR-0098 đã ghi.
- Phần III không đổi: kết luận và nhiệm vụ vẫn được kiểm bằng code theo ADR-0097.

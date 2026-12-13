# ADR-0111: Xem tài liệu cuộc họp Mật trả tệp gốc, watermark chỉ phủ trên trình xem

- **Trạng thái:** Đã chấp nhận — PO (Hải) ngày 13/12/2026, sau đợt đo tải luồng tài liệu
- **Ngày:** 2026-12-13
- **Người quyết định:** Hải (PO)
- **Ticket:** SCRUM-286
- **Thay một điểm của:** [ADR-0103](0103-watermark-ban-tai-ve-tai-lieu-cuoc-hop.md) — câu "Với cuộc họp Mật, lần xem trả
  bản sao có watermark" ở điểm 3 và `MSG488`. Mọi điểm khác của ADR-0103 giữ nguyên: dòng watermark, lớp phủ trên trình
  xem, bản tải về có watermark (`MSG487`), tiến trình con gắn watermark.

## Bối cảnh

ADR-0103 cho lần xem tài liệu cuộc họp Mật trả bản sao có watermark, để ai mở DevTools cũng chỉ lấy được bản có tên mình.
Đo tải ngày 13/12/2026 trên máy dev cho thấy cái giá: mỗi lần mở là một lượt gắn watermark trong tiến trình con, chỉ có 2 lượt
cùng lúc, khoảng 0,45 giây một lượt với PDF thường. Cả phòng cùng mở một tài liệu lúc Chủ toạ chiếu:

| Số người mở cùng lúc | Người cuối chờ |
|---|---|
| 30 | 7,6 giây |
| 60 | 13,6 giây |
| 120 | 27 giây |
| 200 | 62 người nhận "thử lại" |

PDF scan lớn hay XLSX nhiều dòng còn chậm hơn. Trong khi đó tài liệu Thường và Nội bộ mở trong khoảng 40 ms.

## Quyết định

1. **Lần xem tài liệu cuộc họp Mật trả tệp gốc**, như cuộc họp Thường và Nội bộ (ADR-0018). Server không gắn watermark khi
   xem, ở mọi mức mật.
2. **Trình xem phủ lớp chữ tên người xem lên mọi loại tệp**, kể cả PDF của cuộc họp Mật (trước đây PDF Mật không phủ vì trang
   đã có watermark).
3. **Mỗi lần xem tài liệu Mật vẫn ghi nhật ký** `DocumentViewed` (BR-011, ADR-0089); `watermark` trong `details` là `null`
   vì không có bản sao nào được gắn.
4. **Tải về tài liệu Mật vẫn bị chặn** (`MSG159`). Bản tải về của cuộc họp Thường và Nội bộ vẫn là bản sao có watermark.
5. **`MSG488` ngừng dùng**, không tái cấp.
6. **Trình xem và nút Tải về tự thử lại khi server bận** (`503`): sau khoảng 2, 4 rồi 8 giây (lệch ngẫu nhiên ±25% để các máy
   không cùng gọi lại một lúc), vẫn hiện "Đang tải" trong lúc chờ; hết ba lần mới báo lỗi.
7. **Không thêm hàng đợi hay worker gắn watermark.** Sau điểm 1 chỉ bản tải về được gắn, và tải về là việc từng người, không
   dồn cả phòng một lúc. 2 lượt, chờ lượt 30 giây, giới hạn 30 giây giữ nguyên; điểm 6 lo trường hợp bận.

## Hệ quả

- Mở tài liệu Mật nhanh như tài liệu thường: không còn nút thắt 2 lượt khi cả phòng cùng mở.
- Đánh đổi: người xem tài liệu Mật mà biết dùng DevTools hay gọi thẳng API lấy được tệp gốc sạch. Lớp phủ chỉ ngăn chụp màn
  hình vô danh. Bù lại, mỗi lần lấy tệp đều nằm trong nhật ký kiểm toán với tài khoản và giờ, nên tệp lọt ra vẫn truy được
  những ai đã mở.
- Không có cache phía trình duyệt cho tài liệu Mật và không tải trước khi rê chuột: mỗi lần lấy tệp là một dòng "đã xem"
  trong nhật ký, tải trước sẽ ghi những lần xem không có thật. Server vẫn gửi `Cache-Control: private, no-store`.

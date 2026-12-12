# ADR-0106: Chủ toạ ban hành biên bản bất cứ lúc nào sau khi họp kết thúc

- **Trạng thái:** Chấp nhận — Hải (PO) chốt 12/12/2026, phương án (a)
- **Ngày:** 2026-12-12
- **Người quyết định:** Hải (PO)
- **Liên quan:** SCRUM-33 (UC-72 gửi duyệt, UC-73 duyệt và ban hành, UC-74 trả lại); thay
  [ADR-0101](0101-chu-toa-tu-sua-bien-ban-thi-duyet-luon.md)

## Bối cảnh

ADR-0101 (PR #613) cho Chủ toạ duyệt thẳng bản nháp khi chính Chủ toạ là **người viết sau cùng**, và thêm cột
`meeting_minutes.last_edited_by_id` để biết điều đó. Review sau đó chỉ ra điều kiện này không giữ được gì: Chủ toạ mở
bản nháp, bấm Lưu một lần không đổi chữ nào là thành người viết sau cùng. Nghĩa là bước "Gửi duyệt" của Thư ký vốn đã là
tuỳ chọn; quy tắc chỉ bắt Chủ toạ bấm thêm một nút vô nghĩa và để lại một cột không ai cần.

## Quyết định

1. Chủ toạ hiện tại duyệt và ban hành biên bản **bất cứ lúc nào sau khi cuộc họp kết thúc**: bản `Draft`, `Rejected`
   (kể cả bản chính Chủ toạ vừa trả lại) hay `WaitingApproval` đều được, Thư ký đã gửi duyệt hay chưa, ai sửa sau cùng
   cũng vậy.
2. Cuộc họp chưa kết thúc thì từ chối `409` `MSG426` (cùng tình huống với gửi duyệt; câu chữ đổi thành "Chỉ gửi duyệt
   hoặc ban hành biên bản sau khi cuộc họp kết thúc."). Bản đã `Issued` hoặc `Superseded` vẫn `409` `MSG429`. Thư ký
   duyệt vẫn `403` `MSG428`, người khác `404`.
3. Mọi ràng buộc khác của việc duyệt giữ nguyên: tích "đã đọc và đồng ý ban hành" (`MSG486`), `updatedAt` chống ghi đè
   (`MSG401`), khoá dòng cuộc họp và biên bản, nhật ký `minutes.issued`, thông báo và email ban hành cho người đọc.
4. Luồng Thư ký gửi duyệt và Chủ toạ trả lại kèm lý do vẫn chạy như cũ, chỉ không còn bắt buộc.
5. Bỏ cột `meeting_minutes.last_edited_by_id` bằng migration mới `DropMinutesLastEditor`; `MinutesLastEditor` đã lên
   `app` nên không sửa.
6. Màn hình: Chủ toạ thấy "Duyệt và ban hành" trên bản nháp hoặc bản bị trả lại mới nhất khi cuộc họp đã kết thúc
   (server vẫn trả `canIssue`, giờ không phụ thuộc người sửa sau cùng).

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| (a) Chủ toạ ban hành bất cứ lúc nào sau khi họp | Quy tắc nói thẳng điều hệ thống thực sự cho phép; bỏ được một cột | Thư ký có thể chưa kịp xem bản cuối | Được chọn |
| (b) Giữ "người viết sau cùng" nhưng chỉ tính khi nội dung đổi | Giữ ý ADR-0101 | Sửa một dấu cách là qua; vẫn cần cột | Vẫn là điều kiện hình thức |
| (c) Bắt buộc Thư ký gửi duyệt như trước ADR-0101 | Luồng hai bước rõ ràng | Chủ toạ tự viết vẫn phải nhờ Thư ký bấm | PO đã bác ngày 03/12/2026 |

## Hệ quả

- Migration `DropMinutesLastEditor` **không chỉ thêm**: bản đang chạy ghi và đọc `last_edited_by_id`, nên file
  migration mang chữ `deploy: not-additive` để workflow deploy dừng app trước khi migrate và khôi phục backup nếu phải
  quay lại (ADR-0105).
- Biên bản Chủ toạ ban hành thẳng có `submittedBy` trống, không ai nhận "Biên bản chờ duyệt".
- BA cập nhật UC-72, UC-73, sequence diagram và BR-135, BR-136: bỏ điều kiện "Chủ toạ là người viết sau cùng", thêm luồng
  Chủ toạ ban hành không qua gửi duyệt và EX "cuộc họp chưa kết thúc" cho UC-73.

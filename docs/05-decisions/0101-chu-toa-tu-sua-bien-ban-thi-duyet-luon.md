# ADR-0101: Chủ toạ tự tạo hoặc sửa biên bản thì duyệt luôn, không chờ Thư ký gửi

- **Trạng thái:** Bị thay bởi [ADR-0106](0106-chu-toa-ban-hanh-bien-ban-sau-hop.md) ngày 12/12/2026. Trước đó: Chấp nhận — Hải chốt 03/12/2026
- **Ngày:** 2026-12-03
- **Người quyết định:** Hải (PO)
- **Liên quan:** SCRUM-33 (UC-72 gửi duyệt, UC-73 duyệt và ban hành)

## Bối cảnh

Luồng SCRUM-33 chỉ có một đường: Thư ký gửi duyệt, biên bản sang `WaitingApproval`, rồi Chủ toạ mới duyệt được. Chủ toạ
được tạo và sửa bản nháp như Thư ký, nhưng sửa xong thì không có nút duyệt: phải nhờ Thư ký bấm "Gửi duyệt" cho một nội
dung chính Chủ toạ vừa viết. Hải 03/12/2026: "khi chủ toạ tự sửa/tạo thì nút phải là bấm Duyệt".

## Quyết định

1. Biên bản lưu **người viết sau cùng** (`meeting_minutes.last_edited_by_id`): người tạo, tạo lại, lưu, hoặc mở bản
   đính chính.
2. Biên bản còn `Draft` hoặc `Rejected`, cuộc họp đã kết thúc, và người viết sau cùng là Chủ toạ hiện tại: Chủ toạ duyệt
   và ban hành luôn. Vẫn phải tích "đã đọc và đồng ý ban hành" như duyệt thường. Biên bản không qua `WaitingApproval`,
   `submittedBy` để trống.
3. Thư ký sửa sau Chủ toạ thì quay về luồng cũ: Thư ký gửi duyệt rồi Chủ toạ duyệt. Chủ toạ bấm duyệt lúc đó nhận
   `409` `MSG429` như duyệt một bản chưa chờ duyệt.
4. Màn hình: Chủ toạ là người viết sau cùng thì thấy "Duyệt và ban hành" thay cho "Gửi duyệt" (server trả `canIssue`).

## Hệ quả

- Thêm một cột và một *migration*; dòng cũ có cột này trống nên đi luồng cũ cho tới khi có người lưu lại.
- Người đọc cuộc họp vẫn nhận thông báo và email ban hành như trước; không ai nhận "Biên bản chờ duyệt".
- BA cập nhật UC-72, UC-73 và sequence diagram: thêm luồng Chủ toạ tự duyệt bản mình viết.

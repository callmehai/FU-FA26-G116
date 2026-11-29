# ADR-0093: Giọng thứ hai của một người không giống giọng đầu vẫn được gợi ý, không tự gán

- **Trạng thái:** Đề xuất — Hải 29/11/2026
- **Ngày:** 2026-11-29
- **Người quyết định:** Hải (PO)
- **Bổ sung:** [ADR-0045](0045-may-tu-gan-ten-khi-giong-khop-ro.md) (`SecondVoiceThreshold`),
  [ADR-0087](0087-sat-diem-van-goi-y-khong-tu-gan.md) (gợi ý sát điểm, không tự gán). Giữ mọi ngưỡng.

## Bối cảnh

Buổi họp kết hợp thử ngày 29/11/2026 (gỡ băng lúc 18:36), mic phòng Takstar BM-630USB. Máy tách giọng Lộc thành hai:

- `SPEAKER_00`: Lộc, gợi ý chắc, tự gán.
- `SPEAKER_04` (81 giây, "Người nói 5"): khớp nhất vẫn là Lộc, 0,709, hơn người xếp sau rõ ràng, qua cả
  `SuggestThreshold` (0,6) lẫn `SecondVoiceThreshold` (0,7). Nhưng vector giọng của nó giống `SPEAKER_00` dưới
  `SameVoiceThreshold` (0,7), nên `SpeakerMatcher` bỏ hẳn: **không gợi ý ai**. Vòng gợi ý sát điểm (ADR-0087) cũng không
  gợi ý một người đã có tên ở giọng khác.

Thư ký nhìn thấy "Người nói 5" trống, phải tự nghe và chọn trong cả danh sách, dù máy biết người khớp nhất là Lộc.

`SameVoiceThreshold` có lý do (đo 29/10/2026): thiếu nó, người chưa đăng ký có giọng gần một người đã đăng ký bị **gán**
tên người đó. Ngưỡng này cần giữ cho việc tự gán.

## Quyết định

Trong `SpeakerMatcher.Suggest`, một giọng bị loại chỉ vì không giống giọng đầu của người đó vẫn được gợi ý người đó ở
dạng không chắc (`Sure: false`). Điều kiện:

- người đó là người khớp nhất của giọng, hơn người xếp sau ít nhất `SuggestMargin`;
- điểm so với giọng mẫu đạt `SecondVoiceThreshold` (0,7). Người lạ ngày 31/10 (0,645) vẫn không được gợi ý;
- giọng chưa có gợi ý nào khác (kể cả gợi ý nhận theo giọng đầu của ADR-0050).

Giống ADR-0087, máy không tự gán: `TranscriptionService` chỉ tự gán gợi ý chắc. `SameAs` trỏ giọng này về giọng chắc
hơn, và FE hiện sẵn "Khớp giọng nhất: Lộc · cùng giọng với Người nói 1". Không cần sửa FE, không cần migration.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Giữ nguyên | An toàn tuyệt đối với người lạ | Thư ký không được gợi ý gì dù máy biết | Bỏ phí thông tin |
| Hạ `SameVoiceThreshold` | Tự gán được | Người lạ giống giọng bị gán nhầm tên (11% lời của họ ở ngưỡng cũ) | Gán nhầm người là lỗi nặng |
| Gợi ý không chắc (chọn) | Thư ký thấy người khớp nhất, xác nhận một lần bấm | Người lạ giống giọng một thành viên có thể được gợi ý tên đó | Chỉ là gợi ý, Thư ký quyết |

## Hệ quả

- Người nói bị tách làm hai được gợi ý cả hai giọng; giọng thứ hai cần Thư ký xác nhận.
- Khách hoặc người chưa đăng ký có giọng gần một thành viên (đạt 0,7 so với giọng mẫu) có thể hiện "Khớp giọng nhất:
  <thành viên>". Thư ký phải nghe trước khi xác nhận; dòng "cùng giọng với" nhắc rằng đây có thể là một người bị tách.
- Nhật ký "Voice scores" ghi giọng này là `(near tie)` như gợi ý không chắc khác.

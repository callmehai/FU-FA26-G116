# ADR-0110: Giọng mẫu thu hộ dùng để nhận giọng ngay, chưa xác nhận chỉ là tự xoá sau 30 ngày

- **Trạng thái:** Đã chấp nhận — PO (Hải) đồng ý ngày 12/12/2026 theo đề nghị của Lộc
- **Ngày:** 2026-12-12
- **Người quyết định:** Hải (PO), Lộc đề nghị
- **Thay một điểm của:** [ADR-0107](0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md) — gạch đầu dòng "Không dùng để nhận
  giọng" ở điểm 1 và câu tương ứng ở điểm 9. Mọi điểm khác của ADR-0107 giữ nguyên: hỏi chính chủ, xác nhận, từ chối, 30 ngày,
  6 tháng, báo trước 14 ngày, việc định kỳ.
- **Liên quan:** [ADR-0027](0027-voice-id-co-dong-y.md), [ADR-0048](0048-thong-bao-voice-id-1-2-may-tu-dien-ten.md),
  [ADR-0073](0073-hoi-y-nguoi-duoc-thu-moi-lan-thu-ho.md), [ADR-0104](0104-nguoi-thu-ho-dong-y-dieu-khoan-thay.md)

## Bối cảnh

ADR-0107 coi đồng ý do người thu hộ ghi thay là chưa đủ để xử lý: giữ mẫu nhưng không dùng mẫu để nhận người cho tới khi chính
chủ xác nhận. Lộc đề nghị ngày 12/12/2026: giọng thu hộ dùng được ngay, không phải tạm thời; điều duy nhất phụ thuộc vào xác
nhận là sau 30 ngày chưa có xác nhận của chủ giọng thì tự xoá. Hải đồng ý.

Lý do thực tế: người được thu hộ thường là người mới, chưa đăng nhập. Nếu chờ họ xác nhận, các cuộc họp đầu tiên của họ (đúng
lúc cần nhất) không có tên trong bản gỡ băng, Thư ký phải gán tay.

## Quyết định

1. **Dùng ngay.** Mẫu dưới một đồng ý còn hiệu lực đều được so giọng, gợi ý và tự điền tên, đồng ý đó chờ xác nhận hay không
   (`VoiceIdRules.UsableForMatching` = đồng ý chưa rút). Ngưỡng và điều kiện thông báo 1.2 trở lên để tự điền tên giữ nguyên.
2. **Xác nhận chỉ quyết định có bị xoá hay không.** Câu hỏi khi đăng nhập, `MSG489`, `MSG490`, `MSG491`, hạn 30 ngày và việc
   định kỳ giữ nguyên như ADR-0107. Quá hạn hoặc từ chối: kết thúc đồng ý đúng đường rút đồng ý, nên xoá cả giọng mẫu, gợi ý
   và **tên máy đã tự điền** trong thời gian chờ. Tên Thư ký gán tay giữ nguyên, như khi rút đồng ý.
3. **Chính chủ tự ghi mẫu vẫn phải xác nhận trước** (`409 MSG308`), như ADR-0107: tự ghi là thao tác của chính họ, nên họ
   bấm xác nhận một lần trước.
4. **Thông báo Voice ID lên 1.7** (ADR-0048: đổi câu chữ là đổi phiên bản). Mục "Lưu bao lâu" nay nói: nếu người thu hộ đồng ý
   thay tôi, giọng mẫu được dùng ngay và tôi tự xác nhận trong 30 ngày; quá hạn chưa xác nhận hoặc từ chối thì bị xoá. Người
   đang đồng ý 1.6 thấy lời mời đồng ý điều khoản mới với đúng dòng thay đổi đó. Thông báo gửi chủ mẫu sau mỗi lần thu hộ, hộp
   thoại xác nhận và màn thu hộ đổi câu tương ứng.

## Nghĩa vụ dữ liệu cá nhân

Giọng dùng để nhận người là dữ liệu cá nhân nhạy cảm (Luật 91/2025/QH15, Nghị định 356/2025/NĐ-CP). ADR-0107 đã nêu đồng ý do
người thu ghi thay không chứng minh được bằng thao tác của chính chủ. Quyết định này chấp nhận xử lý dựa trên lời xác nhận của
người thu trong tối đa 30 ngày. Các biện pháp đi kèm, giữ từ ADR-0073, ADR-0104 và ADR-0107:

- người thu phải xác nhận đã hỏi và người đó đồng ý **trước mỗi lần thu** (`personAgreed`), nhật ký ghi tên người thu;
- chủ mẫu được báo ngay sau mỗi lần thu, kèm hạn xác nhận và cách từ chối;
- chủ mẫu từ chối hoặc rút đồng ý bất cứ lúc nào, và mọi thứ suy ra từ giọng của họ bị xoá trong cùng giao dịch;
- không có câu trả lời trong 30 ngày thì hệ thống tự xoá như từ chối, không giữ thêm.

Đây là đánh đổi PO chọn cho phạm vi đồ án (một tổ chức, người thu là cán bộ được quản trị viên giao quyền). Triển khai thật nên
xem lại với bộ phận pháp chế.

## Hệ quả

- Không đổi cơ sở dữ liệu, không thêm mã thông báo.
- `VoiceIdRules.NoticeVersion` = `1.7`; FE thêm dòng thay đổi 1.7 vào lời mời đồng ý lại.
- Test: mẫu thu hộ chưa xác nhận được gợi ý và tự điền tên; đồng ý đã rút thì không.
- Đặc tả UC Voice ID, UC thu giọng mẫu hộ và BR liên quan cần BA cập nhật ở BA Final Review (thay câu "chưa xác nhận thì chưa
  dùng để nhận giọng").

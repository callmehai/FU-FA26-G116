# ADR-0104: Người thu giọng mẫu hộ xác nhận đồng ý điều khoản Voice ID thay người chưa đồng ý

- **Trạng thái:** Đề xuất — chờ PO xác nhận
- **Ngày:** 2026-12-10
- **Người quyết định:** Lộc (báo lỗi 10/12/2026)
- **Thay một điểm của:** [ADR-0073](0073-hoi-y-nguoi-duoc-thu-moi-lan-thu-ho.md) ("đồng ý thường trực chỉ do chính người đó
  cho; không ai đồng ý thay được"). Phần còn lại của ADR-0073 và [ADR-0071](0071-thu-giong-mau-ho-bat-ky-luc-nao.md) giữ nguyên.
- **Liên quan:** [ADR-0027](0027-voice-id-co-dong-y.md), [ADR-0049](0049-vo-hieu-hoa-tai-khoan-ket-thuc-voice-id.md)

## Bối cảnh

Lộc báo (10/12/2026): quản trị viên tạo tài khoản mới, chủ tài khoản chưa đăng nhập lần nào. Quản trị viên mở *Quản trị →
Người dùng → nút micro* để thu giọng mẫu hộ thì bị chặn: hộp thoại báo "Người này chưa đồng ý điều khoản Voice ID mới", không
có nút Thu; gọi thẳng `POST /api/users/{userId}/voice-collection/samples` (có `personAgreed=true`) trả `409 MSG475`. Muốn thu,
người đó phải tự đăng nhập, vào *Giọng nói của tôi* và bấm đồng ý, trong khi hộp thoại thu hộ đã có ô "Đã hỏi, *tên* đồng ý"
để người thu xác nhận thay. Thu giọng mẫu hộ lúc nhận người mới (người đang ngồi cạnh quản trị viên) là trường hợp chính của
quyền "Thu giọng mẫu hộ", nên bước này chặn đúng việc quyền đó sinh ra để làm.

## Quyết định

1. **Người chưa từng đồng ý Voice ID: xác nhận của người thu cũng là đồng ý điều khoản.** Mẫu thu hộ gửi lên với
   `personAgreed=true` cho người **chưa từng có dòng `voice_consents` nào** (tài khoản mới, chưa đăng nhập; hoặc chưa bao giờ
   bật Voice ID) thì tạo một dòng đồng ý theo thông báo hiện hành (`VoiceIdRules.NoticeVersion`, mục đích hiện hành), cùng
   giao dịch và dưới cùng khoá với mẫu. Người đã đồng ý 1.4 trở lên: không đổi gì.
2. **Ai đã từng có đồng ý thì tự quyết lại, không ai đồng ý thay.** Đồng ý theo thông báo trước 1.4 (họ đã đăng nhập, đã thấy
   lời mời "Đồng ý điều khoản mới" mà chưa bấm), đã rút, hoặc Voice ID đã kết thúc khi tài khoản bị vô hiệu hoá (ADR-0049):
   vẫn `409 MSG475`, trước khi tệp tới máy nhận dạng. Gia hạn thay họ sẽ bật luôn việc tự điền tên theo giọng (1.2) cho mẫu
   họ tự thu, điều ADR-0071 đã nói rõ là không làm khi người đó chưa tự đồng ý bản mới.
3. **Không tick thì không có gì**: thiếu `personAgreed=true` vẫn là `400 MSG483`, không tạo đồng ý, không lưu mẫu.
4. **Đồng thời.** Trong giao dịch, khoá dòng `users` của người được thu (`FOR SHARE`) trước, rồi dòng đồng ý (`FOR UPDATE`),
   cùng thứ tự với vô hiệu hoá tài khoản: vô hiệu hoá đang chạy thì chờ lần thu xong rồi kết thúc đồng ý và xoá mẫu; đã vô
   hiệu hoá thì lần thu trả `404`. Nếu chính người đó (hoặc người thu khác) đồng ý đúng lúc mẫu đang được nhận dạng, chỉ mục
   duy nhất giữ một dòng đồng ý; lần thu chạy lại giao dịch một lần và lưu mẫu dưới dòng đó, không mất mẫu.
5. **Bằng chứng.** Dòng nhật ký `voice.consent_granted` mang `actorId` là người thu, `details` có `userId` của người được thu
   và `onBehalf: true`. Dòng `voice.sample_added` có thêm `consentedFor: true|false`. Không thêm cột: nhật ký kiểm toán vốn
   chỉ thêm, không sửa, như ADR-0073 đã chọn. Trang *Giọng nói của tôi* chưa hiện ai đã xác nhận thay (chỉ có thông báo và
   nhật ký); muốn hiện thì cần thêm trường vào `/api/me/voice`.
6. **Người được thu được báo ngay.** Thông báo `VoiceSampleCollected` của lần thu đó thêm câu: người thu đã xác nhận bạn đồng
   ý điều khoản Voice ID; rút đồng ý bất cứ lúc nào ở *Giọng nói của tôi*, rút thì mọi giọng mẫu bị xoá. Lần đầu đăng nhập,
   họ thấy Voice ID đang bật và mẫu thu hộ trong danh sách của mình.
7. `GET /api/users/{userId}/voice-collection`: `consented` giữ nghĩa cũ (đang đồng ý 1.4 trở lên); `canCollect` đổi thành
   "đã đồng ý, hoặc chưa từng có đồng ý, và chưa đủ 5 mẫu". FE hiện nút Thu theo `canCollect` nên không cần đổi để chạy.

## Nghĩa vụ theo Luật 91/2025/QH15 và Nghị định 356/2025/NĐ-CP

Đây là chỗ ADR này nới so với ADR-0073, nên ghi rõ:

- **Đồng ý của chính chủ** (Luật, Điều 9): đồng ý vẫn là của người được thu, nói trực tiếp với người thu; hệ thống chỉ ghi lại
  lời xác nhận của người thu, có tên người xác nhận. Nó không chứng minh được bằng chính thao tác của chủ mẫu như ô đồng ý ở
  trang của họ. Bù lại: chủ mẫu được báo ngay, rút được bất cứ lúc nào, và rút là xoá hết.
- **Im lặng không phải đồng ý** (Điều 9 khoản 4 điểm d): không có ô tick sẵn; người thu phải tick cho từng lần thu.
- **Người đã được hỏi**: ai đã từng có đồng ý (đã rút, đồng ý bản cũ, hoặc bị kết thúc khi vô hiệu hoá) không bị đồng ý thay
  (điểm 2). Đồng ý thay chỉ mở cho người chưa từng được hệ thống hỏi.
- **Đọc đúng thông báo**: người thu phải đọc hoặc giải thích mục đích ở thông báo hiện hành cho người được thu trước khi tick.
  Hộp thoại thu hộ hiện chỉ ghi "đồng ý cho thu giọng mẫu lần này"; nên đổi thành câu nhắc cả điều khoản Voice ID (việc của FE,
  xem Hệ quả).

## Hệ quả

- Tài khoản mới, chưa đăng nhập, được quản trị viên thu giọng mẫu hộ ngay. Người đồng ý bản cũ vẫn phải tự đồng ý lại.
- `MSG475` giữ mã (cùng tình huống: người được thu không cho phép thu hộ, chỉ họ bật được), đổi điều kiện thành "đồng ý trước
  1.4, đã rút, hoặc Voice ID đã kết thúc" và đổi lời: "Người này đã từng dùng Voice ID nên cần tự đồng ý điều khoản mới ở
  trang Giọng nói của tôi."
- Port `IVoiceIdRepository` thêm `HasAnyConsentAsync` và `LockActivePersonAsync`.
- **Không triển khai riêng phần BE trước phần FE dưới đây**: ADR này dựa trên việc người thu biết ô tick là đồng ý điều khoản.
- **Việc của FE, chưa làm trong thay đổi này**: (a) hộp thoại thu hộ vẫn hiện dòng "Người này chưa đồng ý điều khoản Voice ID
  mới. Họ bật ở trang Giọng nói của tôi." khi `consented` là `false`, nay đã có nút Thu bên cạnh: nên đổi thành câu báo việc
  tick sẽ ghi nhận đồng ý thay; (b) nhãn ô tick nên nói cả điều khoản Voice ID khi `consented` là `false`.
- Đặc tả UC thu giọng mẫu hộ, BR liên quan, sequence diagram `UC57b` và test case `MSG475` trong `docs/08-reports/test-reports/`
  cần BA/tester cập nhật ở BA Final Review.

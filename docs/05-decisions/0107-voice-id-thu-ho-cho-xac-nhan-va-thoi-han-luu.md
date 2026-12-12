# ADR-0107: Đồng ý Voice ID do người thu hộ ghi thay chờ chính chủ xác nhận; giọng mẫu lưu tối đa 6 tháng

- **Trạng thái:** Đã chấp nhận — PO (Hải) quyết định 12/12/2026. Điểm "Không dùng để nhận giọng" (điểm 1) bị thay bởi
  [ADR-0110](0110-voice-id-thu-ho-dung-ngay.md) cùng ngày: mẫu thu hộ dùng ngay, chưa xác nhận chỉ là tự xoá sau 30 ngày
- **Ngày:** 2026-12-12
- **Người quyết định:** Hải (PO)
- **Thay:** [ADR-0104](0104-nguoi-thu-ho-dong-y-dieu-khoan-thay.md) (đồng ý thay là đồng ý luôn). Các điểm khác của ADR-0104 giữ
  nguyên: chỉ người chưa từng có đồng ý mới được ghi thay, khoá dòng `users` rồi dòng đồng ý, nhật ký `onBehalf`.
- **Liên quan:** [ADR-0027](0027-voice-id-co-dong-y.md), [ADR-0048](0048-thong-bao-voice-id-1-2-may-tu-dien-ten.md),
  [ADR-0049](0049-vo-hieu-hoa-tai-khoan-ket-thuc-voice-id.md), [ADR-0071](0071-thu-giong-mau-ho-bat-ky-luc-nao.md),
  [ADR-0073](0073-hoi-y-nguoi-duoc-thu-moi-lan-thu-ho.md)

## Bối cảnh

ADR-0104 cho người có quyền "Thu giọng mẫu hộ" ghi nhận đồng ý Voice ID thay một người chưa từng đồng ý (tài khoản mới, chưa
đăng nhập), và đồng ý đó có hiệu lực ngay: máy so giọng và tự điền tên người đó trong bản gỡ băng từ lần thu đầu. Giọng dùng
để nhận người là dữ liệu cá nhân nhạy cảm; đồng ý cho loại dữ liệu này phải là của chính chủ, mà hệ thống chỉ có lời xác nhận
của người thu. Ngoài ra giọng mẫu chưa có thời hạn lưu: mẫu thu một lần được giữ tới khi người đó rút đồng ý.

PO quyết định ngày 12/12/2026:

- **A.** Đồng ý thu hộ chỉ là tạm thời. Người được thu tự xác nhận hoặc từ chối khi đăng nhập; từ chối thì xoá như rút đồng
  ý; 30 ngày sau lần thu không xác nhận thì tự xoá. Ưu tiên: chưa xác nhận thì không dùng để nhận giọng.
- **B.** Mọi giọng mẫu lưu tối đa 6 tháng kể từ lúc thu rồi tự xoá. Báo trong ứng dụng khoảng 14 ngày trước để người đó thu
  lại, và báo khi đã xoá.

## Căn cứ pháp lý

- **Luật Bảo vệ dữ liệu cá nhân 91/2025/QH15** (hiệu lực 01/01/2026): giọng dùng để nhận người là dữ liệu sinh trắc học, thuộc
  dữ liệu cá nhân nhạy cảm (Điều 31 khoản 2). Đồng ý phải là của chính chủ thể dữ liệu, tự nguyện, rõ ràng; im lặng hay không
  phản hồi không phải đồng ý (Điều 9, khoản 4 điểm d). Dữ liệu chỉ được lưu trong thời gian cần cho mục đích đã nêu, hết mục
  đích thì xoá.
- **Nghị định 356/2025/NĐ-CP**: dữ liệu sinh trắc học thuộc danh mục dữ liệu nhạy cảm (Điều 4 khoản 1 điểm đ); không được đặt
  sẵn đồng ý (Điều 6 khoản 3); chủ thể phải được báo đây là dữ liệu nhạy cảm (Điều 6 khoản 4).

Đồng ý do người thu ghi thay không chứng minh được bằng thao tác của chính chủ. Vì vậy hệ thống coi nó là **chưa có đồng ý để
xử lý**: giữ mẫu (để chính chủ nghe lại và quyết định) nhưng không dùng mẫu để nhận người, và giữ có thời hạn.

## Quyết định

1. **Đồng ý thu hộ chờ chính chủ.** Dòng `voice_consents` do người thu tạo (ADR-0104) có `GrantedById` là người thu và
   `ConfirmedAt` rỗng. Đó là đồng ý **chờ xác nhận** (`VoiceIdRules.AwaitsConfirmation`). Trong lúc chờ:
   - **Không dùng để nhận giọng.** Máy so giọng bỏ qua mọi mẫu dưới đồng ý đó (`VoiceIdRules.UsableForMatching`): không gợi ý,
     không tự điền tên. Đây là lựa chọn ưu tiên của PO; cái giá là trong tối đa 30 ngày đầu, tên người đó không được gợi ý.
   - Người thu vẫn thu thêm được (tối đa 5 mẫu); chính chủ chưa tự ghi mẫu được (`409 MSG308`) cho tới khi xác nhận.
2. **Hỏi chính chủ.** `GET /api/me/voice/confirmation` trả câu hỏi: ai đã thu, bao nhiêu mẫu, hạn xác nhận, và thông báo
   Voice ID hiện hành. FE hỏi ngay sau khi đăng nhập (một hộp thoại, mỗi lần đăng nhập một lần; "Để sau" thì câu hỏi ở lại
   trang *Giọng nói của tôi*).
   - **Xác nhận** `POST /api/me/voice/confirmation` `{ noticeVersion }`: đặt `ConfirmedAt`, đưa đồng ý lên thông báo hiện hành,
     nhật ký `voice.consent_confirmed`; `200 MSG489`. Từ đó mẫu được dùng như mọi đồng ý khác. Bấm "Đồng ý điều khoản" trên
     trang (`POST /api/me/voice/consent`) cũng là xác nhận.
   - **Từ chối** `DELETE /api/me/voice/confirmation`: kết thúc đồng ý **đúng đường rút đồng ý** (ADR-0027, ADR-0049): một
     giao dịch, dưới khoá `FOR UPDATE` trên dòng đồng ý, xoá mọi giọng mẫu, gợi ý và tên máy tự điền; nhật ký
     `voice.consent_withdrawn` với `reason: "refused"`; `200 MSG490`.
   - Không có gì chờ xác nhận (đã xác nhận, đồng ý tự cho, đã hết hạn, hay chưa có đồng ý): `409 MSG491`. Mọi route trên chỉ
     tác động lên chính người gọi; không route nào nhận id người khác.
3. **Quá 30 ngày thì xoá.** Hạn xác nhận là `GrantedAt` + 30 ngày (`VoiceId:ProxyConfirmationDays`). Quá hạn, việc định kỳ
   kết thúc đồng ý như từ chối, với `reason: "unconfirmed"`, người làm trong nhật ký rỗng (hệ thống), và báo người đó
   `VoiceConsentLapsed`. Từ đúng hạn, câu hỏi không còn hiện nữa.
4. **Sau khi từ chối hoặc quá hạn, người thu không đồng ý thay được nữa.** Dòng đồng ý đã kết thúc là "đã từng có đồng ý", nên
   lần thu hộ sau trả `409 MSG475` như ADR-0104 điểm 2: người đó phải tự bật Voice ID.
5. **Mọi giọng mẫu lưu tối đa 6 tháng.** Mỗi mẫu (tự thu hay thu hộ, đồng ý thông báo nào cũng vậy) bị xoá khi đủ 6 tháng kể
   từ `CreatedAt` (`VoiceId:SampleRetentionMonths`). Xoá mẫu, không đụng dòng đồng ý: Voice ID vẫn bật, người đó chỉ cần thu
   lại. Mỗi mẫu bị xoá có một dòng nhật ký `voice.sample_deleted` với `reason: "expired"`; người đó nhận `VoiceSampleExpired`.
6. **Báo trước 14 ngày, một lần.** Khi mẫu còn 14 ngày (`VoiceId:ExpiryWarningDays`), người đó nhận `VoiceSampleExpiring`
   (mời thu lại). Cột `voice_samples.expiry_warned_at` đánh dấu mẫu đã được báo, nên mỗi mẫu chỉ báo một lần dù việc định kỳ
   chạy bao nhiêu lần. Trang *Giọng nói của tôi* và màn thu hộ hiện chip "Còn N ngày" ở mỗi mẫu, ngày xoá trong tooltip.
7. **Chỉ báo trong ứng dụng.** Hệ thống chưa gửi email cho thông báo Voice ID nào, nên ba thông báo mới cũng chỉ ở chuông.
8. **Việc định kỳ.** `VoiceIdRetentionWorker` (Web) gọi `IVoiceIdRetentionService.RunAsync` (Application) mỗi
   `VoiceId:RetentionIntervalMinutes` phút (mặc định 60). Mỗi người một giao dịch, khoá lại dòng đồng ý và kiểm tra lại điều
   kiện trước khi xoá, nên một lần xác nhận hay rút đồng ý chạy đồng thời không bị ghi đè; lỗi ở một người không chặn người
   khác.
9. **Thông báo Voice ID lên 1.6** (ADR-0048: đổi câu chữ là đổi phiên bản). Thêm mục "Lưu bao lâu": mỗi giọng mẫu tối đa 6
   tháng rồi tự xoá, có báo trước; đồng ý do người thu hộ ghi thay phải được tự xác nhận trong 30 ngày, chưa xác nhận thì
   chưa dùng, quá hạn hoặc từ chối thì xoá. Người đang đồng ý bản cũ thấy lời mời đồng ý điều khoản mới; thời hạn lưu áp
   dụng cho mọi mẫu bất kể bản thông báo, vì đó là nghĩa vụ của bên kiểm soát dữ liệu, không phải quyền người dùng chọn.

## Dữ liệu

Migration `VoiceIdProvisionalConsentAndRetention`, chỉ thêm:

- `voice_consents.granted_by_id` (uuid, rỗng được, FK `users` `Restrict`, có chỉ mục): người thu đã ghi nhận đồng ý thay.
- `voice_consents.confirmed_at` (timestamptz, rỗng được): lúc chính chủ xác nhận.
- `voice_samples.expiry_warned_at` (timestamptz, rỗng được): lúc đã báo sắp hết hạn.

Vector giọng vẫn chỉ nằm mã hoá trong `voice_samples`. Không cập nhật dữ liệu cũ: đồng ý thu hộ tạo theo ADR-0104 trước
migration này có `granted_by_id` rỗng nên được coi như đồng ý tự cho (dữ liệu thử nghiệm, không backfill).

## Hệ quả

- Ba mã mới: `MSG489` (đã xác nhận), `MSG490` (đã từ chối và xoá), `MSG491` (không có gì chờ xác nhận). `MSG308` nay cũng là
  câu trả lời khi chính chủ tự ghi mẫu lúc đồng ý còn chờ xác nhận.
- Ba loại thông báo mới: `VoiceSampleExpiring`, `VoiceSampleExpired`, `VoiceConsentLapsed`, đều mở *Giọng nói của tôi*.
- Một hành động nhật ký mới: `voice.consent_confirmed`. `voice.consent_withdrawn` thêm `reason` `refused` và `unconfirmed`;
  `voice.sample_deleted` thêm `reason: "expired"` (người làm rỗng).
- Cấu hình `VoiceId:SampleRetentionMonths` (6), `ExpiryWarningDays` (14), `ProxyConfirmationDays` (30),
  `RetentionIntervalMinutes` (60), kiểm tra lúc khởi động.
- Đặc tả UC Voice ID, UC thu giọng mẫu hộ, BR liên quan và sequence diagram cần BA cập nhật ở BA Final Review.

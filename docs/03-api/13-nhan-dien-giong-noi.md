# 13 · Nhận diện người nói — Voice ID (SCRUM-35)

Bản gỡ băng (SCRUM-31) chia lời nói theo *Người nói 1, 2, 3…*: đó là **tách người nói**
(*diarization*), chỉ biết hai đoạn là cùng hay khác giọng, không biết là ai. Voice ID trả lời câu
"ai": mỗi người **tự nguyện** đăng ký giọng mẫu; sau khi gỡ băng, hệ thống so từng giọng trong bản ghi
với giọng mẫu của **những người có trong cuộc họp và đã đồng ý**, rồi **gợi ý** tên. Giọng nào được gợi ý thì
máy tự điền luôn tên đó (từ 22/11/2026), nhưng chỉ với người đã đồng ý thông báo 1.2 trở lên
([ADR-0045](../05-decisions/0045-may-tu-gan-ten-khi-giong-khop-ro.md),
[ADR-0048](../05-decisions/0048-thong-bao-voice-id-1-2-may-tu-dien-ten.md)); Thư ký luôn sửa được tên.
Quyết định thiết kế: [ADR-0027](../05-decisions/0027-voice-id-co-dong-y.md).

Mỗi người có **hai bộ giọng mẫu** ([ADR-0060](../05-decisions/0060-thu-ky-thu-voice-id-ho.md)): bộ **tự thu** trên máy
của mình, và bộ **thu hộ** do người có quyền "Thu giọng mẫu hộ" thu, thường bằng micro phòng họp (ADR-0071, ADR-0075). Cả hai nằm dưới **một lần đồng ý** Voice ID; rút lại thì xoá cả
hai ([ADR-0060](../05-decisions/0060-thu-ky-thu-voice-id-ho.md)). Máy so giọng với cả hai bộ.

## Dữ liệu sinh trắc học — nghĩa vụ và cách giữ

Giọng nói dùng để nhận ra một người là **dữ liệu sinh trắc học** (Luật Bảo vệ dữ liệu cá nhân
91/2025/QH15, Điều 31 khoản 2), thuộc danh mục **dữ liệu cá nhân nhạy cảm** (Nghị định 356/2025/NĐ-CP,
Điều 4 khoản 1 điểm đ). Vì vậy:

- Phải có sự đồng ý riêng. Im lặng hay không phản hồi không phải là đồng ý (Luật, Điều 9 khoản 4
  điểm d), và không được đặt sẵn đồng ý (Nghị định, Điều 6 khoản 3).
- Trước khi đồng ý, người dùng phải biết loại dữ liệu và mục đích, bên kiểm soát dữ liệu là ai,
  các quyền của mình (Luật, Điều 9 khoản 2), và biết đây là dữ liệu nhạy cảm (Nghị định, Điều 6
  khoản 4).
- Đơn vị triển khai phải lập hồ sơ đánh giá tác động xử lý dữ liệu cá nhân trong 60 ngày (Luật,
  Điều 21). Miễn trừ cho doanh nghiệp nhỏ không áp dụng khi xử lý dữ liệu nhạy cảm (Điều 38
  khoản 2). Bảng dưới là những gì hồ sơ đó cần lấy từ hệ thống.

| Nghĩa vụ | Cách hệ thống giữ |
|---|---|
| Đồng ý riêng, rõ ràng, của chính người đó | `voice_consents`: một lần đồng ý riêng, không gộp với đồng ý ghi âm; lưu phiên bản thông báo (`noticeVersion`) và mục đích người đó đã đọc. Một dòng đồng ý cho cả hai bộ mẫu (ADR-0060). Không route `/api/me/voice` nào nhận id người khác. Mẫu thu hộ cần đồng ý theo thông báo 1.4 trở lên (ADR-0071, ADR-0073); người chưa từng có đồng ý thì xác nhận của người thu ghi nhận đồng ý (người đó nói với người thu) thay họ, có tên người xác nhận trong nhật ký, chủ mẫu được báo và rút được; ai đã từng có đồng ý thì tự quyết lại, không ai đồng ý thay được ([ADR-0104](../05-decisions/0104-nguoi-thu-ho-dong-y-dieu-khoan-thay.md)). Đồng ý ghi thay đó **dùng ngay** để nhận giọng nhưng chờ chính chủ tự xác nhận khi đăng nhập; từ chối là xoá như rút đồng ý, quá 30 ngày không xác nhận thì tự xoá ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md), [ADR-0110](../05-decisions/0110-voice-id-thu-ho-dung-ngay.md)). Mỗi lần thu hộ, người thu phải xác nhận đã hỏi và người đó đồng ý cho lần thu này (`personAgreed`, thiếu là `400 MSG483`); nhật ký giữ xác nhận đó, thông báo cho chủ mẫu nói rõ và chỉ cách xoá (ADR-0073) |
| Nêu mục đích | `Purpose`: *Gợi ý tên người phát biểu trong bản gỡ băng của các cuộc họp tôi tham dự, để Thư ký lập biên bản.* |
| Thông báo đủ trước khi đồng ý | Màn "Giọng nói của tôi" nêu mục đích, thứ được lưu, phạm vi dùng, quyền của người dùng, **bên kiểm soát dữ liệu** (`controller`, lấy từ cấu hình `VoiceId:Controller`; mỗi đơn vị triển khai đặt tên pháp nhân của mình), và ghi rõ đây là dữ liệu cá nhân nhạy cảm. Ô đồng ý không đánh dấu sẵn |
| Thu thập tối thiểu | Lưu vector đặc trưng giọng (512 số) và, từ thông báo 1.1, **bản ghi giọng mẫu** để chính người đó nghe lại và giữ mẫu rõ ([ADR-0042](../05-decisions/0042-luu-ban-ghi-giong-mau-de-nghe-lai.md)). Mẫu ghi dưới đồng ý 1.0 không lưu bản ghi. Vector của các giọng trong bản ghi họp chỉ dùng để so một lần rồi bỏ, không lưu |
| Bảo mật (Luật, Điều 31 khoản 4) | Vector mã hoá AES-256-GCM; dữ liệu kèm (AAD) gắn với người, id mẫu và mô hình — chép sang người khác là không giải mã được. Bản ghi mẫu mã hoá cùng khoá, AAD gắn với người và id mẫu. Chỉ backend giải mã; không endpoint nào trả vector ra ngoài, và bản ghi mẫu chỉ trả cho chính chủ. Mọi lần đọc ghi đều có nhật ký kiểm toán |
| Rút đồng ý, xoá | `DELETE /api/me/voice/consent`: trong một transaction, xoá **mọi** giọng mẫu, **mọi gợi ý** trỏ tới người đó và **tên máy tự gán** là người đó (ADR-0045); tên Thư ký đã gán giữ nguyên (đó là quyết định của người, không phải dữ liệu sinh trắc). Bản gỡ băng đang chạy dở không ghi lại được gợi ý cho người vừa rút: máy so giọng dưới khoá chia sẻ trên dòng đồng ý, việc rút đồng ý phải chờ nó ghi xong rồi mới xoá ([ADR-0049](../05-decisions/0049-vo-hieu-hoa-tai-khoan-ket-thuc-voice-id.md)) |
| Người bị vô hiệu hoá tài khoản | Không đăng nhập được nên không tự rút được. Vô hiệu hoá (`PUT /api/users/{id}/status`, `isActive: false`) **kết thúc Voice ID như khi rút đồng ý**, trong cùng transaction: xoá giọng mẫu, gợi ý và tên máy tự gán, đóng dòng đồng ý; người làm trong nhật ký là quản trị viên. Kích hoạt lại không khôi phục gì: người đó phải đồng ý và ghi giọng mẫu lại ([ADR-0049](../05-decisions/0049-vo-hieu-hoa-tai-khoan-ket-thuc-voice-id.md)). Máy cũng không so giọng với tài khoản đã vô hiệu hoá |
| Lưu không quá mục đích cần ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)) | Mỗi giọng mẫu, tự thu hay thu hộ, lưu tối đa 6 tháng kể từ lúc thu (`VoiceId:SampleRetentionMonths`) rồi bị việc định kỳ `VoiceIdRetentionWorker` xoá; người đó được báo trong ứng dụng 14 ngày trước (`VoiceSampleExpiring`, một lần mỗi mẫu) và khi đã xoá (`VoiceSampleExpired`). Đồng ý vẫn giữ, chỉ cần thu lại. Hệ thống không gửi email cho thông báo Voice ID |
| Giới hạn phạm vi dùng | Chỉ so với người có trong danh sách thành phần hiện tại của **chính cuộc họp đó**; người ngoài cuộc họp có giọng giống đến đâu cũng không được gợi ý |
| Người khác chạm vào giọng mẫu (ADR-0071, [ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md)) | Chỉ người có quyền `VoiceCollector` ("Thu giọng mẫu hộ") do quản trị viên cấp, mặc định chỉ Quản trị viên; đọc lại trong cơ sở dữ liệu mỗi lần gọi. Thư ký cuộc họp không còn thu hộ (trước ADR-0075 Thư ký thu được trong cuộc họp của mình). Người có quyền thấy, nghe, xoá mọi mẫu thu hộ của một người đã đồng ý 1.4 trở lên; mỗi lần thu phải xác nhận người đó đồng ý cho lần thu ấy (ADR-0073); mỗi lần nghe ghi `voice.sample_played`; mỗi lần thu, chủ mẫu nhận thông báo `VoiceSampleCollected`. Chủ mẫu thấy mọi mẫu thu hộ kèm người thu (và cuộc họp với mẫu thu trước ADR-0075), nghe lại và xoá được |
| Bằng chứng | Nhật ký kiểm toán: `voice.consent_granted`, `voice.consent_renewed` (đồng ý thông báo mới, kèm hai phiên bản), `voice.consent_withdrawn` (kèm `reason`: `withdrawn` khi chính người đó rút, `accountDeactivated` khi quản trị viên vô hiệu hoá tài khoản, `refused` khi chính chủ từ chối đồng ý thu hộ, `unconfirmed` khi đồng ý thu hộ quá hạn xác nhận — người làm rỗng; số mẫu đã xoá, số gợi ý đã bỏ), `voice.consent_confirmed` (chính chủ xác nhận đồng ý thu hộ, kèm `grantedById`), `voice.sample_added`, `voice.sample_deleted` (mẫu hết hạn: `reason: "expired"`, người làm rỗng, một dòng mỗi mẫu), `voice.sample_played` (Thư ký nghe mẫu thu hộ), `transcript.speaker_assigned` (kèm gợi ý của máy và Thư ký có chấp nhận không). Dòng `voice.sample_added` / `voice.sample_deleted` của mẫu thu hộ có `scope: "proxy"` trong `details`; `voice.sample_added` của mẫu thu hộ có thêm `personAgreed: true` (ADR-0073) và `consentedFor`; `voice.consent_granted` do người thu ghi nhận thay có `actorId` là người thu, `details.onBehalf: true` và `userId` người được thu (ADR-0104) |

## Voice ID của chính mình (`/api/me/voice`)

### `GET /api/me/voice`

```json
{
  "consent": { "grantedAt": "…", "noticeVersion": "1.7", "purpose": "Nhận ra người phát biểu …",
               "awaitsConfirmation": false, "confirmBy": null },
  "samples": [ { "id": "…", "createdAt": "…", "speechMs": 7200, "playable": true, "expiresAt": "…" } ],
  "maxSamples": 5, "noticeVersion": "1.7", "purpose": "Nhận ra người phát biểu …",
  "retentionMonths": 6, "confirmationDays": 30,
  "controller": "Nhóm đồ án SEP490-G116, đơn vị vận hành bản thử nghiệm TrustCabinet",
  "proxy": {
    "allowed": true,
    "samples": [ { "id": "…", "createdAt": "…", "speechMs": 9100, "playable": true,
                   "meetingId": "…", "meetingTitle": "Họp giao ban tháng 11", "collectedByName": "Lê Thư Ký",
                   "expiresAt": "…" } ],
    "maxSamples": 5
  }
}
```

`samples` ở gốc chỉ là mẫu tự thu; `proxy.samples` là mẫu thu hộ (`meetingId`, `meetingTitle` là `null` với mẫu thu ngoài cuộc họp, ADR-0071), bộ tự thu tối đa 5 mẫu và bộ thu hộ tối đa 5 mẫu mỗi người, tính riêng hai bộ. `proxy.allowed`:
đồng ý hiện có là theo thông báo 1.4 trở lên, nên người khác thu hộ được (ADR-0073; trước đó 1.3).

`consent` là `null` khi chưa đồng ý hoặc đã rút. `noticeVersion`, `purpose` và `controller` ở gốc là
thông báo hiện hành mà FE hiện cho người dùng đọc trước khi đồng ý. `consent.noticeVersion` cũ hơn
thông báo hiện hành thì FE mời đồng ý điều khoản mới. `playable`: bản ghi mẫu được lưu, chủ mẫu nghe lại được.
`expiresAt`: lúc mẫu bị xoá, `createdAt` + `retentionMonths` tháng ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)). `retentionMonths` và `confirmationDays`
là hai thời hạn trong thông báo hiện hành. `consent.awaitsConfirmation`: đồng ý do người thu hộ ghi thay, chính chủ chưa xác
nhận; mẫu vẫn được dùng để nhận giọng ([ADR-0110](../05-decisions/0110-voice-id-thu-ho-dung-ngay.md)), và `consent.confirmBy` là hạn xác nhận (quá hạn thì mọi mẫu, gợi ý và tên máy đã điền bị xoá).

### `POST /api/me/voice/consent` — `{ "noticeVersion": "1.7" }`

Phải gửi đúng phiên bản thông báo đang hiện (khác → `400 MSG313`, `errors.noticeVersion`), để đồng ý
luôn gắn với câu chữ người đó đã đọc. Đã đồng ý rồi thì không tạo thêm. Đang đồng ý theo thông báo cũ
thì **gia hạn ngay dòng đó** lên phiên bản mới: giọng mẫu giữ nguyên, nhật ký ghi `voice.consent_renewed`.
Đồng ý đang chờ xác nhận ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)) thì lần đồng ý này là xác nhận luôn. `200 MSG305`, `data` là hồ sơ như `GET`.

### `GET /api/me/voice/confirmation` — [ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md)

Câu hỏi xác nhận đồng ý thu hộ của chính người gọi; FE hỏi một lần sau mỗi lần đăng nhập.

```json
{
  "pending": true, "grantedAt": "…", "confirmBy": "…", "sampleCount": 2, "collectedBy": ["Quản Trị Viên"],
  "noticeVersion": "1.7", "purpose": "…", "controller": "…", "retentionMonths": 6, "confirmationDays": 30
}
```

`pending` là `false` (và `grantedAt`, `confirmBy` rỗng, `sampleCount` 0) khi không có đồng ý nào chờ: chưa có đồng ý, đồng ý tự
cho, đã xác nhận, hoặc đã quá `confirmBy`. Chưa đăng nhập `401`.

### `POST /api/me/voice/confirmation` — `{ "noticeVersion": "1.7" }`

Xác nhận đồng ý thu hộ: đặt `confirmedAt`, đưa đồng ý lên thông báo hiện hành, nhật ký `voice.consent_confirmed`. `200 MSG489`,
`data` là hồ sơ như `GET /api/me/voice`. Sai phiên bản thông báo `400 MSG313`; không có gì chờ xác nhận `409 MSG491`.

### `DELETE /api/me/voice/confirmation`

Từ chối đồng ý thu hộ: đúng đường rút đồng ý, xoá mọi mẫu, gợi ý và tên máy tự điền; nhật ký `voice.consent_withdrawn` với
`reason: "refused"`. `200 MSG490`, `data` là hồ sơ. Không có gì chờ xác nhận `409 MSG491`. Sau đó người thu hộ không đồng ý thay
được nữa (`409 MSG475`).

### `DELETE /api/me/voice/consent`

`200 MSG306`. Xoá mọi mẫu của **cả hai bộ** (tự thu và thu hộ), mọi gợi ý và tên máy tự điền trỏ
tới người này. Đồng ý lại sau đó tạo **dòng đồng ý mới**; dòng đã rút giữ nguyên làm bằng chứng.

### `POST /api/me/voice/samples` — `multipart/form-data`, trường `file`

Tệp ≤ 10 MB, tối đa 60 giây. FE ghi bằng micro khi người dùng đọc một đoạn văn mẫu. Worker kiểm tra
chất lượng trước khi tính vector:

| `reason` (`422 MSG309`) | Điều kiện |
|---|---|
| `too_short` | Ít hơn 6 giây có tiếng nói (sau khi cắt khoảng lặng) |
| `too_quiet` | Âm lượng phần có tiếng nói dưới −40 dBFS |
| `clipped` | Hơn 1% mẫu bị bão hoà (rè) |
| `multiple_speakers` | Các đoạn ~2 giây trong mẫu không giống nhau đủ — nghe như hơn một người |
| `too_long` | Quá 60 giây hoặc quá 10 MB |

`201 MSG307`, `data`: `{ id, createdAt, speechMs, playable }`. Dưới đồng ý 1.1 trở lên, tệp gửi lên được lưu
mã hoá để chủ mẫu nghe lại (`playable: true`); dưới 1.0 thì không. Tối đa 5 mẫu (`409 MSG310`); chưa đồng ý
`409 MSG308` (cả khi đồng ý do người thu hộ ghi thay còn chờ xác nhận, ADR-0107); worker không chạy `503 MSG312`.

### `GET /api/me/voice/samples/{sampleId}/audio`

Bản ghi mẫu, giải mã cho chính chủ nghe lại ([ADR-0042](../05-decisions/0042-luu-ban-ghi-giong-mau-de-nghe-lai.md)):
`200` với đúng loại tệp đã gửi, `Cache-Control: no-store`, hỗ trợ `Range`. Mẫu của người khác, mẫu
không lưu bản ghi (đồng ý 1.0) hay không tồn tại: cùng một `404`. FE tải bằng phiên đăng nhập rồi phát
từ bộ nhớ, không ghi ra đĩa.

### `DELETE /api/me/voice/samples/{sampleId}`

`200 MSG311`, bản ghi mẫu bị xoá cùng. Xoá được cả mẫu người khác thu hộ cho mình. Mẫu của người khác: `404`.
`GET …/audio` cũng nghe được cả mẫu thu hộ của mình.

## Thư ký thu giọng mẫu hộ — ADR-0060 (đã bỏ)

Từ [ADR-0075](../05-decisions/0075-bo-vai-tro-he-thong-chu-toa-thu-ky.md) Thư ký cuộc họp không còn thu giọng mẫu hộ: bốn route `/api/meetings/{meetingId}/voice-collection…`
đã bỏ (trả `404` như mọi URL lạ), mã `MSG477` ngừng dùng, giới hạn 5 mẫu mỗi người thu cũng bỏ. Mẫu Thư ký đã thu trước đó
vẫn thuộc người được thu, hiện ở mục dưới kèm `meetingId`, `meetingTitle`.

## Thu giọng mẫu hộ — ADR-0071, ADR-0075

Người có quyền **`VoiceCollector`** thu, nghe lại, xoá giọng mẫu thu hộ của **một người** bất kỳ lúc nào, không cần cuộc họp
([ADR-0071](../05-decisions/0071-thu-giong-mau-ho-bat-ky-luc-nao.md)). FE mở từ nút micro ở dòng người đó trên màn
*Quản trị → Người dùng*. Mọi route dưới đây:

- Chưa đăng nhập `401`. Không có quyền `VoiceCollector` (đọc lại trong cơ sở dữ liệu mỗi lần gọi): `403`.
- `userId` không tồn tại hoặc tài khoản đã vô hiệu hoá: `404`.
- Người đã đồng ý Voice ID theo thông báo **1.4 trở lên** (1.5 chỉ bỏ Thư ký khỏi 1.4, 1.6 chỉ thêm thời hạn lưu và 1.7 chỉ nói rõ đồng ý thu hộ dùng ngay, nên đồng ý 1.4
  vẫn đủ): thu như trước. Người **chưa từng có đồng ý nào** (ví dụ tài khoản mới chưa đăng nhập): xác nhận `personAgreed=true`
  của người thu ghi nhận đồng ý thông báo hiện hành thay họ, tạo dòng đồng ý mới (`grantedById` là người thu) cùng giao dịch với mẫu
  ([ADR-0104](../05-decisions/0104-nguoi-thu-ho-dong-y-dieu-khoan-thay.md)). Đồng ý đó chờ chính chủ xác nhận trong 30 ngày, trong lúc chờ mẫu vẫn
  được dùng để nhận giọng ([ADR-0107](../05-decisions/0107-voice-id-thu-ho-cho-xac-nhan-va-thoi-han-luu.md), [ADR-0110](../05-decisions/0110-voice-id-thu-ho-dung-ngay.md)). Người **đã từng có** đồng ý mà nay không dùng được
  (theo thông báo trước 1.4, đã rút, hoặc kết thúc khi bị vô hiệu hoá tài khoản) thì không ai đồng ý thay được: `409 MSG475`.
- Mỗi lần thu phải gửi kèm `personAgreed=true` (người thu đã hỏi và người đó đồng ý cho lần thu này): thiếu là `400 MSG483`.

Tối đa 5 mẫu thu hộ cho một người (ai thu cũng tính; từ 23/11/2026, trước là 50). Mẫu mã hoá gắn với người được thu, nằm dưới đồng ý Voice ID của họ;
bản ghi mẫu luôn được lưu (mã hoá) để người thu nghe lại kiểm tra. Mỗi lần thu, chủ mẫu nhận thông báo `VoiceSampleCollected`.
Thu và xoá ghi nhật ký với `scope: "proxy"`, `meetingId: null`.

### `GET /api/users/{userId}/voice-collection`

```json
{
  "userId": "…", "fullName": "Nguyễn Văn A", "consented": true, "canCollect": true,
  "maxSamples": 5, "awaitsConfirmation": false, "retentionMonths": 6, "confirmationDays": 30,
  "purpose": "Nhận ra người phát biểu …", "controller": "Nhóm đồ án SEP490-G116, …",
  "samples": [ { "id": "…", "createdAt": "…", "speechMs": 9100, "playable": true,
                 "meetingId": null, "meetingTitle": null, "collectedByName": "Lê Thư Ký", "expiresAt": "…" } ]
}
```

`consented`: đồng ý hiện có là theo thông báo 1.4 trở lên. `awaitsConfirmation`: đồng ý đó do người thu ghi thay và chính chủ chưa xác nhận (ADR-0107). `canCollect`: đã đồng ý, hoặc chưa từng có đồng ý nào (người thu
đồng ý thay được, ADR-0104), và chưa đủ 5 mẫu. `purpose`, `controller`: thông báo hiện hành, như ở `GET /api/me/voice`; FE
hiện cho người thu đọc cho người chưa đồng ý nghe trước khi tick. (`maxSamplesPerCollector`
đã bỏ cùng giới hạn 5 mẫu mỗi người thu, ADR-0075.) `samples`: **mọi** mẫu thu hộ của người đó, trong cuộc họp (`meetingId`, `meetingTitle` có giá trị) và
ngoài cuộc họp, ai thu cũng hiện. Không gồm mẫu người đó tự thu.

### `POST /api/users/{userId}/voice-collection/samples` — `multipart/form-data`, trường `file`, `personAgreed`

Kiểm tra tệp và chất lượng như `POST /api/me/voice/samples` (`415 MSG292`, `422 MSG309`, `503 MSG312`). `201 MSG473`,
`data` có dạng một phần tử của `samples` ở trên. Người được thu nhận thông báo `VoiceSampleCollected`; lần thu nào ghi nhận đồng ý
thay họ (hay đồng ý đó còn chờ xác nhận) thì thông báo nói thêm điều đó và hạn xác nhận hoặc từ chối ở *Giọng nói của tôi*. Đã từng có đồng ý mà nay không dùng được: `409 MSG475`. Thiếu `personAgreed=true`: `400 MSG483`. Đủ 5 mẫu: `409 MSG476`.

### `GET /api/users/{userId}/voice-collection/samples/{sampleId}/audio`

Bản ghi một mẫu thu hộ của người này, như `GET /api/me/voice/samples/{id}/audio`; mỗi lần nghe ghi `voice.sample_played`.
Mẫu người đó tự thu, hoặc mẫu của người khác: `404`.

### `DELETE /api/users/{userId}/voice-collection/samples/{sampleId}`

`200 MSG474`. Xoá được mọi mẫu thu hộ của người này; mẫu tự thu hoặc của người khác: `404`.

## Gợi ý và gán tên trong bản gỡ băng

`GET /api/recordings/{id}/transcript` (xem [12](12-ban-ghi-cuoc-hop.md)) trả thêm:

```json
"speakers": [
  { "label": "SPEAKER_00", "speechMs": 30000,
    "suggestedUserId": "…", "suggestedName": "Nguyễn Thư Ký", "suggestionScore": 0.83,
    "assignedUserId": null, "assignedName": null, "sameAsLabel": null },
  { "label": "SPEAKER_01", "speechMs": 7000,
    "suggestedUserId": "…", "suggestedName": "Nguyễn Thư Ký", "suggestionScore": 0.76,
    "assignedUserId": null, "assignedName": null, "sameAsLabel": "SPEAKER_00", "assignedGuestId": null,
    "autoAssigned": false }
],
"people": [ { "id": "…", "fullName": "…", "guest": false }, { "id": "…", "fullName": "Bà Lan", "guest": true } ]
```

`speechMs` là tổng độ dài các câu của giọng đó trong bản gỡ băng, không phải số worker đo: worker tính cả những đoạn âm
thanh của giọng đó mà không ra chữ, hoặc ra câu ngắn đã bị bỏ, nên một giọng có hai câu 6 giây từng hiện 40 giây.

`people` là thành phần hiện tại của cuộc họp và Khách được mời chưa bị thu hồi lời mời (`guest: true`, tên Khách tự
khai, chưa khai thì tên lúc mời; như AI-eCabinet), chỉ trả cho Thư ký (để chọn tên); người khác nhận mảng rỗng. Khách
không có giọng mẫu nên không bao giờ được gợi ý. **`suggestedUserId`, `suggestedName`, `suggestionScore` cũng chỉ trả cho Thư ký**: đó là phỏng đoán
của máy về danh tính sinh trắc học của một người, để Thư ký quyết định, không phải thông tin cho cả cuộc
họp; người khác nhận `null`. Tên hiển thị của một giọng: `assignedName` nếu Thư ký đã gán, nếu không thì
*Người nói N*.

**Cách gợi ý** (`SpeakerMatcher`): điểm của một người với một giọng là cosine cao nhất giữa vector giọng
và các giọng mẫu của người đó. Chỉ gợi ý khi điểm ≥ `VoiceId:SuggestThreshold` (0,6). Gợi ý là **chắc** khi còn hơn
người xếp sau ít nhất `VoiceId:SuggestMargin` (0,05). Kém hơn mức đó là **sát điểm**: từ 25/11/2026
([ADR-0087](../05-decisions/0087-sat-diem-van-goi-y-khong-tu-gan.md)) giọng vẫn được gợi ý người khớp nhất, nhưng máy
không tự gán tên; mỗi người chỉ được gợi ý sát điểm cho một giọng, không gợi ý sát điểm người đã được gợi ý chắc cho giọng
khác. Gợi ý chắc và sát điểm trả về giống nhau (`suggestedUserId`…); khác nhau ở `autoAssigned`.
Người xếp sau đã được gợi ý chắc hơn cho một giọng khác, mà giọng đó nghe không giống giọng đang xét (cosine
< `SameVoiceThreshold`), thì không tính là người xếp sau: một người không thể là hai giọng khác nhau. Ví dụ buổi thử
23/11/2026: giọng của Hải được 0,670 với Hải và 0,635 với Khánh. Mẫu của hai người cùng cắt từ một bản ghi mic phòng
nên nghe giống nhau. Khánh đã là giọng khác ở 0,735, nên Hải được gợi ý thay vì bị bỏ vì sát điểm.

> **21/11/2026** ([ADR-0074](../05-decisions/0074-nguong-tach-nguoi-noi-va-voice-id-sau-buoi-thu-21-11.md)): mọi ngưỡng
> Voice ID từng bị hạ xuống 0,5 để bớt "Người nói N"; buổi thử cùng ngày cho thấy một tên nhận tới 7 giọng máy, có giọng
> chỉ hơn người thứ hai 0,02. Nguyên nhân 40 giọng cho 4 người là ngưỡng gom nhóm của máy tách người nói, nay sửa ở worker
> (0,5 → 0,72). Các ngưỡng ở đây trở lại như đã đo (0,6 / 0,05 / 0,7 / 0,7 / 0,8), riêng tự gán hạ 0,75 → 0,7. Trên hai bản
> ghi mic phòng của buổi thử, người trong phòng khớp giọng mẫu 0,73–0,88; mọi giọng khác cao nhất 0,66.
>
> **22/11/2026** (ADR-0074, bổ sung): tự gán hạ tiếp 0,7 → **0,6**, bằng ngưỡng gợi ý. Bản ghi mic phòng của cuộc họp ngày
> 22/11 gợi ý đúng cả ba người ở 0,61–0,68, nhưng Thư ký vẫn phải chọn tay từng tên dù ô chọn đã hiện "Khớp giọng nhất".

Ngưỡng cũ 0,6 đo trên 24 cuộc họp giả lập bằng giọng thật (VIVOS, sạch và qua phòng họp, xem
`workers/speech/eval/`). Ở 0,5, 3% thời gian nói bị gợi ý sai người, có cả người chưa đăng ký bị gợi ý
tên. Ở 0,6, không gợi ý sai lần nào, và 97–98% lời của người đã đăng ký vẫn được gợi ý đúng tên.

**Một người bị tách làm hai** (như AI-eCabinet): máy tách người nói có thể chia một người thành hai nhãn, nên
một người được gợi ý cho nhiều giọng. Giọng thứ hai trở đi phải nghe giống giọng được gợi ý chắc nhất
(cosine giữa hai vector giọng ≥ `VoiceId:SameVoiceThreshold`, 0,7). Thiếu điều kiện này, người chưa đăng ký
có giọng gần một người đã đăng ký bị gợi ý tên (11% lời của họ trên bộ sạch); ở 0,7 không còn trường hợp nào,
còn lời của người đã đăng ký được gợi ý đúng tăng từ 97% lên 99% (đo lại 29/10/2026, `evaluate.py --rule`).
Từ [ADR-0093](../05-decisions/0093-giong-thu-hai-khong-giong-giong-dau-van-goi-y.md), giọng khớp rõ nhất với một người
đã được gợi ý cho giọng khác, đạt `SecondVoiceThreshold` so với giọng mẫu nhưng không giống giọng đầu, vẫn được gợi ý
người đó ở dạng **sát điểm** (máy không tự gán, như ADR-0087): Thư ký nghe rồi xác nhận. Buổi thử 29/11/2026, giọng thứ
hai của Lộc (0,709) trước đó không có gợi ý nào.
Giọng gợi ý kém chắc hơn có `sameAsLabel`: nhãn của giọng chắc hơn (giọng đã được Thư ký gán đúng người đó
thì nó đứng đầu, gán người khác thì bị loại khỏi nhóm). FE hiện "Cùng giọng với Người nói N" và cho gán cả
hai trong một lần. Hai giọng đều giữ gợi ý; máy không tự gộp, vì gộp sai là gán nhầm tên người.

Giọng thứ hai trở đi còn phải đạt `VoiceId:SecondVoiceThreshold` (0,7) so với giọng mẫu (ADR-0045). Hai người
ngồi chung một mic phòng có thể giống nhau như một người bị tách làm hai: trên server test ngày 31/10/2026, hai người
khác nhau giống nhau 0,745, một người bị tách làm hai giống nhau 0,777. Điểm so với giọng mẫu thì tách được: người lạ
0,645, người thật 0,771.

Giọng còn chưa có tên mà giống giọng đầu tiên của một người đã nhận ra từ `VoiceId:InheritVoiceThreshold` (0,8)
trở lên thì nhận luôn người đó, kèm điểm của giọng đầu, bất kể điểm so với giọng mẫu (ADR-0050). Đó là một người bị
máy tách ra: trên server test ngày 03/11/2026, Hải hát hai lượt, bản chạy lại cả băng tách giọng Hải thành bốn giọng
giống nhau 0,81–0,85, giọng hát lại khớp kém với giọng mẫu đọc, nên ba giọng phụ không được gợi ý ai. Hai người khác
nhau chưa từng giống nhau quá 0,745. Giọng đầu được máy tự gán thì các giọng nhận theo cũng được tự gán.
Chỉ nhận theo khi người đó cũng là người đứng đầu của chính giọng này theo giọng mẫu (ADR-0108): ở mic phòng hai người
khác nhau giống nhau tới 0,844 (16 bản ghi 20/11–03/12/2026), và ở buổi bảo vệ 03/12/2026 giọng một thầy chưa có tài
khoản giống giọng thầy Lâm 0,81 trong khi thầy Lâm không nằm trong ba người khớp nhất của nó.

**Máy tự gán** (ADR-0045, PO 01/11/2026): giọng có điểm ≥ `VoiceId:AutoAssignThreshold` (0,6 từ 22/11/2026, bằng
`SuggestThreshold`, nên **mọi giọng được gợi ý chắc** đều được tự gán; gợi ý sát điểm thì không, ADR-0087) được gán luôn tên người được gợi ý lúc chuyển chữ xong: `assignedUserId` có giá trị, `autoAssigned: true`. Nhật ký ghi
`transcript.speaker_assigned` không có người làm, kèm `automatic: true` và điểm. Thư ký đổi hoặc bỏ tên bằng `PUT`
như thường; sau đó `autoAssigned` là `false`. Người đó rút đồng ý Voice ID thì tên máy gán bị bỏ cùng gợi ý, còn tên
Thư ký gán thì giữ. Máy không gán Khách. Máy chỉ tự gán người có đồng ý từ thông báo 1.2 trở lên (ADR-0048):
người còn ở bản 1.1 hay 1.0 vẫn chỉ được gợi ý, cho tới khi đồng ý điều khoản mới.

Đo trên 12 cuộc họp VIVOS qua phòng họp (`evaluate.py --second-threshold 0 0.65 0.7 0.75 --auto`, 02/11/2026):

| Giọng thứ hai cần | Lời người đã đăng ký được gợi ý đúng | Gợi ý sai | Người lạ bị gợi ý |
|---|---|---|---|
| không có (cũ) | 99,1% | 0% | 0% |
| 0,7 | 98,4% | 0% | 0% |

| Điểm | Số giọng được gợi ý | Đúng người |
|---|---|---|
| 0,60–0,70 | 18 | 18 |
| 0,70–0,75 | 13 | 13 |
| ≥ 0,75 (máy tự gán) | 20 | 20 |

VIVOS không có lần gợi ý sai nào ở mọi khoảng điểm, nên ngưỡng tự gán lấy theo dữ liệu thật trên server test: người
lạ 0,645; người thật 0,737–0,938. 0,75 để cách người lạ một khoảng rộng. Ngày 21/11/2026 hạ còn 0,7 (ADR-0074): một trong
bốn người của phòng *test mic* chỉ khớp 0,73, giọng không phải người trong phòng cao nhất 0,66. Ở 0,7, hai giọng bị tách của cùng một người
hiện thành hai người nói; Thư ký gán cùng một tên là gộp lại.

Ngày 22/11/2026 hạ tiếp còn 0,6, bằng ngưỡng gợi ý (ADR-0074, bổ sung, PO yêu cầu): cuộc họp thật cùng ngày, bản ghi mic phòng gợi ý
đúng Lộc 0,61, Hải 0,68, Khánh 0,68 mà không ai được tự gán. Các luật an toàn vẫn giữ, vì chúng nằm ở bước gợi ý: hơn người
xếp sau 0,05; giọng thứ hai của cùng một người phải giống giọng đầu 0,7 và đạt 0,7 so với giọng mẫu; giọng nhận theo cần giống
giọng đầu 0,8; chỉ người đồng ý thông báo 1.2 trở lên; không bao giờ là Khách. Đánh đổi: giọng 0,6–0,7 (VIVOS 18/18 đúng người,
người lạ trên server cao nhất 0,66) giờ hiện sẵn tên thay vì chỉ gợi ý; Thư ký nhận ra tên máy gán qua chú thích "Máy tự gán…"
ở ô chọn và sửa như thường.

### `PUT /api/recordings/{recordingId}/speakers/{label}` — `{ "userId": "…" | null, "guestId": "…" | null }`

Thư ký gán tên thật (một lần áp dụng cho mọi đoạn của giọng đó): một người dùng (`userId`) hoặc một Khách của cuộc
họp (`guestId`), không cả hai; cả hai `null` là bỏ gán. Tên (và việc bỏ gán) đi theo giọng sang các lần chuyển chữ lại,
thắng tên máy tự gán ([ADR-0077](../05-decisions/0077-giu-phan-sua-tay-khi-go-bang-lai.md)). Người được gán phải là thành phần hiện tại của cuộc họp, Khách
phải có lời mời của cuộc họp này chưa bị thu hồi, gửi cả hai cũng vậy (`400 MSG317`). Response có `assignedGuestId`. Không phải Thư ký: `403 MSG295`. Nhãn
không có trong bản ghi: `404`. `200 MSG316` `{ code, message, speaker }`.

### `PUT /api/transcript-segments/{segmentId}/speaker` — `{ "userId": "…" }`, `{ "guestId": "…" }` hoặc `{ "label": "SPEAKER_NN" }`

Thư ký nói ai nói **riêng một câu**, khi máy tách giọng xếp nhầm câu đó vào giọng của người khác. Như "chỉ câu này" của
AI-eCabinet, câu được **chuyển sang một giọng khác** của bản ghi, các câu khác giữ nguyên giọng của mình:

- `userId` / `guestId`: câu chuyển sang giọng đã được gán tên người đó (giọng của chính câu nếu đã là người đó, không thì
  giọng có nhãn nhỏ nhất). Chưa có giọng nào mang tên người đó thì tạo một giọng mới với nhãn `SPEAKER_NN` nhỏ nhất chưa
  dùng, gán sẵn người đó (không có vector, không có gợi ý). Người đó vì thế có thẻ giọng, màu và thời lượng riêng; câu
  sau của cùng người vào lại giọng ấy, không thêm thẻ.
- `label`: câu chuyển về một giọng có sẵn của **bản ghi này** (ví dụ giọng câu bị lấy nhầm khỏi). Nhãn không thuộc bản
  ghi này (của bản ghi khác hay không có): `404`.
- Câu được đánh dấu là Thư ký chuyển (`SpeakerAssignedById`, `SpeakerAssignedAt`), để lần chuyển chữ lại chuyển câu khớp
  với nó thêm lần nữa ([ADR-0077](../05-decisions/0077-giu-phan-sua-tay-khi-go-bang-lai.md)).

Gửi đúng một trong ba trường; gửi nhiều hơn hoặc không gửi gì: `400 MSG317`. Cùng điều kiện với gán giọng: người dùng là
thành phần hiện tại, Khách có lời mời chưa thu hồi (`400 MSG317`); không phải Thư ký `403 MSG295`; câu không tồn tại hay
không đọc được `404`. `200 MSG407` `{ code, message, segment: { segmentId, speakerLabel, previousLabel, newVoice } }`.
Câu đã ở đúng giọng thì không ghi gì.

Độ dài của câu chuyển theo câu: `speechMs` của giọng câu rời đi trừ đi, của giọng câu đến cộng thêm (giọng mới bắt đầu
bằng độ dài câu đó). Không cộng lại từ các câu, vì máy tách giọng đo thời gian nói theo cách riêng: cộng lại có thể làm
một giọng vừa nhận thêm câu lại thành nói ít đi. Chuyển câu về chỗ cũ thì mỗi giọng lấy lại đúng thời gian cũ. Một giọng không còn câu nào không còn trong `speakers` (như AI-eCabinet, thẻ giọng lấy từ các câu) và
không bị đếm là giọng chưa gán tên; tên của nó vẫn giữ, nên chuyển một câu về người đó thì giọng hiện lại. Bản gỡ băng
tải về và dự thảo AI đọc tên theo giọng của từng câu. Mỗi lần chuyển ghi một dòng audit
`transcript.segment_speaker_assigned`. Chạy lại chuyển chữ thì các câu và giọng được viết lại từ đầu, các lần chuyển
câu mất theo.

## Cấu hình (`VoiceId:*`)

| Khoá | Mặc định | Ghi chú |
|---|---|---|
| `EncryptionKey` | rỗng | Base64 của 32 byte ngẫu nhiên. Rỗng (máy dev) thì dẫn xuất bằng HKDF từ `Authentication:SigningKey` với nhãn riêng. Server phải đặt khoá riêng. Đổi khoá thì giọng mẫu cũ không giải mã được — người dùng ghi lại |
| `SuggestThreshold` | `0.6` | Xem phần *Cách gợi ý* |
| `SuggestMargin` | `0.05` | Kém hơn người xếp sau dưới mức này thì chỉ gợi ý, không tự gán (ADR-0087) |
| `SameVoiceThreshold` | `0.7` | Giọng thứ hai được gợi ý cùng một người phải giống giọng đầu tới mức này, xem *Một người bị tách làm hai* |
| `SecondVoiceThreshold` | `0.7` | Điểm tối thiểu so với giọng mẫu của giọng thứ hai trở đi của cùng một người |
| `InheritVoiceThreshold` | `0.8` | Giọng chưa có tên giống giọng đầu của một người từ mức này thì nhận người đó (ADR-0050) |
| `AutoAssignThreshold` | `0.6` | Từ điểm này máy tự gán tên, xem *Máy tự gán*. Bằng `SuggestThreshold`: mọi giọng được gợi ý chắc đều được tự gán |
| `SampleRetentionMonths` | `6` | Mỗi giọng mẫu lưu tối đa chừng ấy tháng kể từ lúc thu (ADR-0107) |
| `ExpiryWarningDays` | `14` | Báo `VoiceSampleExpiring` trước khi xoá chừng ấy ngày, một lần mỗi mẫu |
| `ProxyConfirmationDays` | `30` | Hạn chính chủ xác nhận đồng ý do người thu hộ ghi thay |
| `RetentionIntervalMinutes` | `60` | Chu kỳ chạy `VoiceIdRetentionWorker` |

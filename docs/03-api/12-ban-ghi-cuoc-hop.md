# 12 · Bản ghi cuộc họp và gỡ băng (SCRUM-29, SCRUM-31, SCRUM-109)

**Cách ghi suy ra từ hình thức họp** ([ADR-0040](../05-decisions/0040-cach-ghi-am-theo-hinh-thuc-hop.md)):

| Hình thức (`mode`) | Mic | Ghi thế nào | Mục |
|---|---|---|---|
| `Online` | N mic, mỗi mic 1 người | Mỗi người tự ghi micro của mình trong phòng gọi, gửi từng câu | [Ghi âm theo micro từng người](#ghi-âm-theo-micro-từng-người-scrum-109) |
| `InPerson` | 1 mic phòng | Thư ký bật mic phòng trên trình duyệt (từng lượt, nối thành một bản ghi), hoặc tải tệp ghi bằng thiết bị khác | Bản ghi, ngay dưới; [Mic phòng](#mic-phòng-adr-0041) |
| `Hybrid` | 1 mic phòng + N mic | Cả hai | Cả hai |

Bản ghi phòng là đầu vào cho gỡ băng (SCRUM-31) và nhận diện người nói (SCRUM-35).

Bản ghi là **dữ liệu cá nhân** của mọi người phát biểu (Luật Bảo vệ dữ liệu cá nhân 91/2025/QH15,
hiệu lực 01/01/2026, và Nghị định 356/2025/NĐ-CP; trước đó là Nghị định 13/2023/NĐ-CP).

**Ghi âm cuộc họp không dựa vào sự đồng ý của từng người.** Luật không coi im lặng là đồng ý (Điều 9
khoản 4 điểm d), nên việc "không ai phản đối" không thay được chữ ký đồng ý của từng người. Căn cứ để
ghi âm là của đơn vị triển khai. Với cơ quan nhà nước, đó là phục vụ hoạt động của cơ quan (Điều 19
khoản 1 điểm c). Với tổ chức khác, đó là thoả thuận hoặc nội quy mà người lao động đã biết (Điều 19
khoản 1 điểm d, Điều 25 khoản 3). Dù căn cứ nào, người dự cũng phải được thông báo, chỉ được dùng
đúng mục đích, và phải xoá khi hết hạn (Điều 3 khoản 3, Điều 14). Hệ thống giữ ba nghĩa vụ đó bằng
dữ liệu, không chỉ bằng lời hứa trên tài liệu.

Nhận ra **ai** đang nói từ giọng (Voice ID) là chuyện khác: đó là dữ liệu sinh trắc học, cần sự đồng
ý riêng của từng người (xem [13 · Nhận diện giọng nói](13-nhan-dien-giong-noi.md)).

| Nghĩa vụ | Cột / cơ chế |
|---|---|
| Thông báo trước khi lưu | `consentConfirmed=true` bắt buộc: Thư ký xác nhận đã thông báo cho người dự và không ai phản đối. Thời điểm xác nhận lưu ở `ConsentObtainedAt`. Có người phản đối thì không ghi. Mic phòng hỏi trước lượt đầu của cuộc họp; lượt sau nối vào cùng bản ghi nên không hỏi lại |
| Nêu mục đích | `consentPurpose` (mặc định *Lập biên bản cuộc họp*) lưu cùng bản ghi |
| Thời hạn lưu trữ và xoá | `RetainUntil` = lúc lưu + `Recordings:RetentionDays` (mặc định 180 ngày); job `RecordingRetentionWorker` xoá tự động mỗi 15 phút; Thư ký xoá theo yêu cầu bất cứ lúc nào. Tệp âm thanh không còn dòng nào trỏ tới (xoá tệp lỗi, tải lên bị ngắt, server tắt giữa lúc nối/cắt/trộn) bị job `DataRetentionWorker` xoá sau `Retention:OrphanAudioGraceHours` giờ (mặc định 24), mỗi lần một dòng audit `recording.orphan_files_deleted` ([ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md)) |

Khi xoá, **tệp âm thanh và transcript** bị xoá; dòng `recordings` giữ lại với `Status = Deleted`
và `DeletedAt`, kèm một dòng nhật ký kiểm toán `recording.erased` (ai xoá, hay do hết hạn). Như vậy
biên bản vẫn nói được "đã có bản ghi và đã xoá ngày …", và yêu cầu xoá chứng minh được là đã làm.

## Quyền

| Ai | Xem danh sách, nghe | Lưu, xoá | Tải tệp gốc, xuất bản gỡ băng `.txt` |
|---|---|---|---|
| Thư ký hiện tại của cuộc họp | ✓ | ✓ | ✓ (trừ cuộc họp Mật: `403 MSG356`) |
| Chủ toạ hiện tại | ✓ | `403 MSG295` | ✓ (trừ cuộc họp Mật: `403 MSG356`) |
| Thành viên hiện tại | ✓ | `403 MSG295` | `403 MSG355` |
| Người tạo / người duyệt **không** có trong danh sách thành phần | `404` | `404` | `404` |
| Người ngoài cuộc họp | `404` | `404` | `404` |

Tải về và xuất chữ là đưa giọng nói, lời nói của người khác ra khỏi hệ thống, nên chỉ người điều hành biên
bản (Chủ toạ, Thư ký) làm được, như AI-eCabinet; cuộc họp Mật thì không ai tải được. Mỗi lần tải ghi nhật ký
kiểm toán (`recording.downloaded`, `transcript.exported`, `speech_clip.exported`), không ghi nội dung.

Người tạo và người duyệt đọc được cuộc họp nhưng không nghe được bản ghi: họ không có mặt trong
cuộc họp, mà bản ghi là giọng nói của người khác. Khách mời (Guest) không có quyền với bản ghi phòng và bản gỡ
băng (`403`); Khách chỉ gửi, đọc, nghe và xoá **câu của chính mình** ở micro riêng (SCRUM-129, xem dưới).

Chỉ lưu khi cuộc họp `InProgress` hoặc `Ended` (`409 MSG294`), và có phòng họp: cuộc họp `Online` không có
bản ghi phòng (`409 MSG358`), lời của nó đã nằm trên mic từng người. Xoá được ở mọi trạng thái.

## Endpoint

### `GET /api/meetings/{meetingId}/recordings`

```json
{
  "meetingId": "…",
  "canUpload": true,
  "canRecord": true,
  "maxUploadBytes": 314572800,
  "items": [
    {
      "id": "…", "fileName": "ghi-am-phong-29-10-2026-0900.wav", "contentType": "audio/wav",
      "byteSize": 1048576, "durationMs": 65000, "source": "BrowserCapture",
      "status": "Available", "createdAt": "…", "createdById": "…", "createdByName": "Nguyễn Văn A",
      "consentObtainedAt": "…", "consentPurpose": "Lập biên bản cuộc họp",
      "retainUntil": "…", "deletedAt": null, "canErase": true, "canClose": false,
      "takes": [
        { "offsetMs": 0, "durationMs": 40000, "startedAt": "2026-10-29T02:00:00Z" },
        { "offsetMs": 40000, "durationMs": 25000, "startedAt": "2026-10-29T02:10:00Z" }
      ]
    }
  ]
}
```

`status`: `Pending` | `Available` | `Deleted`. `Pending` là lượt mic phòng đang ghi: mọi người thấy, không ai nghe
được, không xoá được (`409 MSG364`). `source`: `Upload` | `BrowserCapture` (mic phòng). Mới nhất lên đầu.
`takes`: các lượt mic phòng trong bản ghi, `null` với tệp tải lên. `canRecord`: người gọi bật được mic phòng ngay lúc
này (Thư ký, cuộc họp `InProgress`, có phòng). `canClose`: Thư ký lưu hộ được lượt đang mở.
`maxUploadBytes`: tệp lớn nhất `POST …/recordings` nhận (`Recordings:MaxUploadMegabytes` tính ra byte). Trình duyệt kiểm
trước khi gửi và báo `MSG293` ngay: quá giới hạn thì server trả `413` khi tệp còn đang lên rồi cắt kết nối, nên trình
duyệt thường chỉ thấy lỗi mạng (QA round 1, REC_FT27). Kết nối đứt khi đang gửi tệp quá giới hạn cũng được báo là `MSG293`.
`durationMs = 0` nghĩa là chưa biết (trình duyệt không gửi); gỡ băng sẽ điền giá trị thật. Bản ghi mic phòng tính độ
dài từ số byte. Không trả đường dẫn lưu trữ.

### `POST /api/meetings/{meetingId}/recordings` — `multipart/form-data`

| Trường | Bắt buộc | Ghi chú |
|---|---|---|
| `file` | ✓ | Một tệp. `Content-Type` của phần tệp: `audio/mpeg`, `audio/mp4`, `audio/x-m4a`, `audio/aac`, `audio/wav`, `audio/webm`, `audio/ogg` (tham số codec như `;codecs=opus` được bỏ qua). Mấy byte đầu của tệp phải đúng định dạng đã khai, không thì `415 MSG292`: MP3 mở bằng `ID3` hoặc khung MPEG (`0xFF 0xEx`), AAC bằng ADTS, `ADIF`, `ID3` hoặc hộp `ftyp`, M4A bằng `ftyp` ở byte 4, WAV bằng `RIFF…WAVE`, WebM bằng `1A 45 DF A3`, Ogg bằng `OggS`. Tên tệp 1–300 ký tự, không có ký tự điều khiển hay ký tự ẩn (như tên tài liệu), không thì `400 MSG291` với `errors.file` |
| `consentConfirmed` | ✓ | Đúng chữ `true` — Thư ký xác nhận đã thông báo cho người dự và không ai phản đối |
| `consentPurpose` | | ≤ 1000 ký tự; bỏ trống thì dùng mục đích mặc định |
| `source` | | Chỉ `Upload` (mặc định). Mic phòng đi đường riêng bên dưới, `BrowserCapture` ở đây bị từ chối (`400 MSG291`) |
| `durationMs` | | Số nguyên từ 1 đến 86.400.000 (24 giờ), trình duyệt đo được; ngoài khoảng đó → `400 MSG291` với `errors.durationMs`. Trình duyệt không đo được thì không gửi |

Quyền và trạng thái cuộc họp được kiểm **trước** khi nhận byte đầu tiên. Trước khi mở hộp xác nhận đồng ý, FE từ chối
tệp rỗng, đuôi ngoài danh sách trên, tên quá 300 ký tự hoặc có ký tự ẩn (audit validation 22/12/2026). Tệp được ghi thẳng xuống
đĩa (không giữ cả form trong RAM), tên tệp trên đĩa là id mới, không dùng tên người dùng gửi. Bất cứ
lý do gì khiến bản ghi không được giữ (thiếu đồng ý, lỗi database…), tệp đã ghi bị xoá ngay.

`201 MSG290` `{ code, message, recordingId }`. Lỗi: `400 MSG291`, `415 MSG292`, `413 MSG293`,
`409 MSG294`, `409 MSG358`, `409 MSG478`, `403 MSG295`, `503 MSG298`. `canUpload` trong danh sách là `false` với cuộc
họp `Online` và `Hybrid`: họp kết hợp chỉ ghi phòng bằng mic phòng, để lời phòng họp có giờ thực và xếp chung một dòng
thời gian với câu của người trực tuyến (`409 MSG478`, [ADR-0061](../05-decisions/0061-hop-ket-hop-mot-dong-thoi-gian.md)).

## Mic phòng (ADR-0041)

Theo [ADR-0041](../05-decisions/0041-mic-phong-ghi-tung-luot.md), như AI-eCabinet. Bật mic là mở một **lượt**.
Trong khi ghi, trình duyệt gửi tiếng lên từng phần, và giữ phần chưa gửi trong IndexedDB. Tắt mic là lưu lượt: lượt
được nối vào bản ghi phòng của cuộc họp, rồi cả bản được chuyển chữ lại. Mỗi cuộc họp chỉ một lượt mở.

Lượt mới đến khi lần chuyển chữ của bản cũ còn đang chạy thì lần chạy đó **dừng ngay**, không chạy hết rồi mới bỏ kết
quả: `TranscriptionService` cứ 5 giây xem bản gỡ băng còn `Processing` không; thấy đã quay về `Pending` (lượt mới,
xoá lượt, bản ghi bị xoá, chạy lại) thì huỷ request tới worker, worker thấy bên gọi ngắt kết nối và dừng ở bước kế
tiếp, rồi bản mới nhất được lấy ngay. Trước đây (họp thử 21/11/2026) lần chạy cũ vẫn chiếm worker 7–10 phút.

### `POST /api/meetings/{meetingId}/recordings/takes` — `{ "consentConfirmed": true, "consentPurpose": "…" }`

Thư ký mở lượt khi cuộc họp `InProgress` và có phòng. `consentConfirmed` chỉ bắt buộc với lượt đầu của cuộc họp
(chưa có bản ghi phòng nào). Lượt sau mang mục đích và mốc đồng ý của bản ghi nó sẽ nối vào.

`201` `{ recordingId, partSize, maxBytes }`. Lỗi: `400 MSG291` (chưa xác nhận đồng ý), `403 MSG295`,
`409 MSG358` (họp trực tuyến), `409 MSG359` (không còn đang diễn ra), `409 MSG360` (đã có lượt mở), `503 MSG298`.

### `PUT /api/recordings/{recordingId}/parts/{n}[?final=true]` — `application/octet-stream`

Phần thứ `n` (từ 1), được ghi vào tệp tại vị trí `(n − 1) × partSize`. Gửi lại một phần chỉ ghi đè đúng chỗ đó.

- Mọi phần dài đúng `partSize`, trừ phần cuối (`final=true`).
- Phần 1 mở đầu bằng header WAV 16 kHz mono 16-bit. Kích thước trong header là `0xFFFFFFFF` (chưa biết); server ghi
  độ dài thật khi lưu.
- Chỉ người mở lượt gửi được phần; người khác nhận `404`.

`204`. Lỗi: `400 MSG361` (sai thứ tự, sai kích thước, sai header, sau phần cuối), `413 MSG293` (vượt
`MaxUploadMegabytes`: trình duyệt tự sang lượt mới trước khi chạm), `409 MSG362` (lượt đã được lưu), `503 MSG298`.

### `POST /api/recordings/{recordingId}/complete`

Tắt mic. Người mở lượt gọi, hoặc một Thư ký lưu hộ lượt còn mở trên máy khác.

- Lượt đầu của cuộc họp thành bản ghi phòng.
- Lượt sau được nối vào bản ghi phòng mới nhất, và thêm một dòng vào `takes`.
- Bản ghi phòng đầy giới hạn thì lượt này mở bản ghi mới.
- Bản gỡ băng của cả bản trở về `Pending`. Lần chạy đang dở trên tệp ngắn hơn bị bỏ kết quả.

`200 MSG363` `{ code, message, recordingId, appended }`. Gọi lại trên lượt đã lưu vẫn trả mã này. Lượt chưa thu
được tiếng nào bị bỏ: `200 MSG365`, `recordingId: null`. Lỗi: `403 MSG295`, `409 MSG362`, `503 MSG298`.

Lượt không nhận được phần nào trong `Recordings:IdleTakeHours` thì `RecordingRetentionWorker` tự lưu. Nhật ký kiểm
toán ghi `recording.take_saved` với actor rỗng.

### `DELETE /api/recordings/{recordingId}/takes/{take}`

Thư ký xoá lượt thứ `take` (đếm từ 1) của một bản ghi phòng (PO 29/10/2026; AI-eCabinet không có):

- Tiếng của lượt bị cắt khỏi tệp (một tệp mới thay tệp cũ, header WAV ghi lại độ dài). `takes` bỏ lượt đó, các
  lượt sau dời lên đúng độ dài của nó.
- Bản gỡ băng đã xong: bỏ **từng từ** nói trong lượt bị xoá, theo mốc giờ của từ (SCRUM-284). Câu vắt qua chỗ nối giữa
  hai lượt chỉ mất phần nói trong lượt bị xoá, phần nói trong lượt giữ lại vẫn còn. Câu không còn từ nào thì bị bỏ.
  Câu không có mốc giờ từng từ (Thư ký đã sửa chữ, hoặc bản gỡ băng cũ) thì bỏ nếu bắt đầu trong lượt bị xoá, còn lại
  giữ cả câu. Câu sau dời giờ lên. Chữ đã sửa và tên đã gán của các lượt khác giữ nguyên. Giọng chỉ có trong lượt đó bị
  bỏ cùng. Không chuyển chữ lại. Từ bản sửa này, mốc giờ từng từ được lưu đúng như máy đo, kể cả khi từ nằm ngoài lượt
  chứa câu đó.
- Bản gỡ băng còn chờ hoặc đang chạy: chạy lại từ tệp ngắn hơn. Câu của lần chạy xong trước đó vẫn bị cắt và dời như
  trên, để lần chạy sau tìm thấy phần sửa tay đúng chỗ ([ADR-0077](../05-decisions/0077-giu-phan-sua-tay-khi-go-bang-lai.md)).
- Nhật ký kiểm toán ghi `recording.take_deleted` kèm lượt, độ dài và số câu đã bỏ.

`200 MSG366` `{ code, message, recordingId }`. Bản ghi chỉ còn một lượt: `409 MSG367`, xoá cả bản ghi thay vào.
Không phải Thư ký: `403 MSG295`. Bản ghi không có lượt đó, không phải bản ghi phòng hay đã xoá: `404`.

### Sự kiện hub `speechChanged` với `changeType: "RecordingsChanged"`

Gửi khi lượt được mở, lưu hoặc xoá, khi tệp được lưu hoặc xoá, và khi chuyển chữ xong. Người nhận đọc lại
`GET …/recordings`.

### Sự kiện hub `speechChanged` với `changeType: "TranscriptChanged"`

Gửi sau khi Thư ký gán tên cho một giọng (`PUT /api/recordings/{recordingId}/speakers/{label}`), sửa chữ một câu
(`PUT /api/transcript-segments/{segmentId}`) hoặc đổi người nói của một câu (`PUT …/speaker`), khi thay đổi đã lưu.
Chuyển một câu về đúng giọng nó đang có thì không ghi gì và không gửi. Người nhận đang mở bản gỡ băng đọc lại
`GET /api/recordings/{recordingId}/transcript`, tại chỗ, không tải lại cả tab (buổi thử 21/11/2026: tên vừa gán không
hiện trên máy người khác khi chưa tải lại trang). Sự kiện không mang dữ liệu, không nói bản ghi nào.

### `GET /api/recordings/{recordingId}/playback`

Thẻ `<audio>` không gửi được bearer token, nên FE xin một **link ký sẵn** rồi gán vào `src`:

```json
{ "url": "/api/recordings/…/audio?expires=1761210000&signature=…", "expiresAt": "…", "preparing": false }
```

Link sống `Recordings:PlaybackUrlMinutes` (mặc định **5 phút**, SCRUM-290; trước đó 120), ký HMAC-SHA256 bằng khoá dẫn xuất
(HKDF) từ `Authentication:SigningKey` với nhãn riêng — không cần cấu hình thêm bí mật. Quyền nghe
được kiểm ở bước xin link. Link tải (`/download`) dùng cùng thời hạn.

**Link hết hạn giữa chừng.** Thẻ `<audio>` xin lại từng đoạn bằng `Range`; quá 5 phút thì `/audio` trả `404` và player báo
lỗi. FE tự xin link mới (`GET …/playback`) và phát tiếp từ đúng chỗ đang nghe. Link mới bị từ chối trong vòng 30 giây thì là
tệp hỏng chứ không phải hết hạn: dừng, báo "Không phát được tệp này." nếu người dùng đang nghe, và bấm Nghe thì xin lại một lần nữa.
Phát lại một câu nói (`useClipPlayer`) làm tương tự.

**Nhật ký nghe cuộc họp Mật** (SCRUM-290). Mỗi lần cấp link cho bản ghi của cuộc họp **Mật**, server ghi
`recording.played` ("Nghe bản ghi cuộc họp Mật"), `details`: `meetingId`, `fileName`, `sensitivity`. Cùng người, cùng bản ghi
mà đã có dòng trong thời hạn một link (5 phút) thì không ghi thêm, nên một lần nghe dài hơn 5 phút có một dòng cho mỗi link
mới. Không ghi được dòng nhật ký thì không cấp link: `500 MSG297` (như BR-011). Cuộc họp Thường và Nội bộ không ghi.

**Bản nghe nhẹ** ([ADR-0094](../05-decisions/0094-ban-nghe-nhe-cho-ban-ghi-wav.md)). Bản ghi lưu dạng WAV (mic phòng,
bản tổng hợp, WAV tải lên) được nghe từ một bản MP3 mono `Recordings:PlaybackKbps` kbit/s làm sẵn, nhỏ hơn khoảng 8 lần:

- bản nhẹ đã có: `url` thêm `&copy=1`, `preparing: false`;
- chưa có: `url` phát tệp gốc, `preparing: true`, và server xếp bản ghi vào hàng làm bản nhẹ (một worker, mỗi lần một
  bản). FE hỏi lại mỗi 5 giây; khi có `&copy=1` thì chuyển player sang link mới, giữ chỗ đang nghe;
- tệp đã nén (mp3, m4a, webm, ogg), hoặc server không có ffmpeg: phát tệp gốc, `preparing: false`.

### `GET /api/recordings/{recordingId}/audio?expires=…&signature=…`

Không cần đăng nhập; trả tệp với `Range` (tua được), `Cache-Control: private, no-store`. Sai chữ ký,
hết hạn, hoặc bản ghi đã xoá: `404` không body.

Có `&copy=1` (không nằm trong chữ ký, vì cùng một tiếng) thì trả bản nghe nhẹ, `Content-Type: audio/mpeg`, có `Range`.
Bản nhẹ không còn (tệp vừa được thay khi thêm hay xoá lượt) thì trả tệp gốc.

Với link tải (`&download=1`) thì trả **MP3** ([ADR-0069](../05-decisions/0069-ban-ghi-tong-hop-hop-truc-tuyen-tai-mp3.md)):
`Content-Type: audio/mpeg`, `Content-Disposition: attachment` với tên bản ghi đổi đuôi thành `.mp3`. Tệp đang lưu là MP3
thì gửi nguyên (có `Range`); tệp khác được ffmpeg chuyển ngay khi gửi sang MP3 mono `Recordings:Mp3Kbps` kbit/s, không
có `Content-Length` hay `Range`. ffmpeg không chạy được hoặc không ra byte nào: `503 MSG482`. Lỗi giữa chừng thì kết nối
bị cắt (trình duyệt báo tải lỗi).

### `GET /api/recordings/{recordingId}/download`

Chủ toạ hoặc Thư ký xin link lưu bản ghi dạng MP3, cùng dạng với `/playback` nhưng link có `&download=1` và
trả `Content-Disposition: attachment` với tên `<tên bản ghi>.mp3` (xem `/audio` ở trên). Server không có ffmpeg (hoặc ffmpeg
thiếu bộ mã hoá MP3) thì từ chối ngay, `503 MSG482`, không ghi nhật ký; tệp đã là MP3 thì không cần ffmpeg. Chữ ký của link tải **khác** link nghe (ký thêm
`.download`), nên thêm `&download=1` vào link nghe mà mọi người dự đều có chỉ nhận `404`. Ghi nhật ký
`recording.downloaded` lúc phát link (`details.format = "mp3"`). Danh sách bản ghi có `canDownload` cho từng bản.

### `DELETE /api/recordings/{recordingId}`

Thư ký xoá theo yêu cầu. `200 MSG296`; gọi lại trên bản đã xoá vẫn `200 MSG296`.

## Bản ghi tổng hợp của họp kết hợp và họp trực tuyến ([ADR-0061](../05-decisions/0061-hop-ket-hop-mot-dong-thoi-gian.md) điểm 5, [ADR-0069](../05-decisions/0069-ban-ghi-tong-hop-hop-truc-tuyen-tai-mp3.md))

Họp kết hợp kết thúc rồi, server trộn bản ghi mic phòng và mọi câu theo micro của người trực tuyến (trừ câu đã loại khỏi
biên bản) thành một tệp WAV 16 kHz mono, đặt mỗi nguồn theo giờ thật; chồng tiếng thì nghe chồng. Họp trực tuyến cũng vậy,
chỉ trộn các câu theo micro (không có mic phòng; bản ghi phòng cũ nếu có không được trộn vào). Khoảng lặng dài hơn
2 giây giữa hai quãng có tiếng rút còn 2 giây; bản dài quá 12 giờ thì không dựng. Tệp nằm trong
`GET …/recordings` với `source: "Combined"`, tên `ban-ghi-tong-hop-dd-MM-yyyy-HHmm.wav`, cùng mục đích, người tạo và thời
hạn lưu với bản ghi mic phòng (họp trực tuyến: đồng ý là thông báo ghi âm của phòng họp, tính từ giờ bắt đầu; mục đích
`Lập biên bản cuộc họp`; người tạo là Thư ký, không có thì người tạo cuộc họp); nghe (`/playback`), tải MP3 (`/download`)
và xoá (`DELETE`) như mọi bản ghi. `retainUntil` là ngày
sớm nhất trong các nguồn: `retainUntil` của bản ghi mic phòng (BR-110, tính từ lượt đầu), hoặc câu sớm nhất +
`Recordings:RetentionDays` — bản tổng hợp không sống lâu hơn nguồn ([ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md)).

- Dựng khi cuộc họp `Ended`, không Mật, đã có cả bản ghi mic phòng lẫn câu trực tuyến có tiếng (họp trực tuyến: ít nhất
  một câu có tiếng), không còn lượt mic phòng đang ghi, và nguồn không đổi trong 1 phút. Một worker nền xét mỗi 30 giây, trong 8 ngày sau khi họp xong (câu gửi muộn
  tối đa 7 ngày).
- Nguồn đổi về sau thì dựng lại tại chỗ (cùng `id`, tệp mới thay tệp cũ) và gửi `RecordingsChanged`. Thư ký đã xoá thì
  không dựng lại.
- Tiếng đã xoá không còn trong bản tổng hợp ([ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md)): xoá bản ghi mic phòng (Thư ký xoá hay hết hạn)
  xoá luôn bản tổng hợp trong cùng transaction (audit `recording.erased`, lý do `source_erased`). Xoá một câu hay cắt một
  lượt ghi trong 8 ngày sau khi họp xong thì bản tổng hợp được trộn lại không có phần đó; quá 8 ngày thì bản tổng hợp bị
  xoá (lý do `source_removed_after_window`). Bản tổng hợp không còn gì để trộn (họp kết hợp chỉ còn một phía, họp trực tuyến hết câu: mọi câu đã xoá hoặc đã loại)
  cũng bị xoá.
- Không có bản gỡ băng: `transcriptStatus` là `"None"`, `POST …/transcribe` trả `409 MSG479`.

## Cấu hình (`Recordings:*`)

| Khoá | Mặc định | Ghi chú |
|---|---|---|
| `StorageRoot` | `App_Data/recordings` (tính từ content root) | Server test phải mount volume vào đây, nếu không redeploy là mất bản ghi |
| `RetentionDays` | `180` | Thời hạn lưu trữ ghi vào từng bản ghi lúc lưu |
| `MaxUploadMegabytes` | `300` | Ba giờ mp3, hoặc một giờ WAV 16 kHz |
| `PlaybackUrlMinutes` | `5` | Thời hạn link nghe và link tải (SCRUM-290), cũng là khoảng không ghi lặp `recording.played` |
| `RoomPartBytes` | `320000` | Một phần mic phòng: 10 giây PCM 16 kHz |
| `IdleTakeHours` | `12` | Lượt mic phòng không nhận phần nào lâu hơn thì server tự lưu |
| `FfmpegPath` | `ffmpeg` (trên PATH) | ffmpeg chuyển bản ghi sang MP3 khi tải (ADR-0069); image cài sẵn |
| `Mp3Kbps` | `64` | Bitrate MP3 mono khi tải, khoảng 29 MB mỗi giờ |
| `PlaybackKbps` | `32` | Bitrate bản nghe nhẹ của bản ghi WAV (ADR-0094), khoảng 14 MB mỗi giờ |

## Gỡ băng (SCRUM-31)

Lưu bản ghi xong là bản ghi tự vào **hàng chờ chuyển thành chữ** (`Transcript.Status = Pending`).
`TranscriptionWorker` lấy từng bản ghi một (`FOR UPDATE SKIP LOCKED`), gửi âm thanh tới **worker
nhận dạng giọng nói tự chạy trong mạng nội bộ** (`workers/speech`, [ADR-0026](../05-decisions/0026-tu-chay-nhan-dang-giong-noi.md)),
rồi lưu từng đoạn kèm thời điểm và nhãn người nói. Âm thanh **không rời khỏi hệ thống**.

Trạng thái: `None` (bản ghi lưu trước khi có SCRUM-31) → `Pending` → `Processing` → `Completed`
hoặc `Failed` (kèm `errorMessage` viết cho Thư ký đọc). Lỗi không lường trước (worker đứt kết nối giữa chừng,
trả kết quả không đọc được, database lỗi khi ghi kết quả…) cũng thành `Failed` với câu chung *Không chuyển được bản ghi
thành chữ do lỗi hệ thống. Hãy chạy lại.*, chi tiết ở log, để Thư ký chạy lại được ngay. Chỉ khi app tắt giữa chừng thì
bản đang `Processing` giữ nguyên và quay về `Pending` ở lần khởi động sau. Bản ghi bị xoá trong lúc đang chạy thì kết quả bị bỏ, không ghi lại.

**Câu quá ngắn không ai nhận được thì bỏ** (họp thử 21/11/2026, `ShortLineRules`). Một câu là ngắn khi dưới 10 ký tự,
hoặc dưới 3 giây mà dưới 20 ký tự (câu nói nhanh mà đủ dài như "Nó có còn phải test là có nền không?" vẫn giữ, PO
22/11/2026). Câu ngắn bị bỏ khi giọng của nó không khớp giọng mẫu của ai (không có gợi ý tên), hoặc khi cả câu chỉ
là tiếng đệm ("Ừ.", "À. Ừ.", "Ờm"). Câu dài luôn giữ nguyên. Giọng nào không còn câu nào thì không thành
"Người nói N", và các nhãn còn lại được đánh số lại (`SPEAKER_00`, `SPEAKER_01`…), không nhảy số: trước là các giọng
máy không tự gán được tên, theo thứ tự lên tiếng, sau là các giọng máy đã tự gán tên. Nhờ vậy "Người nói N" chỉ đếm
giọng lạ (ADR-0108): cuộc họp có một người không có giọng mẫu thì người đó là "Người nói 1". Số đã lưu giữ nguyên khi
Thư ký gán tên tay.

Danh sách bản ghi trả thêm cho mỗi dòng: `transcriptStatus`, `transcriptProgressPercent` (0–99 khi `Processing`, 100
khi `Completed`), `transcriptProcessingStartedAt` (lúc lượt chạy hiện tại hay lượt cuối bắt đầu; `null` khi đang chờ,
hay với bản gỡ băng làm trước 23/11/2026) và `transcriptCompletedAt`.

**Tiến độ và thời gian xử lý** (PO 23/11/2026: "hiện được process bar ko ? và hiện thời gian xử lí được ko"). Mỗi lượt
chạy, `TranscriptionService` gửi worker một mã lượt (`run`, một GUID mới) cùng tệp âm thanh. Vòng kiểm tra cũ của lượt
chạy (5 giây một lần, xem bản ghi còn `Processing` không) nay hỏi thêm worker `GET /v1/progress?run=…`
([workers/speech/README.md](../../workers/speech/README.md#get-v1progressrun)) và ghi `progress_percent` khi số tăng:
chỉ tăng, dừng ở 99 tới khi ghi kết quả (100). Worker không trả lời được trong 3 giây, hay trả lỗi, thì bỏ qua lần đó;
tiến độ không bao giờ làm lượt chạy dừng hay lỗi. `processing_started_at` được đặt khi một lượt nhận bản ghi ra khỏi hàng
chờ và xoá khi bản ghi quay lại `Pending` (chạy lại, thêm hay xoá lượt ghi, app khởi động lại giữa chừng). FE vẽ thanh
tiến độ, đồng hồ chạy theo giây từ `processingStartedAt`, và thời gian còn lại ≈ đã chạy × (100 − p) / p khi p ≥ 5% và
đã chạy ≥ 30 giây; bản đã xong hiện "chuyển chữ N phút" (`completedAt − processingStartedAt`).

**Chuyển chữ lại giữ phần sửa tay** ([ADR-0077](../05-decisions/0077-giu-phan-sua-tay-khi-go-bang-lai.md)). Bản ghi mic
phòng được chuyển chữ lại cả tệp sau mỗi lượt (khoảng 30 phút một lần, [ADR-0080](../05-decisions/0080-mic-phong-luot-30-phut.md)), và máy đánh số giọng lại từ đầu. Trước khi thay bản cũ,
`TranscriptionService` đặt phần Thư ký sửa tay lên kết quả mới, chỉ dựa vào thời gian (`TranscriptCarry`):

- **Tên Thư ký gán cho giọng** (có `AssignedById`, kể cả bỏ gán) đi sang giọng mới trùng giọng cũ ≥ 60% lời trong phần
  âm thanh lần trước đã nghe, và ≥ 2 giây. Tên đó thắng tên máy tự gán; gợi ý của máy vẫn tính lại. Tên máy gán thì tính
  lại từ giọng, không mang sang, nên người đã rút đồng ý Voice ID không được gán lại.
- **Câu sửa chữ và câu chuyển người** đi sang câu mới cùng lượt ghi, hai đầu lệch ≤ 500 ms hoặc trùng ≥ 80% câu dài hơn,
  ghép một-một. Câu sửa nhận lại chữ, người sửa, giờ sửa (mốc từ và độ chắc là `null`). Câu chuyển người vào lại giọng
  của người đó (tạo giọng mới nếu chưa có), hoặc vào giọng mới là giọng cũ chưa có tên. Câu đã sửa hay đã chuyển luôn
  giữ, kể cả khi ngắn.
- Mỗi lần chạy có mang được gì, nhật ký ghi `transcript.corrections_carried` (hệ thống): tên đã mang, số câu sửa, số câu
  chuyển, và giờ của các câu sửa hay chuyển **không khớp** câu nào (không ghi chữ).

### `GET /api/recordings/{recordingId}/transcript`

```json
{
  "recordingId": "…", "status": "Completed",
  "provider": "self-hosted:gipformer-1.5-68m-fp32@96b3c83c9c39",
  "language": "vi", "errorMessage": "", "completedAt": "…", "durationMs": 23380, "canEdit": true,
  "progressPercent": 100, "processingStartedAt": "…",
  "segments": [
    { "id": "…", "position": 1, "startMs": 0, "endMs": 5800, "text": "Kính thưa các đồng chí, …",
      "speakerLabel": "SPEAKER_00", "editedAt": null, "editedByName": null,
      "wordStartsMs": [0, 280, 600, 920, 1200], "wordConfidence": [99, 97, 42, 96, 88] }
  ]
}
```

`wordStartsMs`: mốc bắt đầu (ms tính từ đầu bản ghi) của từng từ trong `text`, mỗi từ một mốc, do worker đo từ
mốc của từng token của model nhận dạng; FE tô đậm từ đang phát. `null` khi đoạn được chuyển chữ trước khi worker
trả mốc từ, khi số mốc không khớp số từ, và khi Thư ký đã sửa chữ của đoạn (mốc thuộc về chữ máy viết). Không bao
giờ chia đều thời lượng cho các từ để giả mốc. Mốc luôn nằm trong `[startMs, endMs]` của đoạn, không giảm dần: đoạn của
bản ghi mic phòng bị cắt theo lượt ghi chứa phần lớn của nó (hoặc theo chỗ một lượt bị xoá), còn worker đo mốc trên cả
quãng nó nghe, nên từ nói vắt qua chỗ cắt được đặt ở mép đoạn thay vì nằm ngoài đoạn (buổi họp 22/11/2026, 6/664 đoạn).

Số trong `text` viết bằng chữ số (`2026`, `5,5`, `15%`, `ngày 22 tháng 11`) từ 22/11/2026
([ADR-0076](../05-decisions/0076-viet-so-bang-chu-so-trong-ban-go-bang.md)): worker gộp các từ của một con số thành một
từ, lấy mốc của từ đầu và độ chắc thấp nhất trong các từ gộp, nên `wordStartsMs` và `wordConfidence` vẫn mỗi từ một số.
Bản gỡ băng cũ giữ chữ như cũ tới khi chuyển chữ lại; câu micro riêng cũng theo cách này.

`wordConfidence`: độ chắc của máy nhận dạng với từng từ trong `text`, theo phần trăm (0–100), mỗi từ một số. Worker
lấy xác suất của từng token Gipformer trả (`ys_log_probs`), từ nhiều token lấy token kém chắc nhất. FE tô nền vàng
nhạt (`--word-unsure-bg`) cho từ dưới **40**, để Thư ký biết chỗ cần nghe lại (họp thử 21/11/2026, PO chốt 22/11). Trên
bản ghi mic phòng của buổi họp thử, mốc 40 đánh dấu 6% số từ; mốc 50 đánh dấu 12%, bắt thêm vài từ sai nhưng cũng nhiều
từ đúng. `null` theo đúng quy tắc của `wordStartsMs`.

`speakerLabel` là nhãn trong **riêng bản ghi này** (`SPEAKER_00` → FE hiện *Người nói 1*); gán tên
thật là việc của SCRUM-35. Không có vector giọng nói nào trong response hay trong database.

Với bản ghi mic phòng có nhiều lượt (ADR-0041), mỗi đoạn nằm gọn trong **một lượt**: lượt chứa phần lớn đoạn
đó, `startMs`/`endMs` bị cắt về ranh giới lượt. Worker đặt các đoạn nối liền nhau (đoạn sau bắt đầu đúng chỗ đoạn
trước kết thúc), nên mốc bắt đầu có thể lùi vào lượt trước; xếp theo mốc bắt đầu thì lời của lượt này hiện dưới
lượt trước.

### `POST /api/recordings/{recordingId}/transcribe`

Thư ký chạy lần đầu cho bản ghi `None`, chạy lại khi lần trước lỗi, hoặc **làm lại bản đã xong** (model
mới, có người vừa đăng ký giọng). `202 MSG300`; đang chờ hoặc đang chạy: `409 MSG301`. Làm lại bản đã xong
thay toàn bộ đoạn khi chạy xong; chữ đã sửa, câu đã chuyển người và tên Thư ký đã gán được giữ ở những câu, giọng còn
khớp (xem *Chuyển chữ lại giữ phần sửa tay* ở trên). FE vẫn hỏi lại trước; ghi nhật ký `transcript.rerun`.

### `GET /api/recordings/{recordingId}/transcript.txt`

Chủ toạ hoặc Thư ký lưu bản gỡ băng đã xong thành tệp `.txt` (UTF-8): đầu tệp ghi tên cuộc họp, nguồn, giờ
bắt đầu, giờ xuất và lời nhắc chữ do máy viết; rồi mỗi đoạn một dòng `[HH:MM:SS] Tên: chữ`, tên là tên Thư ký đã
gán hoặc *Người nói N*. Giờ của bản ghi mic phòng là giờ thật (giờ Việt Nam) lúc câu được nói: giờ bắt đầu của lượt
ghi chứa đoạn cộng với vị trí của đoạn trong lượt đó, như tệp câu micro riêng; trước 22/11/2026 là vị trí trong âm
thanh ghép, lệch khỏi giờ thật thêm mỗi quãng nghỉ giữa hai lượt ghi. Tệp tải lên không biết giờ thật nên vẫn ghi vị
trí tính từ đầu tệp. Chưa xong: `409 MSG357`. Response `transcript` có
`canExport`.

### `PUT /api/transcript-segments/{segmentId}` — `{ "text": "…" }`

Thư ký sửa chữ máy nhận sai. Cắt khoảng trắng hai đầu, 1–8000 ký tự (`400 MSG303`). Lưu `EditedBy`,
`EditedAt` để phân biệt chữ người sửa với chữ máy, và ghi nhật ký `transcript.segment_edited` (không ghi chữ). Chữ sửa
còn lại sau khi chuyển chữ lại nếu câu mới khớp câu này (ADR-0077). `200 MSG302` `{ code, message, segment: { segmentId, text, editedAt } }`.

### Cấu hình (`Speech:*`)

| Khoá | Mặc định | Ghi chú |
|---|---|---|
| `BaseUrl` | rỗng (Development: `http://localhost:8090`) | Rỗng thì app vẫn chạy, bản gỡ băng báo *Máy chủ nhận dạng giọng nói chưa được cấu hình.* |
| `ApiKey` | rỗng | Khoá dùng chung với worker (`SPEECH_API_KEY`) |
| `TimeoutMinutes` | `120` | |

## Ghi âm theo micro từng người (SCRUM-109)

Cuộc họp `Online` và phần trực tuyến của cuộc họp `Hybrid` ([ADR-0040](../05-decisions/0040-cach-ghi-am-theo-hinh-thuc-hop.md)).
Trong phòng gọi, trình duyệt của mỗi người tự thu micro của chính họ, cắt theo câu khi ngừng nói (theo mức âm
lượng, không dùng WebAssembly) và gửi từng câu lên. Mỗi câu lưu chữ, lúc bắt đầu, thời lượng, chủ micro, mỗi quãng
nói trong câu (thời gian, số từ, độ to), và âm thanh để nghe lại ([ADR-0039](../05-decisions/0039-luu-am-thanh-tung-cau-de-nghe-lai.md)).
Tên người nói là chủ micro.

- **Nút mic của cuộc gọi là công tắc duy nhất**: mic bật thì người khác nghe và câu được ghi, tắt mic là không ghi.
  Màn chờ báo trước khi vào phòng rằng cuộc họp được ghi âm và tự xoá sau `retentionDays` ngày (Luật 91/2025,
  Điều 32 khoản 2). Không ai bật micro của người khác được. Người nói rút lại được câu của mình.
- Backend gửi âm thanh một câu cho worker (`diarize=false&profile=clip`, tối đa 2 câu cùng lúc trên cả server).
  Câu có chữ thì giữ cả âm thanh vào kho bản ghi để nghe lại (ADR-0039); câu toàn im lặng, hoặc chỉ toàn tiếng đệm
  ("Ừ.", "Ờ. Ừm.", họp thử 21/11/2026), không tạo dòng nào và không lưu gì. Câu ngắn có nội dung ("Đồng ý.",
  "Khó nghe.") vẫn giữ, vì người nói là chủ micro. Hồ sơ `clip`
  chỉ tăng âm tối đa 6 dB (thu cả phòng: 30 dB) và lọc khoảng lặng chặt hơn (VAD 0,5), vì chỗ nhỏ tiếng
  trên micro riêng phần lớn là tiếng người ngồi cạnh lọt vào.
- **Câu bị lọt tiếng được đánh dấu, không bị ẩn** (như AI-eCabinet, đo ở `workers/speech/eval/bleed.py`).
  Họp trực tiếp, laptop nào cũng nghe người ngồi cạnh: cùng một câu đến hai lần, to ở micro người nói, nhỏ ở
  micro bên cạnh. Một quãng của câu bị đánh dấu khi câu của người khác, ở độ lệch đồng hồ tốt nhất trong
  ±2 giây, phủ ≥ 60 % quãng đó, chứa ≥ 50 % số từ (≤ 3 từ lạ), và to hơn ≥ 6 dB. Đo trên cuộc họp tổng hợp
  từ VIVOS: từ trùng 114 % → 36 %, không quãng nào của chủ micro bị đánh dấu nhầm. Hai bản to gần bằng nhau
  (hai laptop cách đều người nói) thì không đoán được bản nào là thật nên không đánh dấu. Câu đã sửa tay
  không được so. Chủ toạ hoặc Thư ký quyết định **loại câu khỏi bản ghi**.
- Trình duyệt giữ câu chưa gửi được trong IndexedDB (mất mạng, đóng tab, máy chuyển chữ tắt) và gửi tiếp
  khi người đó mở lại cuộc họp. Backend nhận câu như thế **đến 7 ngày sau khi cuộc họp kết thúc**
  (`SpeechClipRules.LateUpload`), miễn là câu được nói trong giờ họp.
- Chữ và âm thanh của các câu là dữ liệu cá nhân, xoá theo cùng hạn với bản ghi (`Recordings:RetentionDays`).
  Xoá một câu thì xoá luôn âm thanh của nó.

Quyền: đọc, nghe, gửi câu và xoá câu của mình là người trong danh sách cuộc họp (như nghe bản ghi); sửa chữ
là Thư ký; xoá câu của người khác là Thư ký; loại câu khỏi bản ghi và đưa lại là Chủ toạ hoặc Thư ký. Người
ngoài danh sách nhận `404`.

### Khách (SCRUM-129, [ADR-0051](../05-decisions/0051-khach-ghi-theo-micro-cua-minh.md))

Khách trong phòng họp trực tuyến cũng được ghi theo micro của mình, bằng **token Khách** của UC-04 trên cùng các
đường dẫn. Câu gắn với lời mời (`speech_clips.guest_invitation_id`; câu của thành viên có `speaker_id`, ràng buộc
`ck_speech_clips_one_speaker` buộc đúng một trong hai), tên là tên Khách tự khai, chưa có thì tên được mời.

| Endpoint | Token Khách |
|---|---|
| `PUT …/speech-clips/{clientClipId}` | Nhận khi phiên còn hiệu lực, lời mời chưa thu hồi, đúng cuộc họp của token, Khách đã khai tên, cuộc họp `InProgress` và `Online`/`Hybrid`. Phiên chưa từng xác nhận thông báo ghi âm (không có dòng `call.guest_admitted`) → `400 MSG380`; cuộc họp chưa bắt đầu hoặc `InPerson` → `409 MSG320`; mọi trường hợp khác (cuộc họp khác, lời mời thu hồi, đăng xuất, cuộc họp đã kết thúc) → `404`. Không nhận câu gửi muộn sau khi họp |
| `GET …/speech-clips[?since=…]` | Chỉ câu của lời mời đó. `canCapture` = micro của Khách gửi được lúc này; `canEdit`, `canExclude`, `canExport` luôn `false`; `leak` luôn `null`; `canDelete: true` |
| `GET /api/speech-clips/{id}/playback` | Chỉ câu của mình, chưa bị loại; còn lại `404` |
| `DELETE /api/speech-clips/{id}` | Chỉ câu của mình khi phiên còn (`200 MSG322`); câu của người khác `404`. Nhật ký `speech_clip.deleted` có `actor_id` rỗng, `details` gồm `guestInvitationId`, `guestSessionId` |
| `GET …/speech-clips.txt`, `PUT …/text`, `PUT …/exclusion`, mọi endpoint bản ghi phòng và bản gỡ băng | `403` |

Thành viên đọc câu của Khách như mọi câu, có `speakerIsGuest: true` và `speakerId` là id lời mời; chỉ Thư ký xoá được.
Tệp `.txt` ghi "Tên (Khách)". Thu hồi lời mời không xoá câu đã nói; hết phiên thì Khách nhờ Thư ký xoá. Câu Khách xoá
theo cùng hạn `Recordings:RetentionDays`. Khách không nhận sự kiện `speechChanged`.

### `GET /api/meetings/{meetingId}/speech-clips[?since=…]`

```json
{
  "meetingId": "…", "canCapture": true, "canEdit": false,
  "canExclude": false, "canExport": false, "retentionDays": 180, "readAt": "2026-10-26T08:01:02.123Z",
  "items": [
    { "id": "…", "speakerId": "…", "speakerName": "Lê Thành Viên", "startedAt": "2026-10-26T08:00:57Z",
      "durationMs": 2400, "text": "Tôi đồng ý với dự thảo.", "updatedAt": "…", "editedAt": null,
      "editedByName": null, "canDelete": true, "excluded": false, "exclusionReason": null, "excludedByName": null,
      "leak": { "clipId": "…", "speakerId": "…", "speakerName": "Nguyễn Chủ Toạ", "whole": true, "words": [[0, 5]] },
      "hasAudio": true, "peaks": "AAC0tLQ=", "speakerIsGuest": false, "wordStartsMs": [40, 200, 360, 560, 760],
      "wordConfidence": [98, 99, 35, 90, 97] }
  ]
}
```

- `speakerIsGuest`: câu của Khách (SCRUM-129); khi đó `speakerId` là id lời mời Khách, không phải id người dùng.
- `leak`: câu (`whole: true`) hoặc các từ `[từ, đến)` của nó có lẽ là lời của `speakerName` lọt sang, từ câu
  `clipId`. Mọi người đều thấy dấu này. `null` khi không lọt, hoặc câu đã bị loại.
- `excluded`: câu đã bị loại khỏi bản ghi. Chủ toạ và Thư ký vẫn nhận chữ, lý do (`Leak` | `Other`) và
  người loại; người khác nhận `text: ""` để biết ở đó từng có một câu.
- `hasAudio`: người gọi nghe được câu này (`GET /api/speech-clips/{id}/playback`). `false` với câu lưu trước
  ADR-0039, câu mà ổ đĩa không ghi được âm thanh, và câu đã bị loại khi người gọi không phải Chủ toạ hay Thư ký.
- `peaks`: dạng sóng, base64, mỗi 100 ms một byte 0–255 (thang căn bậc hai của biên độ đỉnh). `null` khi âm thanh
  không phải WAV PCM 16-bit, hoặc như `hasAudio`.
- `wordStartsMs`: mốc bắt đầu của từng từ trong `text`, tính bằng ms từ đầu âm thanh của câu, để FE tô theo từng từ
  khi phát. `null` khi câu lưu trước khi worker trả mốc từ, khi Thư ký đã sửa chữ, và khi người gọi không nhận chữ
  của câu (câu đã bị loại).
- `wordConfidence`: độ chắc của máy với từng từ trong `text` (0–100), như ở bản gỡ băng; `null` như `wordStartsMs`.

Câu trình duyệt cắt ở chỗ ngắt hơi được chấm câu cùng câu trước của cùng người (kết thúc trong vòng 10 giây,
chưa bị Thư ký sửa hay bị loại, không quá 60 từ): khi câu sau tới, dấu câu và chữ hoa của câu trước có thể đổi
(ví dụ bỏ dấu chấm cuối khi câu sau nói tiếp), `updatedAt` của nó đổi theo nên `?since=` đọc lại được; chữ của nó
không đổi.

`retentionDays` là số ngày chữ và âm thanh của câu được giữ; màn chờ của phòng gọi nói con số này trước khi
người dự vào phòng (đọc bằng `?since=<bây giờ>` để không kéo các câu). Xếp theo `startedAt`. `canCapture` là micro
**của chính người gọi** được gửi câu lúc này (cuộc họp `InProgress`, hình thức `Online` hoặc `Hybrid`). `since` = `readAt` của lần đọc trước: trả câu mới hoặc vừa sửa, **cùng các câu
gần nó trong khoảng ±2 giây**, vì dấu lọt tiếng của một câu cũ có thể đổi khi bản to hơn đến sau hoặc bị
loại. Câu bị xoá thì đọc lại từ đầu (sự kiện `speechChanged` có `changeType: "ClipDeleted"`).

### `PUT /api/meetings/{meetingId}/speech-clips/{clientClipId}?startedAt=…&durationMs=…&sentAt=…`

Thân là âm thanh của **một câu** (`audio/wav`, `audio/webm`, `audio/ogg`, tối đa 3 MB, 1 ms–60 giây).
`clientClipId` do trình duyệt sinh; gửi lại cùng id (mất phản hồi, mạng chập chờn) trả lại câu đã lưu,
không gỡ băng lần hai. `startedAt` và `sentAt` (lúc trình duyệt gửi, không bắt buộc) đều theo đồng hồ trình
duyệt; khi có `sentAt` và đồng hồ máy lệch quá 2 giây, giờ bắt đầu được tính theo giờ server:
`giờ server nhận − (sentAt − startedAt)`, nên máy để sai giờ không đẩy câu về chỗ khác (buổi test 02/12/2026).
Sau đó, nếu vẫn lệch quá 2 phút hoặc trước giờ họp thì lấy giờ server; gửi sau khi họp xong thì câu kết thúc muộn nhất lúc cuộc họp kết thúc. `200 MSG318` kèm
`clip`, `204` nếu toàn im lặng hoặc chỉ toàn tiếng đệm, `503 MSG312` khi worker chưa sẵn sàng (trình duyệt giữ câu và gửi lại),
`409 MSG320` khi cuộc họp là `InPerson`, chưa bắt đầu, hoặc đã kết thúc quá 7 ngày. Khách: xem mục Khách ở trên.

### `GET /api/speech-clips/{clipId}/playback`

Link nghe một câu, như `GET /api/recordings/{id}/playback`: `200 { "url": "/api/speech-clips/{id}/audio?expires=…&signature=…",
"expiresAt": "…" }`. `404` khi không có câu, người gọi không đọc được cuộc họp, câu không có âm thanh, hoặc câu đã bị
loại mà người gọi không phải Chủ toạ hay Thư ký. `500 MSG297` khi lỗi database.

`GET /api/speech-clips/{clipId}/audio?expires=…&signature=…` không cần token. Nó phát âm thanh đúng định dạng trình
duyệt đã gửi, hỗ trợ `Range` và `Cache-Control: private, no-store`. Link sai, hết hạn hoặc câu đã xoá đều trả `404`.
Không có link tải về.

### `PUT /api/speech-clips/{clipId}/text` — `{ "text": "…" }`

Thư ký sửa chữ một câu, như sửa đoạn gỡ băng (`MSG302`).

### `DELETE /api/speech-clips/{clipId}`

Người nói (thành viên hoặc Khách) rút lại câu của mình, hoặc Thư ký xoá (`MSG322`), kể cả câu của Khách. Xoá hẳn cả
chữ lẫn âm thanh, ghi nhật ký kiểm toán.

### `PUT /api/speech-clips/{clipId}/exclusion` — `{ "excluded": true, "reason": "Leak" | "Other" }`

Chủ toạ hoặc Thư ký loại câu khỏi bản ghi (`200 MSG351`), hoặc đưa lại với `{ "excluded": false }`
(`200 MSG352`). Không xoá gì: câu vẫn nằm đó, chỉ ra khỏi bản ghi. Bấm lại khi câu đã ở trạng thái đó thì
không đổi và không ghi nhật ký. Người khác nhận `403 MSG353`; `reason` sai `400 MSG354`. Ghi nhật ký kiểm
toán `speech_clip.excluded` / `speech_clip.restored` kèm lý do.

### `GET /api/meetings/{meetingId}/speech-clips.txt`

Chủ toạ hoặc Thư ký lưu bản gỡ băng theo micro thành `.txt`, cùng dạng như trên; giờ mỗi dòng là giờ đồng
hồ trong phòng (UTC+7). **Câu đã loại khỏi bản ghi không có trong tệp**; câu mới chỉ bị đánh dấu lọt tiếng
thì vẫn có. `403 MSG355` / `MSG356` như tải bản ghi. Danh sách câu có `canExport`.

### Sự kiện hub `speechChanged`

`{ eventId, meetingId, changeType: "ClipAdded" | "ClipEdited" | "ClipDeleted", occurredAt }`,
gửi cho người trong danh sách cuộc họp. Không mang chữ: ai nhận thì đọc lại.

## Chưa làm

- Chữ chạy trong khi mic phòng đang ghi: eCab cũng đã bỏ, chữ có sau mỗi lần tắt mic (ADR-0041).

Chế độ "Máy phòng họp" cho họp kết hợp (ADR-0040 điểm 5) không làm: ADR-0061 giữ máy Thư ký ghi mic phòng, người trực
tuyến ghi theo micro của mình, và bản dự thảo đọc cả hai thành một dòng thời gian, bỏ tiếng loa phòng phát lại lời người
trực tuyến.

Ghi trộn cả cuộc gọi từ máy Thư ký (SCRUM-44, ADR-0030) đã bỏ theo ADR-0040: họp trực tuyến ghi theo micro từng
người.

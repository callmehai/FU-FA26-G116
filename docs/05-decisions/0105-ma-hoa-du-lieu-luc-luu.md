# ADR-0105: Mã hoá dữ liệu lúc lưu ở tầng ứng dụng — tệp tài liệu, bản ghi âm và các cột nội dung họp

- **Trạng thái:** Đề xuất
- **Ngày:** 2026-12-11
- **Người quyết định:** Lộc (SCRUM-291, SCRUM-292)
- **Liên quan:** [ADR-0027](0027-voice-id-co-dong-y.md) (giọng mẫu đã mã hoá bằng khoá riêng `VOICE_ID_KEY`, giữ nguyên),
  [ADR-0039](0039-luu-am-thanh-tung-cau-de-nghe-lai.md), [ADR-0047](0047-server-test-chay-staging-deploy-an-toan.md),
  [ADR-0094](0094-ban-nghe-nhe-cho-ban-ghi-wav.md)

## Bối cảnh

Server test lưu ba loại dữ liệu nhạy cảm dạng rõ: tệp tài liệu cuộc họp trong SeaweedFS, tệp âm thanh (bản ghi, bản nghe nhẹ,
câu nói theo micro) trên volume `App_Data/recordings`, và trong PostgreSQL nội dung dự thảo AI, nội dung biên bản, lý do trả lại,
kết quả biểu quyết (bộ đếm từng phương án, kết luận, ghi chú) và lựa chọn của từng người ở phiếu công khai. Bản `pg_dump` deploy
tự chụp vào `~/backups`, một snapshot Lightsail hay một volume bị chép ra là đọc được hết.

## Mô hình mối đe doạ

| Bảo vệ được | Không bảo vệ được |
|---|---|
| Bản `pg_dump`, snapshot máy, volume SeaweedFS hay thư mục bản ghi bị lộ **mà không kèm khoá** | Người có quyền root trên server đang chạy: khoá nằm trong biến môi trường của container app |
| Người đọc được database (DBeaver, quyền SQL) nhưng không có khoá: không đọc được nội dung, không ghép phiếu với người | Người đã đăng nhập và có quyền xem trong app: app giải mã cho họ như trước |
| Chép bản mã sang cột khác hoặc sang người chọn khác: giải mã thất bại (dữ liệu liên kết) | Sửa bit trong tệp âm thanh (AES-CTR không xác thực; xem bên dưới) |
| | Người **ghi** được database tráo hai giá trị trong cùng một cột (bộ đếm của hai phương án), hay thay bằng giá trị không mã hoá: app không phát hiện. Mục tiêu là chống đọc lộ, không chống sửa |
| | Bản sao tạo **trước** khi mã hoá: dump cũ trong `~/backups`, snapshot cũ, WAL chưa xoay vòng, đối tượng cũ SeaweedFS chưa thu dọn. Phải xoá hoặc dọn tay: [deploy/README.md](../../deploy/README.md) |

KMS/HSM, xoay khoá và mã hoá bản gỡ băng (`transcript_segments`) **ngoài phạm vi**. Bản gỡ băng không mã hoá theo quyết định
của Lộc ngày 11/12/2026: cần tìm, lọc theo người nói và sửa từng câu.

## Quyết định

### Khoá

1. Một khoá chính `Encryption:Key`: base64 của đúng 32 byte. Trên server là `ENCRYPTION_KEY` trong `deploy/.env`
   (`openssl rand -base64 32`, sinh một lần), compose truyền vào thành `Encryption__Key`. Không bao giờ nằm trong
   `appsettings*.json`, code hay repo (repo công khai).
2. Ngoài Development thiếu khoá thì app **từ chối khởi động** (cả `--encrypt-existing`). Development không cần cấu hình: khoá suy
   ra từ `Authentication:SigningKey` bằng HKDF-SHA256 với nhãn `trustcabinet/at-rest/development/v1`.
3. Mỗi loại dữ liệu một khoá con HKDF-SHA256, nhãn `trustcabinet/at-rest/<loại>/v1`: `documents`, `recordings`, `summaries`,
   `minutes`, `votes`. Mọi định dạng mang **mã phiên bản và mã khoá** (`1`), để sau này đổi thuật toán hoặc thêm khoá mà vẫn đọc
   được dữ liệu cũ.
4. Cất giữ: một bản trong trình quản lý mật khẩu do **hai người** giữ, không bao giờ để cạnh bản backup. GitHub secret không tính
   là một bản (không đọc lại được). Mất khoá là mất toàn bộ dữ liệu đã mã hoá: [deploy/README.md](../../deploy/README.md).

### Tệp tài liệu (SeaweedFS) — AES-256-GCM theo khối

`S3FileStorage` mã hoá khi ghi, giải mã khi đọc, nên service và endpoint không đổi:

- Đầu tệp 30 byte: dấu nhận dạng 8 byte `89 54 43 45 4E 43 0D 0A`, định dạng (`1`), mã khoá, cỡ khối (64 KiB), độ dài bản rõ,
  tiền tố nonce ngẫu nhiên 8 byte. Đầu tệp là dữ liệu liên kết của mọi khối.
- Mỗi khối 64 KiB một thẻ GCM 16 byte; nonce = tiền tố + số thứ tự khối. Cắt, đổi chỗ, nối thêm hay đổi độ dài đều bị phát hiện.
  Tệp rỗng vẫn có một khối được xác thực.
- `ByteSize`, `ContentSha256` và `Content-Length` trả trình duyệt vẫn là của **bản rõ**; hạn mức kho tính theo bản rõ.
- Tệp không có dấu nhận dạng là tệp cũ: đọc nguyên trạng.

### Tệp âm thanh (đĩa) — AES-256-CTR, đọc ghi ở mọi vị trí

Bản ghi, bản nghe nhẹ (ADR-0094) và câu nói theo micro (ADR-0039) được ghi nối từng phần, ghi đè đầu WAV, cắt đuôi, và phát bằng
`Range`. `CtrFileStream` là luồng mã hoá trong suốt có seek/ghi/cắt:

- Đầu tệp 26 byte: cùng dấu nhận dạng, định dạng (`2`), mã khoá, IV ngẫu nhiên 16 byte cho mỗi tệp.
- Vùng trống khi ghi hoặc nới tệp quá cuối được ghi bằng số 0 đã mã hoá, để đọc ra số 0 như tệp thường.
- CTR **không xác thực**: lật một bit trên đĩa lật đúng bit đó của âm thanh. Mục tiêu ở đây là bản chép không nghe được; tính
  toàn vẹn của bản ghi đã có `ByteSize` và nhật ký kiểm toán. Ghi đè cùng vị trí (đầu WAV, một phần gửi lại) dùng lại dòng khoá ở
  đúng vị trí đó, với nội dung giống hoặc gần giống: chấp nhận.
- Tệp không có dấu nhận dạng là tệp cũ: đọc và ghi nối nguyên trạng tới khi `--encrypt-existing` mã hoá nó.
- ffmpeg đọc qua ống: bản m4a/mp4 có `moov` ở cuối không đọc được qua ống, nên được chép tạm ra tệp rõ trong thư mục tạm rồi xoá
  ngay sau khi chuyển. Bản sao rõ tạm thời khi tải m4a và khi đóng watermark tài liệu là giới hạn đã biết.

### Cột trong PostgreSQL — `enc:v1:<base64>`

- AES-256-GCM, nội dung `mã khoá | nonce 12 byte | bản mã | thẻ 16 byte`; dữ liệu liên kết là nhãn `bảng.cột`, nên chép sang cột
  khác là không giải mã được. Giá trị không có tiền tố `enc:v1:` là dữ liệu cũ, đọc nguyên trạng.
- GCM giữ nguyên độ dài, nên giá trị lấy từ một danh sách ngắn được chèn cho cùng độ dài trước khi mã hoá: bộ đếm 10 chữ số, kết
  luận 16 ký tự. Không chèn thì độ dài bản mã đủ cho biết kết luận, và phương án nào của phiếu kín vừa từ 9 lên 10 phiếu. Độ dài
  của văn bản (biên bản, dự thảo, ghi chú) vẫn lộ: chấp nhận.
- Bảy cột: `meeting_summaries.content`, `meeting_minutes.content`, `meeting_minutes.rejection_reason`, `voting_sessions.conclusion`,
  `voting_sessions.conclusion_note`, `voting_options.ballot_count`, `vote_choices.voting_option`. Mọi cột đổi sang `text` (độ dài do
  service kiểm, như MinutesLimits). Cấu hình đánh dấu bằng annotation `TrustCabinet:EncryptedAtRest`; `DatabaseModelTests` liệt kê
  đúng bảy cột, nên thêm hay bỏ một cột là một dòng sửa nhìn thấy được.
- **Lựa chọn ở phiếu công khai:** `vote_choices.voting_option_id` thay bằng `voting_option` mã hoá, dữ liệu liên kết là
  `phiên + người chọn`; bỏ khoá ngoại và hai index tới `voting_options`. Service đã kiểm phương án thuộc phiên trước khi ghi.
  DbContext tự niêm phong khi lưu và tự mở khi đọc, nên `VoteChoice.VotingOptionId` dùng như cũ.
- **Kiểm phiếu:** mỗi phiếu khoá mọi phương án của phiên (`FOR UPDATE`), giải mã, cộng, rồi ghi lại **mọi** phương án với nonce
  mới trong cùng giao dịch, không đổi `updated_at`. Phiếu kín vẫn giữ tính chất của BR-096/097: mọi dòng cùng đổi, cùng `xmin`.
- Cột không tìm, lọc, sắp xếp hay cộng được bằng SQL nữa; các truy vấn hiện có chỉ đọc ra rồi tính trong bộ nhớ.

### Dữ liệu đã có — `--encrypt-existing`

`dotnet TrustCabinet.Web.dll --encrypt-existing` chạy một lần sau khi bản mã hoá **đã chạy ổn**:

- Cột: theo từng lô 500 dòng, chỉ ghi khi giá trị vẫn là giá trị vừa đọc, qua đúng value converter của cột nên bộ đếm và kết
  luận cũ cũng được chèn cho cùng độ dài. Tài liệu: một lần `PUT` thay cả đối tượng; đối tượng bị
  dọn đúng lúc đang ghi thì xoá lại. Bản ghi: chép mã hoá ra tệp `.encrypting` bên cạnh, kiểm lại độ dài và giờ sửa, rồi đổi tên
  đè lên tệp gốc, giữ giờ sửa (bản nghe nhẹ và việc dọn tệp mồ côi dựa vào nó). Tệp vừa ghi trong một giờ qua (lượt đang ghi) để
  lần sau.
- Cuối cùng `VACUUM FULL` các bảng có cột mã hoá: `UPDATE` để lại dòng cũ dạng rõ trong tệp của bảng, và với bảng nhỏ chỗ đó có
  thể không bao giờ được ghi đè. Mỗi bảng bị khoá trong chốc lát. Trước đó chờ các giao dịch mở từ trước kết thúc (tối đa 2 phút,
  quá thì báo lỗi để chạy lại), vì `VACUUM FULL` giữ lại dòng cũ mà một giao dịch đang mở còn thấy.
- Tệp `.encrypting` do một lần chạy bị ngắt để lại thì lần chạy sau xoá khi đã quá một giờ; chưa quá thì tính là chưa xong.
- Dừng giữa chừng và chạy lại được; cái đã mã hoá thì bỏ qua. Mã thoát `0` là xong, `3` là còn tệp để lần sau, `1` là lỗi.
- Workflow deploy chạy nó sau bước Kiểm tra, tới khi một lần xong hết; không đạt thì cảnh báo, không quay lại bản cũ.

## Hệ quả

- **Không quay lại được bản trước ADR này** khi đã có dữ liệu mã hoá: bản cũ không đọc được cột `enc:v1:`, tệp có dấu nhận dạng,
  và migration đổi cột `vote_choices`/`voting_options` khiến bản cũ lỗi ngay. Quay lại là khôi phục `pg_dump` **và** volume
  chụp trước deploy. Ghi trong [deploy/README.md](../../deploy/README.md).
- Migration `EncryptMeetingDataAtRest` không chỉ thêm như ADR-0047 giả định: bản cũ không ghi phiếu được trên schema mới, cả trong
  lúc migrate lẫn sau khi workflow quay lại. Vì vậy migration mang chữ `deploy: not-additive`, và workflow deploy dừng app từ trước
  lúc backup tới khi bản mới lên; migrate lỗi hay *Kiểm tra* đỏ thì tự khôi phục backup đó rồi mới chạy bản cũ. Đây là ngoại lệ của
  quy tắc "workflow không tự khôi phục database" trong ADR-0047, chỉ cho migration mang chữ này: app đã dừng trước lúc backup nên
  không mất dữ liệu của bản cũ, và database bị thay được chụp lại trước. Cách khác là thêm cột mới, chép sang, bỏ cột cũ ở PR
  sau; không chọn vì cột cũ giữ nguyên giá trị dạng rõ tới lúc bỏ, và phiếu bỏ ở bản mới không có trong cột cũ khi quay lại.
- Bỏ khoá ngoại từ `vote_choices` tới `voting_options` nên database không còn chặn xoá một phương án đã có phiếu. Service chỉ cho bớt
  phương án khi phiên còn là bản nháp, lúc chưa ai bỏ phiếu được (BR-088); có test giữ điều đó.
- Đổi khoá chưa hỗ trợ; định dạng đã chừa mã khoá cho việc đó.
- Đo trên máy dev (11/12/2026, bản ghi WAV 3 giờ, 345 MB, Release): đọc hết 201 ms (tệp rõ 97 ms); tua tới một chỗ ngẫu
  nhiên rồi đọc 256 KB: trung vị 0,29 ms, p95 1,2 ms (tệp rõ 0,07 / 0,17 ms); ghi hết 992 ms (tệp rõ 445 ms). Người nghe không
  thấy khác: mạng chậm hơn nhiều bậc.

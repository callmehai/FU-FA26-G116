# ADR-0094: Bản ghi WAV được nghe từ một bản MP3 nhẹ làm sẵn

- **Trạng thái:** Đề xuất — Hải 29/11/2026
- **Ngày:** 2026-11-29
- **Người quyết định:** Hải (PO)
- **Liên quan:** [ADR-0069](0069-ban-ghi-tong-hop-hop-truc-tuyen-tai-mp3.md) (tải MP3 chuyển ngay khi gửi, không giữ bản
  thứ hai; ADR này thay phần đó cho việc nghe), [ADR-0067](0067-don-du-lieu-dinh-ky.md) (dọn tệp mồ côi),
  [ADR-0041](0041-mic-phong-ghi-tung-luot.md) (mic phòng ghi WAV 16 kHz).

## Bối cảnh

Buổi thử 29/11/2026: mỗi lần bấm ▶ cạnh tên người nói trong bản gỡ băng, player chờ khoảng 5 giây mới phát. Đo:

- server đọc 4 MB của tệp đó trong 0,14 giây: server không chậm;
- đường mạng từ máy nhóm tới server lúc đó khoảng 100–130 KB/s (cả tệp JS lẫn âm thanh);
- bản ghi mic phòng và bản tổng hợp lưu dạng WAV 16 kHz mono 16 bit, **32 KB mỗi giây**. Mỗi lần tua tới một câu, trình
  duyệt phải tải trước vài giây âm thanh (vài trăm KB) mới phát.

ADR-0069 chọn chuyển sang MP3 ngay khi tải xuống để không giữ bản thứ hai của giọng nói. Cách đó không dùng được cho
nghe: tệp ffmpeg đang tạo ra không có độ dài, không tua được (`Range`).

## Quyết định

1. Bản ghi lưu dạng WAV được nghe từ một bản MP3 mono **32 kbit/s** (`Recordings:PlaybackKbps`), CBR, nhỏ hơn khoảng 8 lần
   (4 KB mỗi giây). Đo trên máy dev: 10 phút WAV 19,2 MB ra 2,4 MB trong khoảng 1 giây. Tệp đã nén (mp3, m4a, webm, ogg)
   nghe như cũ.
2. Bản nhẹ nằm cùng volume với tệp gốc, tại `playback/<đường dẫn tệp gốc>.mp3`. Nó **đi theo tệp gốc**:
   - xoá tệp gốc (người dùng xoá, hết hạn lưu trữ, tệp được thay khi thêm hay xoá lượt) là xoá luôn bản nhẹ, trong cùng
     lệnh `Delete` của kho;
   - job dọn tệp mồ côi (ADR-0067) chỉ thấy bản nhẹ khi tệp gốc của nó không còn, lúc đó nó không được dòng nào trỏ tới
     nên bị xoá;
   - tệp gốc bị ghi đè tại chỗ sau khi có bản nhẹ (bản tổng hợp dựng lại) thì bản nhẹ cũ coi như không có.
   Vì vậy không có bản giọng nói nào sống lâu hơn, hoặc còn lại sau khi xoá, chỉ vì có bản nhẹ.
3. Bản nhẹ được làm khi có người mở bản ghi để nghe: `GET /playback` thấy chưa có thì xếp vào hàng (trong bộ nhớ) và trả
   `preparing: true` kèm link tệp gốc. `PlaybackCopyWorker` làm từng bản một, ffmpeg không bao giờ chạy trong một request.
   Bản ghi cũ được làm dần theo lần mở đầu tiên, không cần chạy bù. Server khởi động lại thì hàng mất, bản nào chưa làm
   được xếp lại ở lần mở sau.
4. Bản đã có: link thêm `&copy=1`, `/audio` trả MP3 có `Range`. FE hỏi lại mỗi 5 giây khi `preparing`, rồi chuyển player
   sang link mới, giữ chỗ đang nghe.
5. Làm hỏng (ffmpeg thiếu, tệp hỏng): ghi log, nghe tệp gốc, một giờ sau mới thử lại.

Tải xuống vẫn theo ADR-0069 (MP3 64 kbit/s chuyển ngay khi gửi).

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Chuyển MP3 ngay khi phát (như tải) | Không giữ bản thứ hai | Không có độ dài, không tua được | Tua là việc chính khi nghe lại bản gỡ băng |
| Cho trình duyệt cache (`Cache-Control: private, max-age`) | Sửa một dòng | Lần đầu nghe mỗi đoạn vẫn chậm; link đổi chữ ký mỗi lần mở nên cache ít trúng | Không chữa gốc |
| Lưu thẳng mic phòng dạng nén | Một tệp | Đổi cả đường thu, ghép lượt, cắt lượt và gỡ băng đang dựa trên WAV 16 kHz | Quá rộng |
| Làm bản nhẹ ngay khi lưu lượt, tải lên, dựng bản tổng hợp | Lần mở đầu đã nhanh | Phải móc vào ba luồng lưu; vẫn phải làm bù bản cũ | Để sau nếu lần mở đầu vẫn bị phàn nàn |
| Thêm cột đường dẫn bản nhẹ vào `recordings` | Job dọn thấy trực tiếp | Cần migration; tệp gốc đổi đường dẫn là phải sửa cột | Đường dẫn suy ra từ tệp gốc là đủ |

## Hệ quả

- Lần đầu mở một bản ghi WAV vẫn phát từ tệp gốc trong vài giây tới vài chục giây (server nén một giờ WAV trong vài giây),
  sau đó player tự chuyển sang bản nhẹ. Từ đó mỗi lần bấm ▶ chỉ cần tải khoảng 4 KB mỗi giây âm thanh.
- Volume bản ghi tăng khoảng 1/8 dung lượng WAV (đo 29/11: 1,2 GB bản ghi, thêm khoảng 150 MB).
- Giờ trong bản gỡ băng vẫn khớp: MP3 CBR tua theo byte chính xác. Độ trễ đầu của bộ mã hoá (khoảng 0,1 giây) không
  đáng kể khi nghe một câu.
- Nghĩa vụ xoá theo Luật 91/2025 không đổi: bản nhẹ bị xoá cùng lúc, cùng lệnh với tệp gốc.

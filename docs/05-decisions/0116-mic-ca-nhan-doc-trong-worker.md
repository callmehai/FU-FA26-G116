# ADR-0116: Mic cá nhân cũng đọc từng khung trong một Worker, như mic phòng

- **Trạng thái:** Đề xuất — Hải 22/12/2026
- **Ngày:** 2026-12-22
- **Người quyết định:** Hải
- **Thêm vào:** [ADR-0091](0091-mic-phong-doc-tung-khung-trong-worker.md) (mic phòng đọc trong Worker). ADR đó để ngỏ
  "mic cá nhân chuyển sang cách này sau, khi có người báo"; ADR này là lần báo đó.

## Bối cảnh

Buổi họp nhóm 22/12/2026 (cuộc họp trực tuyến, cả nhóm ngồi chung phòng), câu ghi từ mic cá nhân của Quang Huy nghe
"nổ". Huy dùng mic có sẵn của laptop, không cắm mic ngoài. Đo một câu 31,8 giây của Huy:

- 255 điểm gãy, tức 80 điểm mỗi 10 giây, ngang cơn nặng của mic phòng ngày 29/11 (52–93 mỗi 10 giây).
- 252/255 điểm rơi **đúng lưới 10 ms** của câu, và 98% khoảng cách giữa hai điểm là bội số của 10 ms: trình duyệt bỏ
  nguyên khung 10 ms.
- Đỉnh 4656 trên 32767: không phải tiếng to bị cắt đỉnh. Dạng sóng lưu trong DB của cả buổi cũng không có mẫu nào chạm
  trần.

Mic cá nhân (`speech/useMicCapture.ts`) vẫn đọc mic qua `AudioContext` → worklet `speech-tap` ngay trong tab phòng họp,
đúng đường mà ADR-0091 đã chứng minh làm rơi khung khi tab nặng (gửi, nhận và vẽ video của cuộc gọi).

## Quyết định

1. Phần đọc mic trong Worker của ADR-0091 tách khỏi `recordings/roomMic.ts` thành `recordings/micWorkerReader.ts`
   (`readMicInWorker`), dùng chung cho mic phòng và mic cá nhân. Worker giữ nguyên (`recordings/roomMicReader.worker.ts`).
2. Mic cá nhân thử đọc trong Worker trước. Trình duyệt không có `MediaStreamTrackProcessor` (Safari, Firefox) hoặc
   Worker không đưa khung đầu trong 3 giây thì quay về `AudioContext` + worklet như cũ, kèm cách đánh thức `AudioContext`
   trên iPhone.
3. Worker đọc trên một bản `clone()` của track: dừng đọc không đụng vào mic. Mic vẫn mở bằng cùng cách xử lý
   (`MIC_PROCESSING`) để trình duyệt dùng chung một lần thu với cuộc gọi (SCRUM-283).
4. Âm thanh trình duyệt đã bỏ trước khi tới app được ghi vào console:
   `[mic cá nhân] trình duyệt bỏ mất âm thanh: N lần, tổng M ms`, tối đa 5 giây một lần.
5. Worker mất mic sau khi đã chạy (rút mic, trình duyệt thu lại): bộ ghi dừng, báo "Micro đã bị ngắt."

Cắt câu, gửi câu, lưu câu chờ trên máy, server: không đổi.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Giữ `AudioContext`, đặt `latencyHint: 'playback'` | Sửa một dòng | Vẫn hai đồng hồ (mic và loa), vẫn chung luồng với tab nặng | ADR-0091 đã loại |
| Chép riêng phần đọc Worker vào mic cá nhân | Không đụng mic phòng | Hai bản code giống nhau, sửa một quên một | Dùng chung một module |
| Mic cá nhân ghi bằng `MediaRecorder` | Không qua `AudioContext` | Ra WebM/Opus, phải cắt câu ở chỗ khác | Đổi cả đường cắt câu |

## Hệ quả

- Chrome, Edge, Opera: mic cá nhân không còn qua `AudioContext` của tab phòng họp. Kiểm tra bằng một buổi họp 10–15 phút
  có người dùng mic laptop, đo lại số điểm gãy mỗi 10 giây trên câu ghi.
- Safari (iPhone, Mac) và Firefox vẫn đi đường cũ, vẫn có thể rơi khung khi máy nặng.
- Mỗi người bật mic cá nhân thêm một Worker và một bản sao track. Tốn rất ít, nhưng máy vừa làm mic phòng vừa bật mic cá
  nhân sẽ có hai Worker.
- Nếu console vẫn hiện dòng `trình duyệt bỏ mất âm thanh`, Chrome bỏ khung ngay ở khâu thu (máy quá tải hoặc khử vọng),
  không phải ở app: Worker chỉ thấy và đếm được, không lấy lại được. Khi đó người trực tuyến cũng nghe lách tách.

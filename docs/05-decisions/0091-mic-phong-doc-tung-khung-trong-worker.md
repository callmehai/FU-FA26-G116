# ADR-0091: Mic phòng đọc từng khung của mic trong một Worker, không qua AudioContext

- **Trạng thái:** Đề xuất — Hải 29/11/2026
- **Ngày:** 2026-11-29
- **Người quyết định:** Hải (PO)
- **Liên quan:** [ADR-0072](0072-hop-ket-hop-mot-cong-tac-mic-phong.md) và
  [ADR-0085](0085-hop-ket-hop-mic-cuoc-goi-la-mic-phong.md) (họp kết hợp: mic phòng nằm trong phòng họp trực tuyến),
  [ADR-0090](0090-tat-tu-tang-am-luong-moi-mic.md) (tắt AGC; ADR này ghi lại phần ADR-0090 đoán sai). Ticket SCRUM-283.

## Bối cảnh

Sau khi tắt AGC (ADR-0090), nhóm họp thử kết hợp ngày 29/11 (17:31, Thư ký Quang Huy, mic Takstar BM-630USB, cả nhóm
ngồi chung phòng) vẫn nghe "nổ" từ phút 4:50 của bản ghi. Đo lại bản ghi:

- Tiếng nổ là những **cơn lách tách**: 52–93 điểm gãy mỗi 10 giây trong cơn (4:50–6:00, 8:10–9:30), 0–7 ngoài cơn. Lúc
  đó mọi người nói bình thường, đỉnh chỉ 13000–20000 trên 32767: không phải tiếng to bị cắt đỉnh.
- 431/456 điểm gãy trong đoạn 4:52–5:58 rơi **đúng lưới 10 ms** của bản ghi, cách nhau bội số của 10 ms. Ở mỗi điểm,
  dạng sóng nhảy cụt (ví dụ −3271 → +2571 trong một mẫu): cả một khung 10 ms âm thanh bị bỏ hoặc chèn. 10 ms là khung
  Chrome thu mic; worklet của app chạy khối 128 mẫu, không khớp lưới đó.
- Đo 12 bản ghi mic phòng: họp trực tiếp (21/11, 28/11) và họp kết hợp trước khi gộp mic (21/11, 22/11) **không có cơn
  nào**; họp kết hợp từ 23/11 có, nặng nhất là 29/11 (9%, 22%, 28% thời lượng).

Từ ADR-0072, trong họp kết hợp bộ ghi mic phòng chạy trong tab phòng họp: track mic vừa được LiveKit gửi đi, vừa đi qua
`AudioContext` → worklet `speech-tap` → trang. `AudioContext` chạy theo đồng hồ của **loa**, mic USB theo đồng hồ của
**chính nó**; Chrome chuyển giữa hai đồng hồ qua một bộ đệm và bỏ hoặc chèn khung khi bộ đệm cạn hoặc tràn, càng dễ khi
tab đang nặng (video, cuộc gọi). Trước khi gộp, bộ ghi nằm ở tab trang cuộc họp nhẹ hơn nhiều.

**Phần ADR-0090 đoán sai:** trên máy Huy, thanh Level của Windows không bao giờ tự nhảy, kể cả với code cũ; mức tiếng
lượt 17:31 (AGC tắt, Level như cũ) gần bằng lượt 16:14 (AGC bật). AGC không phải nguyên nhân tiếng nổ. Riêng **vỡ tiếng
khi nói sát mic** (Khánh thử, 271 mẫu chạm 32767) là một chuyện khác: Level quá cao so với một mic boundary rất nhạy, chỉnh
trên máy, không phải lỗi app. Quyết định tắt AGC của ADR-0090 vẫn giữ: không hại gì, bản gỡ băng không đổi.

## Quyết định

Mic phòng (`recordings/roomMic.ts`) đọc mic bằng `MediaStreamTrackProcessor` trong một Worker
(`recordings/roomMicReader.worker.ts`), không qua `AudioContext`:

1. Trang tạo `MediaStreamTrackProcessor` trên một bản `clone()` của track mic, chuyển `readable` sang Worker.
2. Worker đọc từng `AudioData` (10 ms), chép kênh đầu thành số thực ở tần số của mic, gom thành khối 2048 mẫu gửi về
   trang. Trang hạ xuống 16 kHz (`Resampler`) và ghi vào lượt như trước: `TakeRoller`, `RoomTape`, server không đổi.
3. Mỗi khung mang dấu thời gian của bộ thu. Khung đến trễ hơn khung trước một khung trở lên là âm thanh trình duyệt đã
   bỏ trước khi tới app (`captureGaps.ts`): Worker đếm và trang ghi vào console
   (`[mic phòng] trình duyệt bỏ mất âm thanh: N lần, tổng M ms`), tối đa 5 giây một lần.
4. Trình duyệt không có `MediaStreamTrackProcessor` trên trang (Safari, Firefox), hoặc Worker không đưa khung đầu tiên
   trong 3 giây, thì quay về đường cũ (`AudioContext` + worklet). Chrome, Edge, Opera có.

Track gửi vào cuộc gọi (bản `clone()` của ADR-0072) và mic cá nhân (`useMicCapture`) giữ nguyên.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Giữ `AudioContext`, đặt `latencyHint: 'playback'` | Sửa một dòng | Bộ đệm lớn hơn chỉ đẩy lúc bỏ khung ra xa, vẫn hai đồng hồ, vẫn chung luồng với tab nặng | Không chữa gốc |
| Đọc `MediaStreamTrackProcessor` ngay trên trang | Không cần Worker | Trang bận (giao diện cuộc gọi) thì bộ đọc chậm, trình duyệt bỏ khung cũ | Đúng cái đang muốn tránh |
| Tắt khử vọng của mic phòng | Bớt một khâu xử lý | Người trực tuyến nói qua loa phòng sẽ vọng lại; chưa chứng minh khử vọng là thủ phạm | Để làm nếu Worker vẫn báo bỏ khung |
| Ghi bằng `MediaRecorder` | Không qua `AudioContext` | Ra WebM/Opus, server đang nhận WAV 16 kHz từng phần | Đổi cả đường lên server |

## Hệ quả

- Họp kết hợp trên Chrome, Edge, Opera: mic phòng không còn qua `AudioContext` của tab phòng họp. Kiểm tra bằng một buổi
  họp kết hợp 10–15 phút, đo lại số điểm gãy mỗi 10 giây trên bản ghi.
- Nếu bản ghi vẫn lách tách và console hiện dòng `trình duyệt bỏ mất âm thanh`, Chrome bỏ khung ngay ở khâu thu (máy quá
  tải hoặc khử vọng), không phải ở app. Bước tiếp: xem CPU của tab phòng họp, thử tắt camera, rồi thử tắt khử vọng của mic
  phòng. Lúc đó người trực tuyến cũng nghe lách tách, vì LiveKit gửi cùng track.
- Nếu bản ghi hết lách tách, mic cá nhân (`useMicCapture`) dùng cùng kiểu `AudioContext` có thể chuyển sang cách này sau,
  khi có người báo.

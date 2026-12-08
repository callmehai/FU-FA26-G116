# ADR-0090: Tắt tự tăng âm lượng (AGC) trên mọi mic, kể cả mic phòng

- **Trạng thái:** Chấp nhận — Hải 29/11/2026; phần mic phòng và giọng mẫu thay thế bởi [ADR-0092](0092-bat-lai-tu-tang-am-luong-mic-phong.md)
- **Ngày:** 2026-11-29
- **Người quyết định:** Hải (PO)
- **Liên quan:** [ADR-0029](0029-ghi-am-theo-micro-tung-nguoi.md) (micro từng người đã tắt AGC),
  [ADR-0041](0041-mic-phong-ghi-tung-luot.md) (mic phòng ghi từng lượt),
  [ADR-0072](0072-hop-ket-hop-mot-cong-tac-mic-phong.md) và
  [ADR-0085](0085-hop-ket-hop-mic-cuoc-goi-la-mic-phong.md) (họp kết hợp: mic cuộc gọi của Thư ký là mic phòng). Ticket
  SCRUM-283.

## Bối cảnh

SCRUM-283 (Trường Huy báo 28/11): họp trên hệ thống thì mic bị nổ, vỡ tiếng trên một số máy, dù cùng mic đó ghi âm
ngoài hệ thống thì không. Bản sửa đầu (PR #576, Lộc) tắt AGC cho mic của cuộc gọi và mic xem trước ở sảnh chờ, để hai
lần mở cùng một mic (LiveKit và luồng nhận dạng) dùng chung một cách xử lý. Bản sửa đó không đụng tới mic phòng: mic
phòng vẫn mở với `autoGainControl: true`, cố ý để kéo tiếng người ngồi cuối bàn lên.

Cuộc họp thử "Họp kết hợp sau fix LiveKit 29/11" (16:12, đã có bản sửa đầu) vẫn nổ. Trong buổi đó, tiếng duy nhất đi
vào cuộc gọi là mic phòng của Thư ký: không ai bật mic riêng (bản ghi trực tiếp không có câu nào). Theo ADR-0072/0085,
phòng họp gửi một bản `clone()` của track mic phòng bằng `publishTrack`, không qua `audioCaptureDefaults`, nên người
trực tuyến nghe đúng tiếng mic phòng đã qua AGC.

Đo 13 lượt mic phòng trên server (21/11 → 29/11): không lượt nào bị cắt đỉnh trong file số (biên độ giảm đều, không dồn
ở 32767), nhưng lượt nào cũng có những đoạn 20 ms rất to và bị nén dẹt (đỉnh/RMS ≈ 1,8–2,5, tiếng nói thường 3–5): 3–22
đoạn mỗi phút. Có cả ở họp trực tiếp (không qua LiveKit) và ở lượt trước ngày gộp mic (21/11), và không giảm sau bản sửa
đầu (14 đoạn mỗi phút). Đây là dấu hiệu tiếng bị quá tải trước khi thành số, khớp với cách AGC của Chrome làm việc.

Trên Windows và macOS, AGC của Chrome và Edge chỉnh **mức mic của hệ điều hành** (thanh Level), tức gain của preamp,
trước khi tiếng thành số:

- lúc im lặng hay người ngồi xa nói nhỏ, nó vặn mức lên; người ngồi gần nói to ngay sau đó thì preamp quá tải trước khi
  AGC kịp hạ xuống. Tiếng đã vỡ ở preamp thì không xử lý số nào sửa lại được;
- mic của nhóm là **Takstar BM-630USB**: mic boundary đa hướng đặt trên bàn, có sẵn chip USB sound card, độ nhạy cao
  (khoảng −25 dB, 56 mV/Pa; bản XLR BM-630 chỉ −36 dB), không có núm gain trên mic, chỉ có nút mute cảm ứng. Gain duy
  nhất là thanh Level của hệ điều hành. Với mic USB, thanh này chỉnh gain trong chip của mic, nên AGC của Chrome vặn
  thẳng vào preamp của một mic vốn đã rất nhạy, lại đặt sát mặt bàn. Mic thu được khoảng 2 m quanh bàn, nên kéo tiếng
  người ngồi xa không cần tới AGC;
- mức đã bị vặn thì giữ nguyên sau khi tắt mic, nên máy nổ, máy không tuỳ lịch sử của từng máy.

Họp lâu, nhiều người ở nhiều khoảng cách là lúc mức âm đổi nhiều nhất, đúng như mô tả "nói lâu, nhiều người nói là nổ".

## Quyết định

Mọi mic ứng dụng mở đều tắt AGC, dùng chung một bộ xử lý `MIC_PROCESSING` (`frontend/src/lib/micProcessing.ts`):
`echoCancellation: true`, `noiseSuppression: true`, `autoGainControl: false`, `channelCount: 1`.

- Mic phòng (`recordings/roomMic.ts`): thay `autoGainControl: true`. Áp dụng cả họp trực tiếp lẫn họp kết hợp, nên bản sao
  gửi vào cuộc gọi cũng không còn AGC.
- Ghi âm trên trang cuộc họp (`recordings/useRecorder.ts`): như trên.
- Mic cuộc gọi (`CALL_MIC`) và luồng nhận dạng (`useMicCapture`) giữ như bản sửa đầu, chỉ đổi tên hằng
  `PERSONAL_MIC` → `MIC_PROCESSING`, chuyển sang `lib/` vì không còn riêng cho mic cá nhân.

Không thêm công tắc bật lại AGC.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Giữ AGC cho mic phòng | Người ngồi cuối bàn to hơn khi nghe trực tuyến | Chính là chỗ còn nổ sau bản sửa đầu | Lỗi vẫn còn |
| Thêm công tắc AGC cho Thư ký | Mic laptop yếu bật lên được | Thêm một lựa chọn khó hiểu, bật nhầm là nổ lại | Không đáng so với lợi |
| Tắt AGC, tự tăng âm bằng `GainNode` + limiter trong trình duyệt | Không đụng preamp, vẫn kéo tiếng xa lên | Thêm khâu xử lý âm thanh phải chỉnh và test | Để sau, nếu người trực tuyến thấy phòng nhỏ quá |

## Hệ quả

- Chrome không còn chỉnh mức mic của hệ điều hành khi mở TrustCabinet. Máy đã bị vặn mức từ trước vẫn giữ mức đó: nếu
  còn nổ, hạ Level của mic trong Sound settings (BM-630USB rất nhạy: thử từ khoảng 50%, nói to sát mic mà không vỡ là
  được), tắt Boost và Enhancements nếu có.
- Người ngồi xa mic phòng nhỏ hơn với người nghe trực tuyến, nhất là khi dùng mic tích hợp của laptop. Bản gỡ băng không
  bị ảnh hưởng: worker tự cân mức lượt mic phòng (tăng tối đa 30 dB, `LEVEL_MAX_GAIN_DB`) trước khi chuyển chữ.
- Kiểm tra trên đúng máy từng nổ: bật mic phòng, xem thanh Level trong Sound settings không còn tự nhảy, nghe lại phía
  người trực tuyến và file ghi.

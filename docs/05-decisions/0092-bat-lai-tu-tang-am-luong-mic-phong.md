# ADR-0092: Bật lại tự tăng âm lượng (AGC) cho mic phòng và giọng mẫu, mic cá nhân vẫn tắt

- **Trạng thái:** Đề xuất — Hải 29/11/2026
- **Ngày:** 2026-11-29
- **Người quyết định:** Hải (PO), theo đề nghị của Lộc
- **Liên quan:** [ADR-0090](0090-tat-tu-tang-am-luong-moi-mic.md) (tắt AGC trên mọi mic; ADR này thay phần mic phòng),
  [ADR-0091](0091-mic-phong-doc-tung-khung-trong-worker.md) (nguyên nhân thật của tiếng nổ),
  [ADR-0029](0029-ghi-am-theo-micro-tung-nguoi.md) (mic từng người tắt AGC),
  [ADR-0041](0041-mic-phong-ghi-tung-luot.md), [ADR-0072](0072-hop-ket-hop-mot-cong-tac-mic-phong.md). Ticket SCRUM-283.

## Bối cảnh

ADR-0090 tắt AGC trên mọi mic vì cho rằng AGC của Chrome vặn thanh Level của hệ điều hành và làm quá tải mic Takstar
BM-630USB. ADR-0091 chỉ ra nguyên nhân thật: Chrome bỏ cả khung 10 ms khi app đọc mic phòng qua `AudioContext` trong tab
phòng họp. Sau khi đổi sang đọc trong Worker (PR #578), buổi thử trên máy Khánh không còn lách tách.

Đo trên các bản ghi 29/11:

- Máy Quang Huy: lượt 16:14 (AGC bật) mức trung bình 2954, lượt 17:31 (AGC tắt, Level như cũ) 2625, chênh khoảng 1 dB.
  Thanh Level của Windows không lần nào tự nhảy. AGC không làm hại gì ở đây.
- Lượt thử để Level 60 (AGC tắt) nhỏ hẳn, tách giọng kém đi; nhóm phải để lại 100. Không có AGC thì mức tiếng phụ thuộc
  hoàn toàn vào việc chỉnh tay trên từng máy.
- Từ 21/11 tới chiều 29/11, mọi lượt mic phòng đều thu với AGC bật. Giọng mẫu Voice ID cũng thu với AGC bật
  (`VoiceEnrol` → `useRecorder.openMic`) cho tới PR #577. Đổi cách thu giữa chừng làm giọng mẫu và bản ghi lệch nhau
  mà không được gì.

Lộc hỏi: đã biết lỗi không phải AGC thì có nên bật lại, vì lúc thu vốn có nó.

## Quyết định

Tách hai bộ xử lý trong `frontend/src/lib/micProcessing.ts`:

| Hằng | Dùng cho | AGC |
|---|---|---|
| `MIC_PROCESSING` | mic cuộc gọi (`CALL_MIC`, kể cả mic xem trước ở sảnh chờ), luồng nhận dạng mic cá nhân (`useMicCapture`) | tắt |
| `ROOM_MIC_PROCESSING` | mic phòng (`recordings/roomMic.ts`), kể cả bản `clone()` gửi vào cuộc gọi của họp kết hợp; thu giọng mẫu (`recordings/useRecorder.ts`) | **bật** |

Hai bộ chỉ khác `autoGainControl`; khử vọng, lọc ồn, một kênh giữ nguyên.

Mic cá nhân vẫn tắt AGC theo lý do của ADR-0029, không liên quan SCRUM-283: AGC kéo mic của người nói nhỏ lên ngang tiếng
người ngồi cạnh mà mic đó nghe lọt, làm câu của người khác ghi vào tên mình.

Phần còn lại của ADR-0090 (mic cuộc gọi tắt AGC, một bộ xử lý chung cho hai lần mở cùng một mic cá nhân) giữ nguyên.
ADR-0091 giữ nguyên, trừ câu "Quyết định tắt AGC của ADR-0090 vẫn giữ" ở phần mic phòng.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Giữ AGC tắt cho mọi mic (ADR-0090) | Không đổi gì thêm | Mức mic phòng phụ thuộc chỉnh tay; lệch với giọng mẫu và 3 tuần bản ghi; lý do tắt đã được chứng minh sai | Không còn lý do |
| Bật AGC cho mọi mic | Một bộ xử lý | Mic cá nhân nghe lọt người bên cạnh (ADR-0029) | Lý do của ADR-0029 vẫn đúng |
| Thêm công tắc AGC cho Thư ký | Mỗi phòng tự chọn | Thêm một lựa chọn khó hiểu | Như ADR-0090 |

## Hệ quả

- Người ngồi xa mic phòng lại được kéo lên, với cả người nghe trực tuyến của họp kết hợp.
- Trên Windows và macOS, Chrome có thể chỉnh thanh Level của mic khi mic phòng đang mở. Nếu một máy thấy Level tự nhảy
  rồi vỡ tiếng, đó là trường hợp ADR-0090 lo; khi đó ghi lại máy, trình duyệt, mic và số đo, rồi mới tính tiếp (ví dụ tự
  tăng âm bằng `GainNode` + limiter trong Worker, không đụng Level).
- Thư ký vẫn bật mic phòng trên cùng máy với mic cá nhân của mình thì hai lần mở cùng một thiết bị có xử lý khác nhau;
  Chrome có thể dùng chung một bản thu cho cả hai. Đây là cách app chạy từ 21/11 tới trước PR #577, chưa thấy lỗi.
- Giọng mẫu thu từ nay giống cách thu mic phòng. Người nào thu giọng mẫu trong khoảng PR #577 tới bản này (AGC tắt) nên
  thu lại nếu bị nhận sai.

# ADR-0099: Không hiện dấu "tiếng lọt" trên Bản ghi

- **Trạng thái:** Chấp nhận — Hải (PO) 02/12/2026 ("bỏ cái 'có thể' đi, đã online hết thì không có case đó đâu, nghe vô
  lí lắm")
- **Ngày:** 2026-12-02
- **Người quyết định:** Hải (PO)
- **Thay một phần:** [ADR-0038](0038-danh-dau-tieng-lot-giua-cac-micro.md) — phần hiển thị và nghe lại

## Bối cảnh

ADR-0038 đánh dấu câu nghi là lời người khác lọt sang micro cá nhân (lệch giờ ≤ 2 s, phủ ≥ 60%, trùng ≥ 50% số từ, to
hơn ≥ 6 dB). Màn Bản ghi hiện chip "Có thể là <tên>" hoặc "Có đoạn của <tên>", tô màu các từ nghi lọt, và trình phát
bỏ qua câu bị đánh dấu cả câu.

Buổi họp thử ngày 02/12/2026 cho thấy cách này khó hiểu: chip hiện trên câu của Trường Huy "Có thể là Nguyễn Quang
Huy", nhóm tưởng hệ thống so giọng (Voice ID) trong họp trực tuyến, và câu đó biến mất khi nghe lại liền mạch. Khi mỗi
người dự họp trên máy của mình, chủ micro chính là người nói; một câu đoán ngược lại làm người đọc nghi chính dữ liệu đúng.

## Quyết định

1. Màn Bản ghi **không hiện** chip "Có thể là…"/"Có đoạn của…" và không tô màu từ nghi lọt.
2. Câu nghi lọt **ghép đoạn và được phát** như mọi câu khác; trình phát chỉ bỏ câu đã bị Chủ toạ/Thư ký bỏ khỏi biên bản.
3. Nút "Bỏ khỏi biên bản" luôn gửi lý do `Other`. Câu đã bỏ trước đây với lý do `Leak` vẫn hiện "vì lẫn tiếng micro khác".
4. Backend giữ nguyên `SpeechClipFold` và trường `leak` của API: không đổi hợp đồng, không đổi dữ liệu. Nếu sau này cần
   lại, chỉ cần hiện lại ở giao diện.

## Hệ quả

- Hai người ngồi cạnh nhau có thể thấy cùng một câu hai lần dưới hai tên; Thư ký bỏ câu thừa bằng tay.
- Tiếng loa vọng vào micro của chính máy vẫn do bộ khử tiếng vọng của trình duyệt chặn khi thu; tiếng người trực tuyến
  vọng qua loa phòng ở họp kết hợp vẫn bị bỏ khỏi dự thảo theo [ADR-0061](0061-hop-ket-hop-mot-dong-thoi-gian.md).

# ADR-0113: Dự thảo AI không cộng hai chữ số đọc liền nhau; "<tên> sẽ …" là câu giao việc

- **Trạng thái:** Đề xuất — Hải 19/12/2026
- **Ngày:** 2026-12-19
- **Người quyết định:** Hải
- **Thêm vào:** [ADR-0097](0097-du-thao-ai-ket-luan-nhiem-vu-kiem-bang-code.md) (câu giao việc). Các điểm khác giữ nguyên.

## Bối cảnh

Cuộc họp 19/12/2026 (bốn người, đọc theo kịch bản chuẩn bị buổi bảo vệ 23/12) cho hai lỗi trong dự thảo AI:

1. **Số.** Bước đổi số đọc thành chữ số trước khi gửi cho AI cộng các chữ số đứng liền nhau: "ngày hai, ba" thành "Ngày 5",
   "ngày hai hai" thành "ngày 4", "hai, hai trang" thành "4 trang", "bốn linh bốn" thành "8". Dự thảo vì thế có hạn
   "5/12" mà không ai nói.
2. **Giao việc.** Chủ toạ giao việc bằng cách gọi tên và nói việc người đó sẽ làm ("Huy sẽ dọn sạch dữ liệu mẫu…",
   "Khánh thì sẽ sửa khoảng cách…"), không có từ giao việc ("giao", "phụ trách"…) và không có hạn. Bộ lọc của ADR-0097
   không coi các câu đó là câu giao việc, nên dự thảo chỉ giữ một việc, gán cho sai người.

## Quyết định

1. Hai chữ số đứng liền nhau không bao giờ cộng lại. Chúng chỉ thành một số khi chắc chắn là một số hai chữ số:
   chữ số sau là "lăm", "mốt", "tư" ("hai lăm" = 25, "ba mốt" = 31), hoặc chúng đứng sau "ngày" và ra một ngày có thật
   ("ngày hai ba" = ngày 23). Còn lại để nguyên chữ ("hai ba người", "bảy tám phút" là một khoảng, không phải 23 hay 78).
   "Bốn linh bốn" = 404. Một cụm không đổi được thì để nguyên cả cụm, không đổi một nửa.
2. Một câu của người nói có tên một người họp ngay trước "sẽ" (hoặc "thì sẽ") là câu giao việc, như câu có từ giao việc.
   Tên trùng đại từ ("Anh", "Em", "Bà"…) không tính, vì "anh sẽ…" thường là lời xưng hô.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Đọc hai chữ số liền nhau luôn là số hai chữ số (23) | Đúng với "ngày hai ba" | Sai với khoảng "hai ba người", "bảy tám phút" | Một con số sai trong biên bản tệ hơn để chữ |
| Bắt "<tên> sẽ" ở mọi câu, kể cả người tự nhận ("tôi sẽ…") | Thêm được việc Chủ toạ tự nhận | "Tôi sẽ" xuất hiện rất nhiều trong lời bàn, không phải giao việc | Nhiều việc giả; người tự nhận việc vẫn cần nói rõ "tôi phụ trách…" |

## Hệ quả

- Biên bản cuộc họp 19/12 chạy lại: "ngày 22", "ngày 23", "mã lỗi 404" đúng; câu giao việc của Huy, Hải, Khánh được
  giữ.
- Việc người nói tự nhận ("còn tôi sẽ viết kịch bản…") vẫn bị bỏ nếu không có từ giao việc.
- Chưa chạy lại bộ đánh giá 12 cuộc họp của ADR-0097 sau thay đổi này.

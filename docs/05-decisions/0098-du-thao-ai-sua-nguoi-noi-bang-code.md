# ADR-0098: Người nói trong phần thảo luận của dự thảo AI được đối chiếu lại bằng code

- **Trạng thái:** Bị thay bởi [ADR-0100](0100-du-thao-ai-phan-hai-viet-doan-van-bo-doi-ten.md) ngày 03/12/2026. Trước đó: Đề xuất — Hải 30/11/2026 ("chạy vòng 7 trên bộ benchmark đó đi", "merge vòng 7 luôn đi")
- **Ngày:** 2026-11-30
- **Người quyết định:** chờ PO duyệt
- **Bổ sung:** [ADR-0097](0097-du-thao-ai-ket-luan-nhiem-vu-kiem-bang-code.md) (phần III được kiểm bằng code); quyết định
  này làm việc tương tự cho phần II

## Bối cảnh

Sau vòng 6, lỗi nhiều nhất còn lại trong dự thảo là gán ý cho sai người nói: 45 lần trên 12 cuộc họp thật. Lỗi hay gặp
nhất là ý của giọng chưa biết tên ("Người nói 1") hoặc của giảng viên bị ghi cho một thành viên có tên. Prompt đã dặn
"chỉ ghi một ý cho một người khi dòng lời thoại của ý đó ghi đúng người ấy", nhưng model 7B vẫn gán sai.

## Quyết định

Mỗi phần tóm tắt thảo luận được kiểm bằng code ngay sau khi model viết xong (`SpeakerGrounding`):

1. Code tách phần tóm tắt thành từng câu. Chỉ xét câu nêu đúng một người nói của phần đó và có ít nhất 3 từ đặc trưng.
   Không xét câu "X trình bày" và câu nêu từ hai người trở lên.
2. Với mỗi người nói, code đếm xem lời của họ trong phần đó chứa bao nhiêu từ của câu.
3. Code thay tên người được nêu bằng tên người khác khi thoả cả ba điều kiện sau:
   - lời của người khác chứa ít nhất nửa số từ của câu;
   - lời người khác chứa tối thiểu 3 từ của câu;
   - người được nêu chỉ nói được không quá một nửa số từ đó.

   Không thoả thì giữ nguyên câu.

## Đo đạc

Chấm trên bộ benchmark: 8 cuộc họp thật (5 cuộc có nội dung tốt, 3 cuộc nhiều chuyện ngoài lề) và 6 cuộc giả lập có
đáp án. Cùng bộ tiêu chí với ADR-0097.

| | Vòng 6 | Vòng 7 |
|---|--:|--:|
| Họp thật: ý có căn cứ | 81,2% | 79,9% |
| Họp thật: gán nhầm người, trên tổng số ý | 11,1% | 10,6% |
| Họp thật: điểm "đúng người nói" | 2,88 | 3,12 |
| Họp thật: điểm "kết luận và nhiệm vụ" | 3,50 | 4,25 |
| Giả lập: nhiệm vụ tìm được | 11/16 | 13/16 |

## Hệ quả

- Tác dụng nhỏ, phần lớn nằm trong sai số giữa các lần chạy và chấm. Bước này giữ lại vì nó chỉ đổi tên khi lời người khác
  khớp rõ hơn hẳn, nên khó làm dự thảo tệ đi.
- Phần lớn lỗi gán nhầm không phải "đúng ý, sai tên": model dựng một "đề xuất" từ lời mô tả, câu hỏi hoặc chuyện phiếm.
  Ý đó không khớp với lời của ai trong bản ghi, nên code không sửa được. Muốn giảm tiếp lỗi này thì phải đổi model hoặc
  đổi cách chia lời thoại, không thể chỉ kiểm thêm bằng code.

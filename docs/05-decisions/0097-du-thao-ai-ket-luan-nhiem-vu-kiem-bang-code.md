# ADR-0097: Kết luận và nhiệm vụ trong dự thảo AI được kiểm bằng code

- **Trạng thái:** Đề xuất — Lộc 30/11/2026 (chấm độ chính xác AI local để báo hội đồng), Hải 30/11/2026 ("sửa prompt
  luôn đi rồi chạy lại chấm")
- **Ngày:** 2026-11-30
- **Người quyết định:** chờ PO duyệt
- **Bổ sung:** [ADR-0054](0054-ai-du-thao-bien-ban-chay-tai-cho.md) (vẫn viết dự thảo bằng model chạy tại chỗ, chia
  lời thoại theo chương trình; kết quả biểu quyết vẫn chép từ dữ liệu)

## Bối cảnh

Nhóm chấm dự thảo của `qwen2.5:7b-instruct` trên 12 cuộc họp thật của server (20/11–29/11/2026). Cách chấm: tách dự
thảo thành từng ý, đối chiếu mỗi ý với lời thoại, rồi chấm thêm 5 tiêu chí theo thang 1–5. Kết quả với prompt cũ:

- 63,8% ý có căn cứ;
- tiêu chí "kết luận và nhiệm vụ" chỉ được 1,6/5.

Lỗi nặng nhất là model tự dựng "kết luận của chủ trì" và nhiệm vụ cho những cuộc không có. Ví dụ:
- một buổi tập thuyết trình có 17 "kết luận" và 20 "nhiệm vụ";
- một cuộc khác có 18 nhiệm vụ lấy từ tên đề tài của các nhóm khác.

Có cuộc lại ngược lại: kết luận của Chủ toạ đã có trong dữ liệu, nhưng model vẫn ghi "Không có.".

Sửa prompt (bỏ chuyện ngoài lề, chỉ ghi kết luận và nhiệm vụ khi có thật) không đổi được kết quả: model 7B vẫn lờ lời
dặn đó.

## Quyết định

Phần III của dự thảo được kiểm bằng code sau khi model viết (`TaskGrounding`, `SummaryWriter`), giống cách
`DeadlineGrounding` đã làm với thời hạn:

1. **Kết luận của chủ trì** lấy nguyên văn từ kết luận Chủ toạ đã ghi ở từng mục chương trình. Kết luận model tự viết
   bị bỏ. Cuộc họp không có kết luận nào được ghi thì phần này là "Không có.". Riêng cuộc có biểu quyết đã đóng thì vẫn
   giữ phần model viết về kết quả biểu quyết. Thư ký vẫn sửa tay được.
2. **Nhiệm vụ** chỉ được giữ khi lời thoại có một câu giao việc hoặc nhận việc ("giao cho", "phụ trách", "để em
   làm"…) thoả cả ba điều kiện sau. Điều kiện xét trên câu đó cùng câu ngay trước và ngay sau.
   - Câu đó nêu tên gọi của người phụ trách.
   - Người phụ trách là người có mặt trong cuộc họp.
   - Câu đó chứa ít nhất 2 từ của chính việc được giao.

   Câu gọi tên một người có mặt kèm hạn ("Sơn khảo sát lại dung lượng, báo cáo trước thứ Hai") cũng là câu giao
   việc. Câu giới thiệu vai trò ("Khánh là người phụ trách…") thì không. Mỗi câu được xét riêng, không xét cả dòng
   lời thoại dài.

   Các câu giao việc tìm được đưa luôn vào prompt, để model viết nhiệm vụ từ chính lời giao việc thay vì từ phần tóm
   tắt. Model ghi người phụ trách là người nói câu giao việc (thường là chủ trì), hoặc bỏ trống. Khi đó, nếu câu giao
   việc chỉ gọi đúng một tên và chứa ít nhất nửa số từ của việc, code ghi lại người phụ trách là người được gọi tên.
   Không thoả thì bỏ dòng.

   Bỏ thêm các dòng trùng nhau (cùng việc, cùng người), và các dòng chỉ là hành động nói ("Đề xuất…", "Giải thích…", "Giao trách nhiệm trình
   bày…").
3. Prompt thêm lời dặn bỏ chuyện ngoài lề và câu nhận dạng sai. Dòng "- <mục>: Không có." trong phần kết luận bị bỏ.
   Nhãn "NHIỆM VỤ" mà model viết lệch (ví dụ "NHIỆ vụ:") vẫn được tách đúng.

## Đo đạc

Chấm trên cùng 12 cuộc họp, cùng bộ tiêu chí. Dự thảo được tạo ngoài server bằng chính code và model của server.

| Vòng | Thay đổi | Ý đúng, 12 cuộc | Ý đúng, 8 cuộc có nội dung | Kết luận và nhiệm vụ | Ý không có căn cứ |
|---|---|--:|--:|--:|--:|
| 1 | Prompt cũ | 63,8% | 72,2% | 1,58 | 141 |
| 2 | Chỉ sửa prompt | 71,6% | 72,5% | 1,67 | 119 |
| 4 | Kết luận chép từ dữ liệu, nhiệm vụ cần câu giao việc | 69,3% | 68,9% | 2,50 | 98 |
| 5 | Thêm điều kiện tên người, đúng việc; bỏ hành động nói | **80,4%** | **83,7%** | **3,75** | **52** |
| 6 | Nhận câu "tên + việc + hạn", đưa câu giao việc vào prompt, sửa người phụ trách | 78,6% | 81,2% | 3,58 | 71 |

Vòng 6 trên họp thật nằm trong sai số chấm so với vòng 5: phần II thay đổi giữa các lần chạy, dù code phần II không đổi.
Thay đổi của vòng 6 được đo trên 6 cuộc họp giả lập, mỗi cuộc có đáp án: nhiệm vụ tìm được tăng từ 7/16 lên 11/16, nhiệm
vụ bịa giảm từ 3 xuống 0, ý có căn cứ đạt 92,5%. Dữ liệu giả lập có nội dung khác nhau (UBND huyện, bệnh viện, hội nghị
khoa học, startup, nhà máy in, nhóm thiện nguyện) và có cài chuyện ngoài lề làm bẫy.

"8 cuộc có nội dung" là 12 cuộc trừ đi 4 cuộc chỉ để thử mic hoặc nói chuyện phiếm. Ở vòng 5, số dòng nhiệm vụ bịa
trên 12 cuộc giảm từ 56 xuống còn 1.

## Hệ quả

- Biên bản không còn kết luận hay nhiệm vụ bịa trong các cuộc họp test hoặc tập dượt.
- Việc được giao thật mà model không viết ra thì vẫn thiếu. Hai cuộc họp bị như vậy: một có hạn nộp tài liệu, một có
  việc chia nhóm test. Thư ký phải thêm tay. Kiểm bằng code chỉ bỏ bớt dòng sai, không tự thêm việc.
- Kết luận phụ thuộc vào việc Chủ toạ ghi kết luận cho từng mục khi họp (UC hoàn thành mục chương trình). Cuộc họp
  không ghi kết luận thì dự thảo ghi "Không có.".
- Chấm điểm do một người chấm (AI) thực hiện, nên % ý đúng có sai số khoảng ±4 điểm giữa các lần chấm.

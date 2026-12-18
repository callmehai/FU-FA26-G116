# Phương án nâng cấp model AI viết dự thảo biên bản — đo ngày 18/12/2026

- **Ngày:** 18/12/2026
- **Người đo:** Hải
- **Phạm vi:** so model đang dùng (`qwen2.5:7b-instruct` trên máy của nhóm) với model lớn hơn, cùng một bộ code viết dự thảo,
  để ghi vào tài liệu các phương án triển khai mạnh hơn: tốn bao nhiêu tiền, được chất lượng thế nào.
- **Không đổi quyết định nào.** App vẫn chỉ dùng máy AI của nhóm ([ADR-0054](../05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md),
  [ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)). API DeepSeek chỉ dùng để đo, trên 9 cuộc họp giả của
  [`tests/ai/`](../../tests/ai/README.md); không có lời thoại thật nào được gửi đi.

## 1. Cách đo

| Phần | Giữ nguyên cho mọi model |
|---|---|
| Bộ code viết dự thảo | Code của nhánh `app` ngày 18/12/2026: cùng prompt, mỗi mục nghị sự một lần gọi, lời thoại cắt thành đoạn 9.000 ký tự, nhiệt độ 0, tối đa 2.048 token trả lời |
| Cách gọi | `POST /chat/completions` chuẩn OpenAI. Với DeepSeek, một proxy nhỏ trên máy đo gắn key và tắt chế độ suy luận (`thinking: disabled`), không đổi gì khác |
| Dữ liệu | 9 cuộc họp mẫu `[AI-BENCH]` trong [`tests/ai/cases.py`](../../tests/ai/cases.py): đầy đủ, thiếu biểu quyết, thiếu chương trình, chưa bấm giờ, không lời thoại, mic phòng chưa gán tên, rất ít dữ liệu, họp dài, nói chêm tiếng Anh |
| Chấm | Ý cần có và lỗi cấm (bịa số, đoán tên) đếm tự động; từ tiếng Anh bị máy gỡ băng chép theo âm ("sẹc vơ", "u ây ti") có được viết lại đúng không; thời gian từ lúc bấm tạo tới lúc dự thảo xong |

Cuộc họp "không có lời thoại" nay bị app chặn trước khi gọi AI (`MSG481`), nên không tính: còn 8 dự thảo, 35 ý cần có.

## 2. Kết quả

| Model | Chạy ở đâu | Ý đúng | Lỗi bịa | Từ tiếng Anh sửa đúng | Tổng thời gian 8 dự thảo | Họp dài | Chi phí 8 dự thảo |
|---|---|---|---|---|---|---|---|
| Qwen 2.5 7B Instruct | MacBook M1 16 GB của nhóm (Ollama) | 35/35 | 0 | 3/11 | 669 giây | 186 giây | 0 đ (điện máy) |
| DeepSeek V4.1 Flash-1214 (3 lần) | API DeepSeek | 35/35 cả 3 lần | 0 | 7, 7, 8/11 | 69–81 giây | 18–27 giây | 0,016–0,023 USD |
| DeepSeek V4 Pro-0813 | API DeepSeek | 35/35 | 0 | 5/11 | 96 giây | 21 giây | 0,071 USD |

Chi phí lấy từ số token DeepSeek trả về cho từng lần gọi (22–24 lần gọi, khoảng 46.000 token vào, 9.000–11.000 token ra cho
8 dự thảo), tính theo giá giờ cao điểm; ngoài giờ cao điểm bằng một nửa. Tức là khoảng **0,002–0,003 USD (dưới 100 đ) mỗi
dự thảo** với Flash và **0,009 USD (khoảng 240 đ)** với Pro.

### Đọc kỹ case khó nhất (nói chêm tiếng Anh)

Bộ chấm tự động không phân biệt được ba model (đều 35/35): 9 cuộc họp mẫu đã quá dễ. Khác biệt chỉ thấy khi đọc dự thảo:

| Model | Nhận xét |
|---|---|
| Qwen 2.5 7B | Để nguyên "sẹc vơ", "u ây ti", "a pi", "đa sờ bọt" trong dự thảo; "demo" thành "bản mô hình"; bỏ sót ý "gửi báo cáo vào thứ năm" |
| DeepSeek Flash | Viết lại phần lớn ("máy chủ", "ca kiểm thử", "bản demo"); một lỗi đổi nghĩa: "12 lỗi **chưa phát hiện**" (người nói: chưa sửa); "UAT" thành "môi trường ảo hoá" |
| DeepSeek Pro | Đủ ý và đúng nghĩa nhất ("12 lỗi chưa sửa", "môi trường kiểm thử", mục I tóm được cả phạm vi); "dashboard" thành "đa chạm". Bộ đếm từ chỉ ghi 5/11 vì Pro dịch sang tiếng Việt ("giao diện lập trình ứng dụng", "bản mô phỏng") mà danh sách đáp án không có |

**Kết luận:** model lớn nhanh hơn khoảng 8–10 lần và viết lại đúng thuật ngữ tốt hơn rõ; trên dữ liệu sạch thì model 7B vẫn đủ
ý. Muốn đo chênh lệch chất lượng cho chắc chắn phải dùng cuộc họp thật với bộ chấm mù ở [`tests/ai/real/`](../../tests/ai/real/README.md).

## 3. Phương án triển khai nếu bên sử dụng tự mua hạ tầng

Giá là giá mua thiết bị để bên sử dụng tự đặt máy, không phải giá nhóm thuê để thử. Tỷ giá tạm tính 1 USD ≈ 26.400 đ.

| Mức | Model | Phần cứng cần mua | Giá mua ước tính | Chất lượng | Lời thoại đi đâu |
|---|---|---|---|---|---|
| 1. Hiện tại | Qwen 2.5 7B | Một máy tính RAM 16 GB (đo trên MacBook M1) | ~0 đ nếu dùng máy sẵn có; mua mới khoảng 15–20 triệu đ | Như mục 2: đủ ý trên dữ liệu sạch, yếu thuật ngữ tiếng Anh, ~1,5 phút/dự thảo | Trong mạng nội bộ |
| 2. Model mở cỡ vừa | Qwen 3.6 27B (FP8, Apache-2.0) | 1 máy trạm với 1 card RTX PRO 6000 Blackwell 96 GB | Card 430–555 triệu đ + máy ~80–120 triệu đ ≈ **0,5–0,7 tỷ đ** | **Chưa đo** — xem mục 4 | Trong mạng nội bộ |
| 3. Ngang API DeepSeek | DeepSeek V4.1 Flash-1214 (trọng số mở, MIT, 763 tỉ tham số, 510 GB) | 1 máy chủ 8 GPU H200 (1.128 GB bộ nhớ GPU) | 300–420 nghìn USD ≈ **8–11 tỷ đ**, cộng điện vài kW và phòng máy | Như Flash ở mục 2 | Trong mạng nội bộ |
| (Tham khảo) API DeepSeek | DeepSeek V4.1 Flash / V4 Pro | Không | ~0,003 / 0,009 USD mỗi dự thảo | Như mục 2 | **Ra máy chủ DeepSeek ở Trung Quốc** — trái ADR-0088 và Luật 91/2025/QH15 về chuyển dữ liệu cá nhân ra nước ngoài; không dùng cho cơ quan |

Cả ba mức tự đặt máy đều dùng nguyên bộ code hiện tại: chỉ đổi `Ai:BaseUrl`, `Ai:Model`. Mức 2 và 3 đọc được ngữ cảnh 262 nghìn
và 1 triệu token, nên có thể bỏ việc cắt lời thoại thành đoạn 9.000 ký tự (hiện là hằng số trong `SummaryWriter`).

## 4. Đo mức 2 trên GPU thuê theo giây

Script [`tests/ai/serverless/modal_llm.py`](../../tests/ai/serverless/modal_llm.py) chạy đúng model của mức 2 (Qwen 3.6 27B FP8
trên vLLM) trên GPU L40S 48 GB thuê ở Modal, tính tiền theo giây và tự tắt khi không dùng; cách chạy ở
[`tests/ai/README.md`](../../tests/ai/README.md). Cùng file trọng số nên chất lượng đo được là chất lượng của máy mua ở mức 2.
Chi phí một lần đo khoảng 0,5–1 USD, nằm trong 30 USD miễn phí mỗi tháng của gói Starter. Kết quả sẽ được ghi bổ sung vào mục 2.

## 5. Giới hạn

- 9 cuộc họp mẫu là dữ liệu giả, ngắn và sạch; cả ba model đều đạt điểm tối đa theo bộ chấm tự động.
- Mỗi model chạy 1–3 lần; thời gian đo ở phía app, sai số bằng chu kỳ hỏi (3 giây).
- Giá phần cứng lấy từ niêm yết của nhà bán (GearVN, MemoryZone, Hoàng Hà PC cho RTX PRO 6000; catalog Supermicro và các bài tổng hợp
  cho máy 8×H200) tháng 11–12/2026; cần báo giá thật trước khi mua.

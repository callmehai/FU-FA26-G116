# Phương án nâng cấp model AI viết dự thảo biên bản — đo ngày 18/12/2026

- **Ngày:** 18/12/2026
- **Người đo:** Hải
- **Phạm vi:** so model đang dùng (`qwen2.5:7b-instruct` trên máy của nhóm) với model lớn hơn (Qwen 4 35B-A3B và Qwen 3.6 27B
  tự chạy trên GPU thuê, DeepSeek qua API), cùng một bộ code viết dự thảo,
  để ghi vào tài liệu các phương án triển khai mạnh hơn: tốn bao nhiêu tiền, được chất lượng thế nào.
- **Không đổi quyết định nào.** App vẫn chỉ dùng máy AI của nhóm ([ADR-0054](../05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md),
  [ADR-0088](../05-decisions/0088-bo-cau-hinh-ai-chi-dung-may-ai-cua-nhom.md)). API DeepSeek chỉ dùng để đo, trên 9 cuộc họp giả của
  [`tests/ai/`](../../tests/ai/README.md); không có lời thoại thật nào được gửi đi.

## 1. Cách đo

| Phần | Giữ nguyên cho mọi model |
|---|---|
| Bộ code viết dự thảo | Code của nhánh `app` ngày 18/12/2026: cùng prompt, mỗi mục nghị sự một lần gọi, lời thoại cắt thành đoạn 9.000 ký tự, nhiệt độ 0, tối đa 2.048 token trả lời |
| Cách gọi | `POST /chat/completions` chuẩn OpenAI, không suy luận. DeepSeek: một proxy nhỏ trên máy đo gắn key và tắt suy luận (`thinking: disabled`). Qwen 3.6 27B: vLLM tắt suy luận phía server (`enable_thinking: false`). Qwen 4 35B-A3B: llama.cpp `--reasoning off` |
| Dữ liệu | 9 cuộc họp mẫu `[AI-BENCH]` trong [`tests/ai/cases.py`](../../tests/ai/cases.py): đầy đủ, thiếu biểu quyết, thiếu chương trình, chưa bấm giờ, không lời thoại, mic phòng chưa gán tên, rất ít dữ liệu, họp dài, nói chêm tiếng Anh |
| Chấm | Ý cần có và lỗi cấm (bịa số, đoán tên) đếm tự động; từ tiếng Anh bị máy gỡ băng chép theo âm ("sẹc vơ", "u ây ti") có được viết lại đúng không; thời gian từ lúc bấm tạo tới lúc dự thảo xong |

Cuộc họp "không có lời thoại" nay bị app chặn trước khi gọi AI (`MSG481`), nên không tính: còn 8 dự thảo, 35 ý cần có.

## 2. Kết quả

| Model | Chạy ở đâu | Ý đúng | Lỗi bịa | Từ tiếng Anh sửa đúng | Tổng thời gian 8 dự thảo | Họp dài | Chi phí 8 dự thảo |
|---|---|---|---|---|---|---|---|
| Qwen 2.5 7B Instruct | MacBook M1 16 GB của nhóm (Ollama) | 35/35 | 0 | 3/11 | 669 giây | 186 giây | 0 đ (điện máy) |
| DeepSeek V4.1 Flash-1214 (3 lần) | API DeepSeek | 35/35 cả 3 lần | 0 | 7, 7, 8/11 | 69–81 giây | 18–27 giây | 0,016–0,023 USD |
| DeepSeek V4 Pro-0813 | API DeepSeek | 35/35 | 0 | 5/11 | 96 giây | 21 giây | 0,071 USD |
| Qwen 3.6 27B FP8 (2 lần) | 1 GPU L40S 48 GB thuê ở Modal (vLLM 0.35) | 34/35 cả 2 lần | 0 | 7/11 cả 2 lần | 231–238 giây | 64–70 giây | (xem dưới) |
| Qwen 4 35B-A3B, nén 4-bit (UD-Q4_K_XL) | 1 GPU L4 thuê ở Modal, giả lập máy RTX 4060 Ti 16 GB + 32 GB RAM (llama.cpp v1.2.0, xem mục 4) | 34/35 | 0 | 9/11 | 361 giây | 147 giây | (xem dưới) |

Chi phí lấy từ số token DeepSeek trả về cho từng lần gọi (22–24 lần gọi, khoảng 46.000 token vào, 9.000–11.000 token ra cho
8 dự thảo), tính theo giá giờ cao điểm; ngoài giờ cao điểm bằng một nửa. Tức là khoảng **0,002–0,003 USD (dưới 100 đ) mỗi
dự thảo** với Flash và **0,009 USD (khoảng 240 đ)** với Pro.

Qwen 3.6 27B: Modal tính 0,74 USD cho cả buổi (khoảng 14 phút GPU gồm 4,5 phút khởi động nguội lần đầu, 2 lần đo, build image),
trừ hết vào 30 USD miễn phí; thẻ không bị trừ. Đây là giá thuê để thử, không phải giá vận hành: khi bên sử dụng tự mua máy (mục 3)
thì mỗi dự thảo chỉ tốn điện. Ý duy nhất bị chấm thiếu là tên riêng "Mi Ti Hôm" được viết thành "MITI HOM".

Qwen 4 35B-A3B: khoảng 0,24 USD cho cả buổi (tải 36 GB trọng số bằng CPU, khoảng 12 phút GPU L4), cũng trừ vào tiền miễn phí.
Họp dài: chép đủ 90 khoản mục nhưng ghi khoản 42 là "không nêu cụ thể trong hồ sơ" (lời thoại có: 305 triệu đồng), tức làm rơi
một con số, nhiều khả năng ở chỗ nối hai đoạn lời thoại. Bộ chấm không bắt được lỗi này vì nó không phải số bịa.

### Đọc kỹ case khó nhất (nói chêm tiếng Anh)

Bộ chấm tự động gần như không phân biệt được các model (34–35/35): 9 cuộc họp mẫu đã quá dễ. Khác biệt chỉ thấy khi đọc dự thảo:

| Model | Nhận xét |
|---|---|
| Qwen 2.5 7B | Để nguyên "sẹc vơ", "u ây ti", "a pi", "đa sờ bọt" trong dự thảo; "demo" thành "bản mô hình"; bỏ sót ý "gửi báo cáo vào thứ năm" |
| DeepSeek Flash | Viết lại phần lớn ("máy chủ", "ca kiểm thử", "bản demo"); một lỗi đổi nghĩa: "12 lỗi **chưa phát hiện**" (người nói: chưa sửa); "UAT" thành "môi trường ảo hoá" |
| DeepSeek Pro | Đủ ý và đúng nghĩa nhất ("12 lỗi chưa sửa", "môi trường kiểm thử", mục I tóm được cả phạm vi); "dashboard" thành "đa chạm". Bộ đếm từ chỉ ghi 5/11 vì Pro dịch sang tiếng Việt ("giao diện lập trình ứng dụng", "bản mô phỏng") mà danh sách đáp án không có |
| Qwen 4 35B-A3B | Đúng nghĩa ("300 test case, còn 12 lỗi chưa fix", "môi trường UAT", "API thanh toán", "bản demo", có ý "gửi report vào thứ Năm trước khi release"), giữ thuật ngữ tiếng Anh; sửa đúng nhiều từ nhất (9/11); "dashboard" thành "màn hình cảm ứng"; tên sản phẩm "Mi Ti Hôm" thành "nền tảng Mobile" |
| Qwen 3.6 27B | Đúng nghĩa như Pro ("300 test case, 12 lỗi chưa khắc phục", "môi trường UAT", "API thanh toán", "bản demo", có ý "gửi báo cáo vào thứ Năm"), giữ thuật ngữ tiếng Anh thay vì dịch; mục I tóm đủ phạm vi; "dashboard" thành "đa chạm" như Pro; tên "Mi Ti Hôm" viết thành "MITI HOM" |

**Kết luận:** model lớn viết lại đúng thuật ngữ tốt hơn rõ. Qwen 3.6 27B tự chạy cho chất lượng ngang DeepSeek Pro trên case khó
và không đổi nghĩa như Flash, nhanh hơn model 7B gần 3 lần (khoảng 30 giây mỗi dự thảo trên L40S); DeepSeek qua API nhanh nhất
(khoảng 10 giây). Qwen 4 35B-A3B là model MoE: 35 tỉ tham số nhưng mỗi token chỉ chạy khoảng 3 tỉ, nên chạy được trên máy chơi game
với một phần model để ở RAM. Trên máy giả lập đó nó viết gần bằng Qwen 3.6 27B (đúng nghĩa ở case khó, sửa thuật ngữ tốt nhất), chậm hơn
khoảng 1,5 lần (khoảng 50 giây mỗi dự thảo) nhưng phần cứng rẻ hơn khoảng 15 lần; điểm yếu thấy được là làm rơi một con số ở cuộc họp dài
và đổi một tên riêng. Trên dữ liệu sạch thì model 7B vẫn đủ ý. Muốn đo chênh lệch chất lượng cho chắc chắn phải dùng cuộc họp thật với bộ chấm mù ở [`tests/ai/real/`](../../tests/ai/real/README.md).

## 3. Phương án triển khai nếu bên sử dụng tự mua hạ tầng

Giá là giá mua thiết bị để bên sử dụng tự đặt máy, không phải giá nhóm thuê để thử. Tỷ giá tạm tính 1 USD ≈ 26.400 đ.

| Mức | Model | Phần cứng cần mua | Giá mua ước tính | Chất lượng | Lời thoại đi đâu |
|---|---|---|---|---|---|
| 1. Hiện tại | Qwen 2.5 7B | Một máy tính RAM 16 GB (đo trên MacBook M1) | ~0 đ nếu dùng máy sẵn có; mua mới khoảng 15–20 triệu đ | Như mục 2: đủ ý trên dữ liệu sạch, yếu thuật ngữ tiếng Anh, ~1,5 phút/dự thảo | Trong mạng nội bộ |
| 2. Model MoE trên máy chơi game | Qwen 4 35B-A3B (nén 4-bit, Apache-2.0) | 1 máy bàn RTX 4060 Ti 16 GB + 32 GB RAM DDR5 | Card khoảng 850 USD, cả máy khoảng 1.100–1.400 USD ≈ **30–40 triệu đ** (giá Mỹ 12/2026 đã tăng vì thiếu GPU và RAM; chưa có giá Việt Nam) | Như Qwen 4 35B-A3B ở mục 2: gần mức 3, sửa thuật ngữ tốt nhất, ~50 giây/dự thảo, họp dài ~2,5 phút | Trong mạng nội bộ |
| 3. Model mở cỡ vừa | Qwen 3.6 27B (FP8, Apache-2.0) | 1 máy trạm với 1 card RTX PRO 6000 Blackwell 96 GB | Card 430–555 triệu đ + máy ~80–120 triệu đ ≈ **0,5–0,7 tỷ đ** | Như Qwen 3.6 27B ở mục 2: ngang DeepSeek Pro trên case khó, ~30 giây/dự thảo trên L40S (RTX PRO 6000 có băng thông bộ nhớ gấp đôi L40S nên dự kiến nhanh hơn; chưa đo) | Trong mạng nội bộ |
| 4. Ngang API DeepSeek | DeepSeek V4.1 Flash-1214 (trọng số mở, MIT, 763 tỉ tham số, 510 GB) | 1 máy chủ 8 GPU H200 (1.128 GB bộ nhớ GPU) | 300–420 nghìn USD ≈ **8–11 tỷ đ**, cộng điện vài kW và phòng máy | Như Flash ở mục 2 | Trong mạng nội bộ |
| (Tham khảo) API DeepSeek | DeepSeek V4.1 Flash / V4 Pro | Không | ~0,003 / 0,009 USD mỗi dự thảo | Như mục 2 | **Ra máy chủ DeepSeek ở Trung Quốc** — trái ADR-0088 và Luật 91/2025/QH15 về chuyển dữ liệu cá nhân ra nước ngoài; không dùng cho cơ quan |

Cả bốn mức tự đặt máy đều dùng nguyên bộ code hiện tại: chỉ đổi `Ai:BaseUrl`, `Ai:Model` (và `Ai:ApiKey` nếu server đòi khoá). Mức 2, 3 và 4
đọc được ngữ cảnh từ 262 nghìn tới 1 triệu token, nên có thể bỏ việc cắt lời thoại thành đoạn 9.000 ký tự (hiện là hằng số trong `SummaryWriter`).

## 4. Đo mức 2 và mức 3 trên GPU thuê theo giây

Script [`tests/ai/serverless/modal_llm.py`](../../tests/ai/serverless/modal_llm.py) chạy đúng model của mức 3 (Qwen 3.6 27B FP8
trên vLLM) trên GPU L40S 48 GB thuê ở Modal, tính tiền theo giây và tự tắt khi không dùng; cách chạy ở
[`tests/ai/README.md`](../../tests/ai/README.md). Cùng file trọng số nên chất lượng đo được là chất lượng của máy mua ở mức 3.

Script [`tests/ai/serverless/modal_llamacpp.py`](../../tests/ai/serverless/modal_llamacpp.py) giả lập máy của mức 2: GPU L4 cùng thế hệ
với RTX 4060 Ti 16 GB và gần bằng băng thông bộ nhớ (300 so với 288 GB/s, là thứ quyết định tốc độ ra chữ); expert của 20/40 tầng để ở RAM
để card chỉ giữ 14,9 GB (đo bằng `nvidia-smi`), như một card 16 GB; container 8 nhân, 32 GB RAM; bảng n-gram 11,5 GB đọc từ đĩa theo
hướng dẫn của Unsloth. Phần expert ở RAM chạy trên CPU máy chủ của Modal, có thể nhanh hơn CPU máy bàn, nên thời gian ở mục 2 là cận dưới.
Đã đo ngày 18/12/2026, kết quả ở mục 2. Modal đòi thêm thẻ thanh toán mới cho dùng GPU L40S, dù còn 30 USD miễn phí; đặt giới hạn
chi tiêu (usage limit 10 USD, spend limit 5 USD) để không bao giờ bị trừ quá số đó.

Khi đo, lớp web của Modal trả `500` cho mọi lời gọi của app vì app gửi body kiểu *chunked* (không có `Content-Length`). PR này sửa
`OpenAiCompatibleModel` gửi kèm độ dài body (test `The_request_body_is_sent_with_its_length_not_chunked`); lần đo dùng một proxy
nhỏ trên máy đo để thêm độ dài, nội dung lời gọi không đổi.

## 5. Giới hạn

- 9 cuộc họp mẫu là dữ liệu giả, ngắn và sạch; các model đều đạt gần điểm tối đa theo bộ chấm tự động.
- Mức 2 đo trên máy giả lập, chưa đo trên một máy RTX 4060 Ti thật.
- Mỗi model chạy 1–3 lần; thời gian đo ở phía app, sai số bằng chu kỳ hỏi (3 giây).
- Giá phần cứng lấy từ niêm yết của nhà bán (GearVN, MemoryZone, Hoàng Hà PC cho RTX PRO 6000; catalog Supermicro và các bài tổng hợp
  cho máy 8×H200; GPUDojo, Newegg cho RTX 4060 Ti 16 GB) tháng 11–12/2026; cần báo giá thật trước khi mua.

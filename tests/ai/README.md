# Đo chất lượng dự thảo AI

Bộ script so các model viết dự thảo biên bản (SCRUM-36, [ADR-0054](../../docs/05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md))
trên cùng 9 cuộc họp mẫu, từ đầy đủ đến thiếu từng phần, cộng một cuộc họp nói chêm tiếng Anh. Không chạy trong CI; chạy tay khi đổi model hay đổi prompt.

| Cuộc họp mẫu | Kiểm tra gì |
|---|---|
| Đầy đủ | Chương trình có giờ, kết luận, biểu quyết, tài liệu, lời thoại theo micro: đủ số liệu, đúng tên, số viết bằng chữ số |
| Không có biểu quyết | Không bịa kết quả biểu quyết |
| Không có chương trình | Mục II chia theo vấn đề được bàn |
| Chương trình chưa bấm giờ | Lời thoại không chia được theo mục, vẫn phải đủ ý |
| Không có lời thoại | Ghi "Chưa ghi nhận ý kiến thảo luận", không bịa số liệu |
| Mic phòng chưa gán tên | Giữ "Người nói N", không đoán tên |
| Rất ít dữ liệu | Không từ chối, viết hoa tên riêng, đổi ngày sang chữ số |
| Họp dài | Một mục vượt một lần gọi AI: chia nhỏ rồi gộp |
| Nói chêm tiếng Anh | Từ tiếng Anh máy gỡ băng chép theo âm ("rì lít", "sẹc vơ") phải được viết lại đúng ("release", "server") |

Mỗi cuộc họp có danh sách **ý cần có** và **lỗi cấm** trong [`cases.py`](cases.py). Case nói chêm tiếng Anh có thêm
`words`: từng cặp (máy chép, thật ra nói); báo cáo ghi mỗi từ là sửa đúng, còn chép sai, hay không còn trong dự thảo. Báo cáo đếm số ý đúng, số lỗi và
thời gian, kèm toàn bộ dự thảo để đọc lại.

Đo trên **cuộc họp thật** (chấm mù hai người, ý chuẩn của BA, kappa): xem [`real/`](real/README.md).

## Chạy

Cần stack local đang chạy (`docker compose up -d`, backend ở `:5225`) và một server AI. Ví dụ với Ollama:

```bash
brew install ollama && ollama serve &
ollama pull qwen2.5:7b-instruct
# backend/TrustCabinet.Web/appsettings.Development.json: "Ai": { "BaseUrl": "http://localhost:11434/v1", "Model": "qwen2.5:7b-instruct" }

python3 tests/ai/benchmark.py seed                          # tạo 8 cuộc họp [AI-BENCH], ghi out/fixture.json
python3 tests/ai/benchmark.py run --label qwen2.5-7b        # ghi out/qwen2.5-7b.md
python3 tests/ai/benchmark.py clean                         # huỷ các cuộc họp [AI-BENCH]
```

- **Đổi model:** sửa `Ai:Model` (hoặc `Ai:BaseUrl` sang máy khác, ví dụ `llama-server` của llama.cpp ở
  `http://<máy>:8080/v1`), khởi động lại backend, rồi `run` với `--label` khác. Không cần `seed` lại.
- **Chạy vài case:** `--only 9-noi-chem-tieng-anh` (cho cả `seed` và `run`).
- **Case từ cuộc họp thật:** bản gỡ băng thật là dữ liệu cá nhân, repo lại công khai, nên để ngoài repo trong một file JSON
  cùng dạng với `cases.py` rồi thêm `--cases <file.json>`. Phép đo trên `Test04.mp3` ở [18-may-ai.md](../../docs/03-api/18-may-ai.md)
  chạy theo cách này.
- **Lệnh `seed`** ghi thẳng vào database dev qua `docker compose exec postgres psql`, nên chỉ chạy với stack local.
- **Lệnh `clean`** chuyển các cuộc họp sang "Đã huỷ" chứ không xoá, vì lịch sử trạng thái cuộc họp không cho xoá.
- **Máy nóng:** model 7B dùng hết CPU khoảng 1–2 phút cho mỗi cuộc họp. Chạy xong thì `ollama stop <model>` để giải
  phóng RAM.
- **Cuộc họp không có lời thoại** bị app chặn trước khi gọi AI (`MSG481`): báo cáo ghi "app không gọi AI" và không tính ý
  của case đó.

## Đo model lớn tự host trên GPU thuê theo giây

[`serverless/modal_llm.py`](serverless/modal_llm.py) chạy một model mở (mặc định Qwen 3.6 27B FP8 trên vLLM) trên GPU L40S
48 GB của [Modal](https://modal.com/pricing): tính tiền theo giây, tắt sau 5 phút không dùng, gói Starter có 30 USD miễn phí mỗi tháng.
Cùng file trọng số chạy được trên máy bên sử dụng tự mua, nên kết quả đo là chất lượng của phương án đó
([NOTE 18/12/2026](../../docs/notes/NOTE-phuong-an-nang-cap-model-ai-18-12-2026.md)).

```bash
uvx modal token new                                            # đăng nhập Modal (mở trình duyệt)
uvx modal secret create trustcabinet-llm VLLM_API_KEY=$(openssl rand -hex 24)
uvx modal deploy tests/ai/serverless/modal_llm.py              # in ra URL https://<tài khoản>--trustcabinet-llm-serve.modal.run
# backend: Ai:BaseUrl=<URL>/v1, Ai:Model=qwen3.6-27b, Ai:ApiKey=<khoá ở trên>; khởi động lại backend, rồi:
python3 tests/ai/benchmark.py run --label qwen3.6-27b-l40s --timeout 1500
uvx modal app stop trustcabinet-llm                            # xong thì tắt hẳn
```

- Modal chỉ cho dùng GPU L40S khi tài khoản có thẻ thanh toán (30 USD miễn phí vẫn được trừ trước). Đặt ngay ở Settings → Usage
  & billing: *usage limit* 10 USD và *spend limit* 5 USD; script chỉ chạy tối đa 1 GPU. Đo ngày 18/12/2026 hết 0,74 USD, thẻ không bị trừ.
- Lần gọi đầu phải chờ máy khởi động: lần đầu khoảng 4,5 phút (tải 31 GB trọng số, nạp vào GPU, biên dịch), các lần sau đọc từ volume (1–3 phút).
  `--timeout 1500` đủ cho lần đó.
- Server tắt chế độ suy luận của Qwen (`enable_thinking: false`), vì app không gửi tham số này.
- Đổi model: sửa `MODEL`, `SERVED_NAME`, `GPU` ở đầu file (model 60 GB như Qwen 4 35B-A3B FP8 cần `A100-80GB` hoặc `H100`).

### Model MoE trên máy chơi game (giả lập)

[`serverless/modal_llamacpp.py`](serverless/modal_llamacpp.py) chạy Qwen 4 35B-A3B nén 4-bit trên llama.cpp, giả lập một máy bàn
RTX 4060 Ti 16 GB + 32 GB RAM: GPU L4 (cùng thế hệ, gần bằng băng thông bộ nhớ), expert của một nửa số tầng để ở RAM để card chỉ giữ
khoảng 15 GB. Dùng chung secret `trustcabinet-llm` với script trên.

```bash
uvx modal run tests/ai/serverless/modal_llamacpp.py::download  # một lần: tải 36 GB trọng số vào volume, chỉ dùng CPU
uvx modal deploy tests/ai/serverless/modal_llamacpp.py         # in ra URL https://<tài khoản>--trustcabinet-llm-moe-serve.modal.run
# backend: Ai:BaseUrl=<URL>/v1, Ai:Model=qwen4-35b-a3b, Ai:ApiKey=<khoá>; khởi động lại backend, rồi:
python3 tests/ai/benchmark.py run --label qwen4-35b-a3b-l4-offload --timeout 1500
uvx modal app stop trustcabinet-llm-moe -y
```

- Khởi động nhanh hơn vLLM: khoảng 40 giây từ lúc gọi tới khi trả lời. Đo ngày 18/12/2026 hết khoảng 0,24 USD.
- Kiểm tra card giữ bao nhiêu: `uvx modal container list`, rồi `uvx modal container exec <id> nvidia-smi`. Muốn giả lập card khác thì
  đổi `CPU_MOE_LAYERS` (nhiều tầng ở RAM hơn thì card giữ ít hơn).

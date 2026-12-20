# Worker nhận dạng giọng nói (`workers/speech`)

Dịch vụ HTTP nhỏ, viết bằng Python, chạy trên **CPU** bằng [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx).
Backend TrustCabinet gọi nó để làm ba việc:

1. **Chuyển giọng nói tiếng Việt thành chữ** (SCRUM-31).
2. **Tách người nói** (*speaker diarization*): chia bản ghi thành "Người nói 1, 2, 3…" (SCRUM-35).
3. **Tạo vector giọng** (*voice embedding*) cho Voice ID: từ mẫu giọng một người tự ghi, và từ
   từng người nói trong bản ghi, để backend so khớp (SCRUM-35).

Worker **không lưu gì**. Bản ghi gửi lên được ghi ra một file tạm và xoá ngay khi request kết thúc;
chữ, vector giọng và kết quả chỉ trả về cho backend, không ghi ra đĩa, không ghi vào log. Việc
lưu trữ, đồng ý và xoá dữ liệu cá nhân (Luật Bảo vệ dữ liệu cá nhân 91/2025/QH15) do backend lo.

**Âm thanh không rời khỏi máy chủ của nhóm.** Không gọi dịch vụ AI bên ngoài nào. Model được tải và
kiểm tra mã băm lúc build image, nên container chạy không cần internet.

## Model

| Vai trò | Model | License | Nguồn |
|---|---|---|---|
| Chuyển giọng nói thành chữ | Gipformer 1.5 — RNN-T Zipformer 68M tham số, fp32 (bản gốc; bản int8 dùng tới 24/11/2026, xem [ADR-0086](../../docs/05-decisions/0086-tach-nguoi-noi-va-chuyen-chu-mic-phong-dai.md)) | MIT | [g-group-ai-lab/gipformer1.5-68M-rnnt](https://huggingface.co/g-group-ai-lab/gipformer1.5-68M-rnnt) |
| Vector giọng (512 chiều) — dùng cho cả tách người nói lẫn Voice ID | 3D-Speaker ERes2Net base, huấn luyện trên 200k người nói | Apache-2.0 | bản ONNX của k2-fsa |
| Lọc khoảng lặng (VAD) | Silero VAD | MIT | bản ONNX của k2-fsa |
| Dấu câu và chữ hoa | viBERT-capu — viBERT (FPT AI) tinh chỉnh bởi dragonSwing, int8 | CC BY-SA 4.0 (ghi công dragonSwing và FPT AI) | [dragonSwing/vibert-capu](https://huggingface.co/dragonSwing/vibert-capu), bản ONNX [welcomyou/vibert-capu-onnx](https://huggingface.co/welcomyou/vibert-capu-onnx) |
| Ai đang nói trong từng khung 17 ms của 10 giây — chỉ dùng để xét lại người nói theo từng từ ([ADR-0096](../../docs/05-decisions/0096-pyannote-chia-doan-khi-xet-lai-tung-tu.md)) | pyannote segmentation-3.0 (CNRS), 1,5M tham số | MIT | [pyannote/segmentation-3.0](https://huggingface.co/pyannote/segmentation-3.0), bản ONNX [csukuangfj/sherpa-onnx-pyannote-segmentation-3-0](https://huggingface.co/csukuangfj/sherpa-onnx-pyannote-segmentation-3-0) |

Gipformer còn kèm `bpe.model` (SentencePiece của chính các token đó): từ khoá ưu tiên cần nó để cắt mỗi từ khoá thành
token của model. Không phải model riêng, chỉ là bảng token.

Danh sách file, mã SHA-256 và URL nằm trong [models.manifest](models.manifest). Server kiểm tra lại
mã băm mỗi lần khởi động; file bị thay hay thiếu thì **từ chối chạy**. Mỗi kết quả kèm mã model dạng
`gipformer-1.5-68m-fp32@96b3c83c9c39` (12 ký tự đầu của SHA-256), để biết transcript nào làm bằng
model nào.

## Chạy cục bộ

**Cách 1: Docker** (giống server).

```bash
docker compose --profile speech up -d --build   # lần đầu tải ~420 MB model khi build, image ~1,15 GB
curl http://127.0.0.1:8090/health
```

**Cách 2: venv**, tiện khi sửa code worker.

```bash
cd workers/speech
uv venv -p 3.12 .venv && uv pip install -p .venv -r requirements.txt
.venv/bin/python fetch_models.py          # tải model vào ~/.cache/trustcabinet-speech/models
.venv/bin/python -m speech                # nghe ở 127.0.0.1:8090
```

Cần `ffmpeg` trong `PATH` (`brew install ffmpeg`) để giải mã mp3, m4a, webm.

### Biến môi trường

| Biến | Mặc định | Ý nghĩa |
|---|---|---|
| `SPEECH_HOST` | `127.0.0.1` (image: `0.0.0.0`) | Địa chỉ lắng nghe |
| `SPEECH_PORT` | `8090` | Cổng |
| `SPEECH_MODELS_DIR` | `~/.cache/trustcabinet-speech/models` (image: `/models`) | Thư mục model |
| `SPEECH_API_KEY` | trống | Nếu đặt, mọi route trừ `/health` phải có `Authorization: Bearer <key>` |
| `SPEECH_THREADS` | `min(4, số CPU)` | Số luồng cho mỗi model |
| `SPEECH_CLUSTER_THRESHOLD` | `0.72` | Ngưỡng gộp giọng khi tách người nói, xem [Hiệu chỉnh](#hiệu-chỉnh) |
| `SPEECH_MIN_CONSISTENCY` | `0.40` | Ngưỡng "chỉ một người nói" của mẫu giọng, xem [Hiệu chỉnh](#hiệu-chỉnh) |
| `SPEECH_CLIP_MAX_GAIN_DB` | `6` | Mức tăng âm tối đa của hồ sơ `clip` |
| `SPEECH_CLIP_VAD_THRESHOLD` | `0.5` | Ngưỡng VAD của hồ sơ `clip` |
| `SPEECH_PUNCTUATION` | `1` | `0` tắt bước thêm dấu câu (để so sánh); model vẫn phải có và đúng mã băm |
| `SPEECH_NUMBERS` | `1` | `0` giữ số bằng chữ ("hai mươi ba" thay vì "23"), xem bước 8 ở [Cách chạy bên trong](#cách-chạy-bên-trong). Đo WER với đáp án viết bằng chữ thì đặt `0` |
| `SPEECH_CLIP_PROCESS` | `1` | `0` cho câu mic cá nhân và mẫu giọng chạy chung process con với bản ghi dài như trước (máy ít RAM), xem [Cách chạy bên trong](#cách-chạy-bên-trong) |
| `SPEECH_HOTWORDS_FILE` | danh sách kèm theo (`speech/hotwords.txt`) | Danh sách từ khoá ưu tiên khi giải mã; `0`/`off` tắt. Xem [Từ khoá ưu tiên](#từ-khoá-ưu-tiên-hotwords) |
| `SPEECH_HOTWORDS_SCORE` | `1.0` | Mức cộng điểm cho mỗi token khớp từ khoá; `0` cũng là tắt |
| `SPEECH_LOG_LEVEL` | `INFO` | Mức log |

## HTTP API

JSON dùng camelCase. Thân request là **byte âm thanh thô**, định dạng nào `ffmpeg` đọc được cũng
được (wav, mp3, m4a, webm/opus, ogg). Thân tối đa 512 MiB.

### `GET /health`

Không cần xác thực.

```json
{"status":"ok","models":{"asr":"gipformer-1.5-68m-fp32@96b3c83c9c39","embedding":"eres2net-base-200k@e2d2048292e0","vad":"silero-vad@9e2449e10874"}}
```

### `POST /v1/transcribe?diarize=true|false[&speakers=N][&profile=room|clip][&context=…][&run=…]`

- `diarize` mặc định `true`. Với `false`, worker chỉ cắt theo khoảng lặng, không tách người nói,
  `speaker` là `null` và `speakers` rỗng. Dùng cho bản ghi micro của riêng một người, khi đã biết
  ai nói.
- `speakers=N` (1–20): biết trước số người nói thì báo, tách sẽ chính xác hơn. Bỏ trống thì
  worker tự đoán.
- `profile` mặc định `room` (bản ghi cả phòng: tăng âm tối đa 30 dB, VAD 0.2). `clip` dùng cho một câu
  từ micro riêng của một người (SCRUM-109): tăng âm tối đa 6 dB, VAD 0.5, vì chỗ nhỏ tiếng trên micro
  riêng phần lớn là người ngồi cạnh lọt vào. Xem [Hiệu chỉnh](#tiếng-lọt-giữa-các-micro-riêng).
- `context` (tuỳ chọn, tối đa 2000 ký tự, dùng khi không quá 60 từ): câu ngay trước đó của cùng người nói. Worker đọc
  nó trước đoạn đầu tiên khi thêm dấu câu, nên một câu trình duyệt cắt ở chỗ ngắt hơi được thêm dấu câu như một câu liền, và
  trả lại câu trước đã chấm lại ở trường `context` của kết quả (`null` khi không gửi hay không dùng được).
- `run` (tuỳ chọn, chữ, số và `-`, tối đa 64 ký tự): mã bên gọi đặt cho lượt chạy này, để hỏi tiến độ ở
  `GET /v1/progress`. Backend gửi một GUID mới mỗi lượt.

```json
{
  "durationMs": 23382, "language": "vi",
  "asrModel": "gipformer-1.5-68m-fp32@96b3c83c9c39",
  "embeddingModel": "eres2net-base-200k@e2d2048292e0",
  "segments": [
    {"startMs": 31, "endMs": 5802, "speaker": "SPEAKER_00", "text": "Kính thưa các đồng chí, hôm nay chúng ta họp để thông qua kế hoạch ngân sách quý bốn.", "levelDbfs": -24.6, "wordStartsMs": [31, 311, 631, "… một mốc cho mỗi từ"], "wordConfidence": [99, 97, 64, "… một số cho mỗi từ"]}
  ],
  "speakers": [
    {"label": "SPEAKER_00", "speechMs": 11846, "embedding": [-0.051461, 0.011607, "… 512 số, độ dài 1"]}
  ]
}
```

- Nhãn `SPEAKER_00`, `SPEAKER_01`… đánh số theo thứ tự xuất hiện. Nhãn chỉ có nghĩa **trong một
  bản ghi**. Việc nhãn nào là ai do backend so với giọng mẫu, rồi thư ký xác nhận.
- Mỗi đoạn là một quãng nói liền, dài tối đa 25 giây, cắt tại chỗ ngắt hơi. Một người nói lâu thì ra
  nhiều đoạn liên tiếp cùng nhãn.
- Vector của mỗi người nói lấy từ các lượt nói dài nhất của người đó, tối đa 30 giây.
- Bản ghi im lặng trả về `segments` rỗng.
- `levelDbfs` là độ to của đoạn khi đến micro, đo **trước** bước tăng âm. Backend dùng nó để nhận ra câu
  một micro nghe lọt từ micro khác (to ở micro người nói, nhỏ ở micro bên cạnh).
- `wordStartsMs`: mốc bắt đầu (ms trong bản ghi) của từng từ trong `text`, lấy từ mốc của từng token mà Gipformer
  trả (`result.timestamps`, token mở đầu một từ mang dấu `▁`). Bước dấu câu không thêm bớt từ nên mốc vẫn khớp.
  Bước viết số gộp nhiều từ thành một ("hai mươi ba" → "23"): từ mới lấy mốc của từ đầu. `null` khi số mốc không khớp
  số từ: không bao giờ chia đều để đoán.
- `wordConfidence`: máy nhận dạng chắc đến đâu với từng từ trong `text`, theo phần trăm (0–100). Gipformer trả xác suất
  (log) của từng token nó chọn (`result.ys_log_probs`); một từ gồm nhiều token lấy token kém chắc nhất, một con số
  gộp từ nhiều từ lấy từ kém chắc nhất. `null` khi số điểm không khớp số từ, như `wordStartsMs`.
- Chữ từ model là CHỮ HOA không dấu câu. Worker thêm dấu phẩy, dấu chấm, dấu hỏi và viết hoa đầu câu
  bằng viBERT-capu (bước 7 ở [Cách chạy bên trong](#cách-chạy-bên-trong)). Một đoạn nối tiếp câu của
  đoạn trước thì bắt đầu bằng chữ thường; đoạn đầu của một lượt nói luôn viết hoa, và một đoạn bị bỏ ngỏ ngay trước
  một đoạn model viết hoa (câu mới sau chỗ ngắt hơi) được thêm dấu chấm. Tên riêng model chỉ viết hoa được một phần; còn lại thư ký
  sửa tay.

### `GET /v1/progress?run=…`

Lượt chạy có mã `run` đã đi đến đâu. Cùng xác thực như các route khác.

```json
{"state":"running","percent":42}
```

| `state` | Nghĩa |
|---|---|
| `queued` | Đã nhận, đang chờ sau một việc khác (mỗi process con mỗi lần chạy một việc) |
| `running` | Đang chạy; `percent` 0–100, chỉ tăng |
| `unknown` | Worker không có lượt nào mang mã này: đã trả kết quả, chưa gửi tới, hoặc worker đã khởi động lại |

`percent` là tổng các bước đã xong, mỗi bước tính theo phần thời gian nó thường chiếm, đo trên 12 phút bản tin
tiếng Việt (MacBook M1, 4 luồng): tách người nói 52%, chuyển chữ 32%, vector giọng 6%, dấu câu 5%, VAD 4%, giải mã 1%.
Trong mỗi bước, tiến độ chạy theo phần việc đã làm (khung giọng, phần âm thanh đã chuyển chữ, đoạn văn đã chấm câu).
Chạy không tách người nói thì các bước còn lại chia nhau cả 100%. Trọng số nằm ở `speech/progress.py`.

### `POST /v1/embed`

Mẫu giọng để đăng ký Voice ID: một người đọc một đoạn văn, dài tối đa 60 giây.

`200`:

```json
{"embedding":[-0.057129, 0.017537, "… 512 số"],"model":"eres2net-base-200k@e2d2048292e0","speechMs":9658,"rmsDbfs":-17.3,"clippedRatio":0.0,"consistency":0.823}
```

`422`: mẫu không đạt. `error` cho biết lý do, kèm các số đo được, chỉ số nào chưa đo tới thì là `null`:

| `error` | Nghĩa | Điều kiện |
|---|---|---|
| `too_long` | Dài quá | > 60 giây âm thanh |
| `too_short` | Nói ít quá | < 6 giây có tiếng nói (theo VAD) |
| `too_quiet` | Nhỏ quá | Âm lượng phần nói < −40 dBFS |
| `clipped` | Bị rè, vỡ tiếng | > 1% mẫu phần nói chạm ngưỡng ±0.99 |
| `multiple_speakers` | Có giọng người khác | Độ nhất quán < `SPEECH_MIN_CONSISTENCY` |

### Lỗi chung

| HTTP | `error` | Khi nào |
|---|---|---|
| 400 | `unreadable_audio` | `ffmpeg` không đọc được file |
| 400 | `invalid_parameter` | Tham số query sai |
| 401 | `unauthorized` | Đã đặt `SPEECH_API_KEY` nhưng thiếu hoặc sai bearer |
| 404 / 405 | `not_found` / `method_not_allowed` | Sai route hoặc sai method |
| 411 | `length_required` | Không có `Content-Length` và không dùng chunked |
| 413 | `too_large` | Thân request > 512 MiB |
| 500 | `internal` | Lỗi trong worker. Chi tiết chỉ nằm trong log |

## Cách chạy bên trong

Các bước xử lý một bản ghi:

1. `ffmpeg` giải mã về 16 kHz mono.
2. **Tăng âm trượt**: mỗi lúc, âm lượng của 1.5 giây xung quanh được kéo về khoảng −20 dBFS. Mức
   tăng tối đa 30 dB, mức giảm tối đa 12 dB. Chỗ nhỏ hơn −60 dBFS coi là im lặng nên không được
   tăng. Nhờ vậy người ngồi xa máy ghi hoặc nói qua loa ngoài không bị bước sau bỏ qua.
3. **VAD** tìm các quãng có tiếng nói. Ngưỡng để thấp (0.2) và nới mỗi quãng 0.1 giây hai bên:
   ở ngưỡng 0.5, VAD bắt đầu câu trễ và làm mất chữ đầu câu; ở 0.3, nó bỏ gần hết lời của người
   nói nhỏ.
4. **Tách người nói**: cắt mỗi quãng thành các khung 3 giây, chồng nhau 1.5 giây. Mỗi khung
   được tạo một vector giọng, rồi các khung được gom nhóm bằng FastClustering của sherpa-onnx.
   - Nhóm nào có dưới 2 giây tiếng (ho, cười, tiếng ồn) được nhập vào nhóm gần nhất.
   - Một khung lẻ khác nhãn với cả hai khung bên cạnh thì lấy theo nhãn của chúng.
   - Các khung liền nhau cùng nhãn ghép thành một lượt nói.
   - **Gộp lần hai**: mỗi nhóm được tạo một vector giọng tổng thể (tối đa 30 giây âm thanh của
     nhóm). Hai nhóm có cosine từ 0.9 trở lên là cùng một người bị tách đôi, nên được gộp lại,
     rồi các lượt liền nhau của cùng người được nối, để câu không bị cắt giữa chừng. Hai nửa giống nhau ít hơn thì để
     riêng: Voice ID đặt tên cho cả hai nếu người đó có giọng mẫu
     ([ADR-0108](../../docs/05-decisions/0108-gop-lan-hai-0-9-va-nguoi-noi-n-theo-giong-la.md)).
   - Sau đó, giọng nào có dưới 2% tổng thời lượng lời của bản ghi (khoảng một phút với buổi họp một giờ) thì từng lượt
     của nó về giọng gần nhất, so cả lượt với vector giọng tổng thể. Trên bản ghi phòng dài, các giọng nhỏ đó phần lớn là
     chỗ hai người nói chồng nhau, nên không phải một người
     ([ADR-0086](../../docs/05-decisions/0086-tach-nguoi-noi-va-chuyen-chu-mic-phong-dai.md), xem
     [Hiệu chỉnh](#cuộc-họp-dài-mic-xa-25112026)).
5. **Bỏ chỗ gần như im lặng** (chỉ hồ sơ `room`): đoạn nào khi đến micro (trước bước tăng âm) vừa
   nhỏ hơn −45 dBFS vừa nhỏ hơn trung vị các đoạn của bản ghi từ 25 dB trở lên thì bị bỏ trước khi
   chuyển chữ. Chỗ ngắt hơi hay chỗ nối hai lượt ghi được bước 2 nâng lên tới 30 dB, VAD tưởng là
   lời, và máy chuyển chữ đoán ra một chữ: trên server test có bản ghi ra hai câu "Đây." ở −50 và
   −54 dBFS, thành riêng một "Người nói", giữa các câu thật ở −19 đến −32 dBFS. Người nói nhỏ trong
   cuộc họp dùng để hiệu chỉnh chỉ thấp hơn chủ toạ 15–20 dB nên không bị bỏ, còn bản ghi nhỏ đều
   từ đầu tới cuối thì giữ nguyên. Người nói chỉ gồm các đoạn bị bỏ cũng bị bỏ theo.
6. **Chuyển chữ** từng lượt nói bằng Gipformer. Lượt dài hơn 25 giây được chia thành các phần
   bằng nhau. Mỗi lần đưa model một phần (trước đây 8 phần một lô). Một lô bị độn cho bằng phần dài nhất, và
   onnxruntime giữ lại bộ nhớ của lô lớn nhất nó từng gặp: trên bản ghi 83 phút, process con tăng từ 1,05 GB lên
   4,7 GB ở bước này (Docker, 2 CPU, 24/11/2026). Từng phần một thì bộ nhớ không tăng, bước này nhanh hơn 1,6–1,8 lần
   với 2 luồng, và WER trên cuộc họp thật 300 giây gần như không đổi (13,90% → 14,06%, chênh 2 từ trên 1216).
   Model giải mã có **từ khoá ưu tiên** (hotwords): các từ dự án nói bằng tiếng Anh như report, commit, deploy được
   cộng điểm, xem [Từ khoá ưu tiên](#từ-khoá-ưu-tiên-hotwords).

   **Xét lại người nói theo từng từ**
   ([ADR-0095](../../docs/05-decisions/0095-tach-nguoi-noi-theo-tung-tu.md)). Khung 3 giây của bước 4 nhập một câu chen
   1–2 giây vào lượt của người đang nói. Khi đã có mốc giờ từng từ, mỗi lượt từ 1,5 giây có giọng khác nói trong vòng
   5 giây được xét lại như sau:
   - pyannote segmentation-3.0 ([ADR-0096](../../docs/05-decisions/0096-pyannote-chia-doan-khi-xet-lai-tung-tu.md))
     cho biết, mỗi 17 ms trong từng đoạn 10 giây, ai trong tối đa ba người cục bộ đang nói một mình. Mỗi từ thuộc về
     người cục bộ nghe thấy nhiều nhất từ lúc nó bắt đầu.
   - Toàn bộ âm thanh của một người cục bộ trong đoạn được ghép lại và chỉ được **so** với vector giọng tổng thể của
     lượt và của tối đa 3 giọng nói gần đó, không gom nhóm lại. Chỉ đổi sang giọng khác khi giọng đó gần hơn ít nhất
     0,08.
   - Từ model không chấm được (im lặng, hai người cùng nói, người cục bộ nói chưa tới 0,5 giây) lấy kết quả của khung
     1,5 giây trượt mỗi 0,5 giây (ADR-0095): mỗi từ lấy điểm trung bình của các khung phủ lên nó.
   - Đoạn dưới 2 từ hoặc dưới 0,8 giây trả về giọng của đoạn dài hơn bên cạnh.
   - Lượt được cắt ở chỗ giọng đổi, cắt cả chữ, mốc giờ và độ chắc từng từ.

   `REFINE_WORDS=0` tắt bước này, `REFINE_SEGMENTS=0` chỉ dùng khung 1,5 giây.
7. **Dấu câu và chữ hoa** bằng viBERT-capu. Model gắn cho mỗi từ một thao tác (giữ nguyên, viết hoa,
   thêm `,` `.` `:` `?`) và đọc lại tối đa ba lần. Model luôn đọc chữ thường: chữ hoa nó gắn được giữ riêng và
   chỉ đặt vào ở cuối, cộng thêm chữ hoa cho từ đầu mỗi câu (sau `.` `?` `!`). Đọc lại chính chữ hoa của mình, model
   viết hoa luôn từ kế tiếp, và sau ba lần cả dòng thành Viết Hoa Như Tiêu Đề (buổi họp 22/11/2026). Chữ hoa dồn dày
   (từ 3 chữ hoa trong 4 từ mỗi bên) chỉ giữ khi model chắc từ 0,95; chữ hoa đứng lẻ (tên người trong câu) giữ như model
   gắn; viết hoa cả từ chỉ cho từ không dấu (từ viết tắt). Đọc to một danh sách tên màn hình, model coi mỗi cụm là tiêu
   đề và viết hoa ở 0,5–0,9 ("Đăng Nhập Nội Bộ Năng Suất Xác Thực", "Kết thúc VÀ ghi chú", buổi họp 29/11/2026). Trên
   2.760 đoạn của 13 bản gỡ băng thật: cụm viết hoa từ 3 từ liền 63 → 10, tên người gần như giữ nguyên (Hải 41 → 41,
   Huy 52 → 49); một ngưỡng chung 0,95 cho mọi chữ hoa thì mất cả tên (Huy 52 → 37, Khánh 19 → 9). Các đoạn liền nhau của cùng một người, cách nhau
   không quá 5 giây, được đọc chung thành một đoạn văn, nên chỗ ngắt hơi giữa câu không thành dấu
   chấm. Model chỉ sửa từ tại chỗ, không thêm hay bớt từ, nên mốc giờ của từng đoạn giữ nguyên;
   lỡ số từ đổi thì đoạn đó quay về cách cũ (viết hoa chữ đầu, dấu chấm cuối).
8. **Viết số bằng chữ số** (`speech/numbers.py`, [ADR-0076](../../docs/05-decisions/0076-viet-so-bang-chu-so-trong-ban-go-bang.md)),
   sau bước dấu câu vì bước đó cần đúng số từ của model. Luật tự viết, thận trọng:
   - số từ hai từ trở lên đúng ngữ pháp thì đổi: "hai mươi ba" → 23, "một trăm linh năm" → 105, "hai nghìn không trăm
     hai sáu" → 2026, "hai trăm triệu" → "200 triệu", "hai triệu năm trăm nghìn" → 2.500.000;
   - số một từ giữ chữ ("một số", "hai người", "mười phân vẹn mười"), trừ khi có đơn vị: "năm phẩy năm" → 5,5,
     "năm phần trăm" → 5%, "ba giờ" → 3 giờ ("chờ một phút" giữ), "ngày hai tháng chín" → ngày 2 tháng 9;
   - hai chữ số liền nhau là khoảng ("hai ba người", "sáu bảy triệu") nên giữ, trừ "hai mốt", "hai tư", "ba lăm" (chỉ
     hàng chục mới có các đơn vị đó) và ngày ("ngày hai hai tháng mười một" → ngày 22 tháng 11);
   - từ bốn chữ số đọc rời trở lên là mã hay năm: "hai không hai sáu" → 2026;
   - sau "thứ" một từ giữ nguyên ("thứ hai"); "hai mươi năm" → "20 năm" (25 đọc là "hai mươi lăm");
   - "từ hai hai đến hai bảy" → từ 22 đến 27; "chấm" giữa hai chữ số đơn là phiên bản: "bốn chấm năm" → 4.5;
     phút một từ sau giờ: "9 giờ mười" → 9 giờ 10, "13 giờ không năm" → 13 giờ 05;
   - dấu câu giữa hai từ cắt con số ở đó, trừ khi bước dấu câu đặt nhầm giữa một con số: sau "phẩy" ("không phẩy. bảy
     hai" → 0,72), giữa giờ và phút ("14 giờ. 25" → 14 giờ 25), trước đơn vị đứng một mình cuối dòng ("150. Trang" →
     150 trang).

   Từ 10.000 có dấu chấm phân cách, số bốn chữ số thì không, thập phân dùng dấu phẩy. Từ gộp lấy mốc của từ đầu và độ
   chắc thấp nhất, nên `wordStartsMs`, `wordConfidence` vẫn mỗi từ một số.
9. **Vector cho mỗi người nói**, để backend so với giọng mẫu.

Không dùng bộ tách người nói có sẵn của sherpa-onnx (pyannote + embedding cửa sổ 10 giây). Đo trên
cùng máy, bộ đó tốn RTF 0.3–0.5 khi chạy trực tiếp và 1.34 trong Docker. Cách trên chỉ tốn khoảng
0.06 khi chạy trực tiếp.

- Model nằm trong **process con**, mỗi process con mỗi lần chạy một việc. Tách người nói giữ GIL của Python
  trong lúc chạy, nên nếu để chung process thì cả `/health` cũng bị treo. Process HTTP chỉ chuyển
  đường dẫn file tạm và kết quả JSON qua lại. Process con chết (ví dụ hết RAM) thì request đó
  nhận `500`, request sau chạy trên process con mới.
- **Hai process con, hai làn.** Làn nặng nhận bản ghi nguyên buổi (mic phòng, tệp tải lên), chạy nhiều phút. Làn nhẹ
  nhận việc có người đang chờ: câu mic cá nhân (`profile=clip`) và mẫu giọng (`/v1/embed`). Trước đây chỉ có một
  process con, nên mỗi lần bản ghi phòng được chuyển chữ lại (8–30 phút trên server test), mọi câu mic cá nhân phải
  chờ sau nó; backend chỉ chờ 30 giây rồi bỏ, nên ngày 23/11/2026 suốt 30 phút họp không lưu được câu nào. Mỗi process
  con giữ một bản model riêng, nên làn nhẹ tốn thêm khoảng 400 MB. Process con của làn nặng chạy ở mức ưu tiên CPU thấp
  hơn (`nice` +10): trên máy 2 vCPU, câu mic cá nhân, backend, PostgreSQL và LiveKit được CPU trước. `SPEECH_CLIP_PROCESS=0`
  gộp lại một process con như cũ, cho máy thiếu RAM.

  Đo trong Docker (Linux arm64 trên MacBook M1, `--cpus 2`, `--memory 2500m`, `SPEECH_THREADS=2` như server test,
  24/11/2026), trong lúc chuyển chữ một bản ghi, cứ 15 giây gửi một câu 5 giây và đều đặn một mẫu giọng 25 giây. Cột
  "trước" và "hai process con" cùng chuyển chữ 8 đoạn một lô, để chỉ so việc tách làn; cột cuối là bản cuối cùng, chuyển
  chữ từng đoạn một (bước 6):

  | | Trước: một process con | Hai process con | Hai process con, từng đoạn một |
  |---|---|---|---|
  | Bản ghi | 20 phút, 503 s | 20 phút, 489 s | 83 phút, 2117 s (RTF 0,42) |
  | Câu mic cá nhân (5 s) | trung vị 289 s, lâu nhất 494 s | trung vị 0,6 s, 90% dưới 4,8 s, lâu nhất 6,8 s | trung vị 1,4 s, 90% dưới 5,9 s, lâu nhất 18 s |
  | Mẫu giọng (25 s) | 123–482 s | 13–15 s | 12–26 s |
  | Đỉnh process con nặng / nhẹ | 2,5 GB + 0,4 GB swap / — | 2,3 GB + 0,6 GB swap / 0,7 GB | 1,9 GB / 0,7 GB, không swap |

  Lúc rảnh, một mẫu giọng mất 5,8 giây và một câu 0,3 giây. Câu chờ lâu nhất là câu đến đúng lúc làn nhẹ đang làm một
  mẫu giọng (câu xếp hàng sau nó) hoặc đang nạp lại model sau mẫu giọng. Bản ghi 83 phút với 8 đoạn một lô cần 4,7 GB
  khi không giới hạn RAM, và với hai process con trong 2500m thì process con nặng bị hết bộ nhớ giữa chừng; từng đoạn
  một thì cả hai process con vừa trong 2500m. Một câu hay mẫu giọng chạy bên cạnh lấy bớt CPU của bản ghi: chạy một
  mình, bản ghi 83 phút (8 đoạn một lô) mất 1674 s.
- Request đến khi làn của nó đang bận sẽ **xếp hàng**, không bị từ chối.
- **Bên gọi ngắt kết nối thì dừng.** Trong lúc chạy `/v1/transcribe`, process HTTP cứ nửa giây xem kết nối còn không;
  bên gọi đã đóng thì báo process con qua một danh sách số việc đã huỷ dùng chung, và process con dừng ở bước kế tiếp
  (giữa hai khung giọng, hai câu, hai đoạn văn), việc đang xếp hàng sau được chạy ngay. Backend đóng kết nối khi
  lượt mic phòng mới đến lúc bản cũ còn đang chạy. Đo trên máy dev: bên gọi ngắt ở giây thứ 6 của một bản ghi 9 phút, worker
  dừng chưa tới nửa giây sau đó, và request kế tiếp chạy ngay.
- **Tiến độ đi theo chiều ngược lại.** Mỗi process con ghi (số việc, phần nghìn đã xong) vào một cặp số dùng chung của
  riêng nó mỗi khi một bước báo tiến độ; process HTTP đọc các cặp đó khi backend hỏi `GET /v1/progress`. Việc đã nhận mà
  chưa process con nào đang chạy là `queued`.
- **Khởi động lại process con sau mỗi bản ghi dài.** Sau một việc không phải câu mic cá nhân (bản ghi phòng, tệp tải
  lên), khi không còn việc nào đang chạy hay chờ, process HTTP tắt process con và mở process mới. Process cũ giữ phần
  bộ nhớ của lần chạy dài (vùng nhớ của onnxruntime, âm thanh đã giải mã, các khung tách người nói) suốt đời nó. Trên
  server test ngày 23/11/2026, sau bản ghi 35 phút nó vẫn giữ 2,4 GB RAM và 1,8 GB swap khi rảnh, nên lần chạy sau
  chậm vì phải đọc swap. Process mới chỉ giữ model; nạp model mất khoảng 6 giây, request đến trong lúc đó chờ. Mỗi làn
  khởi động lại process con của riêng nó: câu mic cá nhân không bao giờ làm process nào khởi động lại; một mẫu giọng làm
  process con của làn nhẹ to thêm khoảng 300–400 MB nên làn nhẹ khởi động lại sau đó (khoảng 3 giây, câu đến trong lúc
  đó chờ). Khi chỉ có một process con (`SPEECH_CLIP_PROCESS=0`), chỉ bản ghi dài làm nó khởi động lại, như trước.

## Kiểm thử

```bash
python -m unittest discover -s workers/speech/tests   # không cần model, chỉ cần numpy
```

CI chạy lệnh này (job *Speech worker — unit tests*) mỗi khi PR đổi `workers/speech/`.

Kiểm tra đầu cuối với model thật, chạy trên máy dev, CI không có model:

```bash
cd workers/speech && .venv/bin/python selfcheck.py <thư mục audio>
```

Thư mục cần `enrolA.wav` và `enrolB.wav` (mỗi file một giọng, 8–30 giây) và `meeting.wav` (hai giọng
đó nói xen kẽ). Selfcheck kiểm tra:

- tách ra đúng 2 người nói;
- mỗi người khớp đúng một mẫu giọng;
- mẫu ghép hai giọng bị từ chối là `multiple_speakers`.

Đo chất lượng trên giọng thật (VIVOS, giọng của nhóm, một cuộc họp có bản gỡ băng): xem
[eval/](eval/README.md). Các số trong mục dưới đều đo bằng các script đó. Đáp án viết số bằng chữ, nên đo WER thì chạy
worker với `SPEECH_NUMBERS=0`.

## Hiệu chỉnh

### Tiếng lọt giữa các micro riêng

Họp trực tiếp theo micro từng người, laptop nào cũng nghe người ngồi cạnh. Đo bằng
[`eval/bleed.py`](eval/README.md#4-tiếng-lọt-giữa-các-micro-riêng) trên cuộc họp tổng hợp từ VIVOS (2–3
người, mỗi người một laptop, tiếng người khác nhỏ hơn 3–30 dB, câu cắt bằng chính `clipCutter.ts` của
web, AGC trình duyệt tắt như sản phẩm). Từ trùng tính trên tổng số từ chuẩn, nên có thể quá 100 % khi 3
micro cùng nghe một câu.

| Cấu hình | Từ trùng (bộ chính, 1.851 từ) | Từ trùng (bộ kiểm chứng, 1.720 từ) | Mất lời thật | Lời chủ micro được ghi |
|---|--:|--:|--:|--:|
| Trước: hồ sơ `room`, không đánh dấu | 114,4 % | 103,5 % | 0 % | 0,955 / 0,941 |
| Sau: hồ sơ `clip` + đánh dấu của backend (`SpeechClipFold`) | 35,7 % | 30,1 % | 0 % | 0,957 / 0,938 |

Ngưỡng VAD của hồ sơ `clip` chọn trên bộ chỉnh riêng (seed 100–104): 0.2 / 0.35 / 0.5 / 0.65 còn 38 / 36 /
35 / 33 % từ trùng sau khi đánh dấu, lời chủ micro giữ 0.96, người nói nhỏ (−38 dBFS) không mất lời.
Chọn 0.5 như AI-eCabinet. Phần còn lại phần lớn là hai laptop cách đều người nói: hai bản to gần bằng nhau
nên không đoán được bản nào là thật (AI-eCabinet dùng thêm giọng mẫu cho trường hợp này).

Độ nhất quán của mẫu giọng được tính như sau:

1. Cắt phần có tiếng nói thành các khung khoảng 2 giây, tối đa 6 khung, rải đều.
2. Tạo vector giọng cho từng khung.
3. Lấy cosine **thấp nhất** giữa hai khung bất kỳ.

Đo trên giọng thật của tập test VIVOS (19 người) và trên giọng tổng hợp (macOS `say`). Mỗi mẫu
thật ghép 4 câu, khoảng 15 giây ([eval/](eval/README.md)):

| Loại mẫu | Số mẫu | Thấp nhất | Trung vị | Cao nhất | Lọt qua ở 0.40 | Lọt qua ở 0.60 |
|---|---|---|---|---|---|---|
| Thật, một người | 94 | 0.462 | 0.623 | 0.741 | **100%** | 62% |
| Thật, hai người mỗi người một nửa | 50 | −0.124 | 0.123 | 0.468 | **2%** | 0% |
| Thật, người thứ hai chen 1 câu (~25%) | 50 | −0.035 | 0.135 | 0.693 | 8% | 8% |
| Tổng hợp, một giọng | 9 | 0.732 | 0.798 | 0.857 | 100% | 100% |
| Tổng hợp, hai giọng | 9 | 0.265 | 0.361 | 0.584 | 44% | 0% |

Ngưỡng ban đầu **0.60** được chỉnh trên giọng tổng hợp. Trên giọng thật, nó từ chối 38% mẫu của
người nói một mình: 5/19 người VIVOS không đăng ký được. Ngưỡng **0.40** giữ đủ mẫu thật, và chỉ một
trong 50 mẫu hai người lọt qua.

Trường hợp người thứ hai chỉ chen một câu thì lọt 8% ở mọi ngưỡng. Lý do là 6 khung đo không phải
lúc nào cũng rơi trúng câu chen. Một câu lẫn như vậy không đổi được vector của cả mẫu: vector vẫn là
của người chủ. Giọng mẫu ghi qua màn "Giọng nói của tôi" đọc một đoạn 20–30 giây, dài hơn mẫu
VIVOS, nên điểm sẽ cao hơn. Nếu mẫu thật của nhóm vẫn bị từ chối nhiều, chỉnh
`SPEECH_MIN_CONSISTENCY` mà không phải sửa code.

**Voice ID trên giọng thật.** Đo trên 24 cuộc họp giả lập từ tập test VIVOS (19 người, 33 phút mỗi bộ,
[eval/](eval/README.md)). Bộ "khác kênh" cho cuộc họp đi qua tiếng vọng phòng, tiếng ồn và nén mp3,
còn giọng mẫu để sạch. Gợi ý theo luật của backend (`SpeakerMatcher`, khoảng cách 0.1):

| Bộ | WER | Gán đúng người | Ngưỡng gợi ý | Lời người đã đăng ký được gọi đúng tên | Gọi sai tên | Người lạ bị gán tên |
|---|---|---|---|---|---|---|
| Sạch | 5.0% | 99.8% | 0.5 | 97.3% | 3.3% | 15.6% |
| Sạch | | | **0.6** | **97.3%** | **0.1%** | **0%** |
| Khác kênh | 6.0% | 99.9% | 0.5 | 98.4% | 3.1% | 15.1% |
| Khác kênh | | | **0.6** | **98.4%** | **0%** | **0%** |
| Khác kênh | | | 0.65 | 90.2% | 0% | 0% |
| Khác kênh | | | 0.7 | 71.0% | 0% | 0% |

"Người lạ" là người nói nhưng không có trong danh sách được gợi ý. Ở 0.5 thì người lạ bị gọi bằng tên
người khác; ở 0.6 thì không, và cũng không bỏ sót thêm ai. Từ 0.65 trở lên, bộ "khác kênh" bắt đầu bỏ
sót người. Vì vậy backend mặc định dùng `VoiceId:SuggestThreshold = 0.6`. Ngày 21/11/2026 mọi ngưỡng `VoiceId:*` bị hạ
xuống 0.5 rồi được trả lại sau buổi thử cùng ngày ([ADR-0074](../../docs/05-decisions/0074-nguong-tach-nguoi-noi-va-voice-id-sau-buoi-thu-21-11.md)).

Giọng thứ hai của cùng một người phải đạt `VoiceId:SecondVoiceThreshold = 0.7`, và từ `VoiceId:AutoAssignThreshold =
0.6` (bằng ngưỡng gợi ý từ 22/11; 0.7 ngày 21/11, trước đó 0.75) máy tự gán tên ([ADR-0045](../../docs/05-decisions/0045-may-tu-gan-ten-khi-giong-khop-ro.md)). Giọng còn
chưa có tên mà giống giọng đầu của một người từ `VoiceId:InheritVoiceThreshold = 0.8` thì nhận người đó
([ADR-0050](../../docs/05-decisions/0050-giong-gan-trung-nhan-cung-ten.md), đo bằng `evaluate.py --inherit`), khi người
đó cũng là người nó khớp nhất theo giọng mẫu ([ADR-0108](../../docs/05-decisions/0108-gop-lan-hai-0-9-va-nguoi-noi-n-theo-giong-la.md)). Số đo và lý do
chọn nằm trong [13-nhan-dien-giong-noi.md](../../docs/03-api/13-nhan-dien-giong-noi.md#gợi-ý-và-gán-tên-trong-bản-gỡ-băng).

**Tách người nói và chuyển chữ** được đo trên hai loại âm thanh:

- 20 đoạn tổng hợp: 9 đoạn một giọng, 9 đoạn hai giọng, `meeting.wav` và 1 đoạn bốn giọng. Một
  đoạn tính là đúng khi số nhóm có từ 2 giây tiếng trở lên bằng đúng số người nói.
- Một bản ghi cuộc họp thật 5 phút, 4 người, thu bằng một máy (mp3 16 kHz), kèm bản gỡ băng có
  mốc giờ và nhãn người nói dùng làm đáp án. Hai người ngồi xa máy ghi, nói nhỏ hơn người chủ trì
  15–20 dB. Bản ghi không nằm trong repo vì là dữ liệu cá nhân.

| Bước | Đoạn tổng hợp đúng | Cuộc họp thật: WER | Lời của hai người nói nhỏ được chuyển chữ | Số nhãn cho 4 người |
|---|---|---|---|---|
| Khung 1.5 giây, ngưỡng 0.5, VAD 0.3 (bản đầu) | 20/20 | — | — | 22 |
| Khung 3 giây, gộp lần hai ở 0.85 | 17/20 | 34.9% | 10–12% | 4, nhưng chỉ nhận ra 2 người thật |
| **Thêm tăng âm trượt, VAD 0.2** | **17/20** | **16.1%** | **84–91%** | **6, nhận ra cả 4 người** |

- WER tính trên chữ thường, bỏ dấu câu và các tiếng đệm "ờ, ừ, ừm, à, ạ". Chữ số trong đáp án
  được đọc thành chữ.
- Với cấu hình cuối, phần thời gian được gán đúng người (theo đáp án) là 68%. Gần hết phần sai là
  một đoạn liền 63 giây ở cuối: đáp án ghi là người chủ trì, còn worker gán cho người phụ trách
  pháp lý.
- Tăng âm trượt không biến tiếng ồn thành chữ: tệp im lặng và tiếng ồn trắng ở −50 dBFS và
  −35 dBFS đều ra 0 đoạn. `meeting.wav` trộn ồn ở SNR 15 dB vẫn ra đúng 2 người, 4 câu.

Bản đầu chỉ chỉnh trên giọng tổng hợp, và giọng thật không giống vậy. Trong cuộc họp thật mọi
người nói cùng một phòng, qua cùng một micro, nên giọng người này với người kia gần nhau hơn hẳn.
Với khung 1.5 giây, cosine giữa hai người khác nhau có trung vị 0.53, so với 0.32 ở giọng tổng
hợp. Khung 3 giây cho vector ổn định hơn: hai khung liền nhau của cùng một người đạt cosine 0.89.

Ở bước gộp lần hai, hai nhóm lớn của cùng một người có cosine 0.94. Với các nhóm ngắn (4–10 giây)
thì vector không còn tin được: hai nhóm cùng một người chỉ đạt 0.36–0.81, trong khi hai người
khác nhau có cặp tới 0.73. Ngưỡng 0.85 vì vậy chỉ gộp khi gần như chắc chắn. Tách thừa một người
thành hai nhãn ít hại hơn gộp nhầm hai người: thư ký gán được cả hai nhãn cho cùng một người.

**Phòng họp thật của nhóm, 21/11/2026** ([ADR-0074](../../docs/05-decisions/0074-nguong-tach-nguoi-noi-va-voice-id-sau-buoi-thu-21-11.md)).
Hai bản ghi mic phòng của buổi thử: *test mic* (15 phút, 4 người cùng phòng, có tiếng quán cà phê) và *họp kết hợp*
(9 phút, 3 người cùng phòng, người thứ tư nói qua loa laptop). Ở ngưỡng cũ 0.5 / 0.85, máy ra 41 và 15 giọng, đúng như
trên server. Đo lại bằng chính code worker, chỉ bỏ bước chuyển chữ (`tune.py`, không nằm trong repo vì bản ghi là dữ liệu
cá nhân); "đúng người" là mỗi giọng chỉ gồm lời của một người, đối chiếu theo thời gian với cấu hình có điểm giọng mẫu:

| Gom nhóm / gộp lần hai | *test mic*: số giọng (≥ 10 giây) | *họp kết hợp*: số giọng (≥ 10 giây) | Ghi chú |
|---|---|---|---|
| 0.5 / 0.85 (cũ) | 41 (14) | 15 (3) | |
| 0.6 / 0.8 | 19 (8) | 8 (3) | |
| 0.7 / 0.8 | 14 (7) | 6 (5) | *test mic* có một giọng trộn lời Lộc và Hải |
| **0.72 / 0.8** | **12 (6)** | **5 (4)** | mỗi giọng một người; người tách đôi là Lộc, Trường Huy |
| 0.75 / 0.8 | 10 (6) | 4 (4) | mỗi giọng một người |
| 0.78 / 0.8 | 9 (6) | 3 (3) | *họp kết hợp*: Khánh bị gộp vào Hải |
| 0.8 / 0.85 | 9 (7) | 4 (4) | *họp kết hợp*: Khánh bị gộp vào Hải |

Ngưỡng gom nhóm không đổi đều theo một chiều: 0.65 cũng gộp Khánh vào Hải ở *họp kết hợp*, trong khi 0.7–0.75 thì không.
Chọn 0.72, cách chỗ gộp nhầm người ở 0.78 một khoảng. Trong phòng đó, giọng Khánh và Hải giống nhau 0.73; hai nửa của
cùng một người giống nhau 0.75–0.82, nên gộp lần hai hạ từ 0.85 xuống 0.8 (vẫn trên mức 0.745 của hai người khác nhau đo
ngày 31/10). Người bị tách đôi dưới 0.8 vẫn hiện hai giọng; Thư ký gán cùng tên là gộp lại. Đo lại trên buổi thử sau.

Ba đoạn tổng hợp còn sai đều là các cặp giọng nữ tiếng Anh của macOS (Samantha, Karen, Moira),
gần như giống hệt nhau.

### Từ khoá ưu tiên (hotwords)

Khi giải mã, sherpa-onnx cộng điểm cho các nhánh đang đi theo một từ trong danh sách
([`speech/hotwords.txt`](speech/hotwords.txt), `speech/hotwords.py`). Model không đổi, không tốn thêm RAM. Danh sách là
các từ dự án nói bằng tiếng Anh: report, commit, deploy, test case, local, BR, UC, API… Gipformer viết từ mượn tiếng Anh bằng
chữ cái tiếng Anh ("REPORT", "DATA" ra đúng như vậy) nhưng hay ra âm tiết Việt khi người nói đọc lướt ("COMM", "REPOT",
"DEPROID"); cộng điểm kéo các chỗ đó về đúng từ. Áp dụng cho cả hai hồ sơ `room` và `clip` vì chúng dùng chung một
bộ giải mã. `SPEECH_HOTWORDS_FILE=0` tắt hẳn.

**Đo trên bản ghi mic phòng của buổi họp thử 23/11/2026** (3–4 người cùng phòng nói chuyện tự nhiên, nhiều từ IT): hai đoạn
5 phút (phút 0–5 và 11:31–16:31), cắt bằng chính hồ sơ `room` của worker thành 87 đoạn, đáp án 1.654 từ, đo bằng
[`eval/hotwords_wer.py`](eval/README.md#5-từ-khoá-ưu-tiên-hotwords-và-cách-giải-mã-trên-mic-phòng), giải mã từng đoạn một
(`RECOGNISE_BATCH = 1`).

Đáp án là **đáp án bạc, do máy làm rồi người sửa**, không phải bản gỡ băng nghe lại từ đầu. Whisper large-v3 (whisper.cpp
trên Mac M1) không làm đáp án trực tiếp được: chạy cả đoạn thì lặp một câu hàng chục lần, chạy từng đoạn thì 21/87 đoạn ra
câu chào cuối video YouTube ("Hãy subscribe cho kênh…") thay cho lời thật. Đáp án được dựng từng đoạn bằng cách đối chiếu
Whisper, Gipformer và ngữ cảnh: khác bản Whisper 893 từ, khác bản Gipformer (chưa có từ khoá) 180 từ. Vì gần bản Gipformer
hơn, WER tuyệt đối của Gipformer ở đây **thấp hơn thực tế**, và chỗ nào hai bản đều không nghe rõ thì đáp án giữ cách đọc
của Gipformer không từ khoá, nên phép đo nghiêng về phía *không* dùng từ khoá. Sau khi xem các bản có từ khoá, ba chỗ
được phân xử lại theo Whisper và ngữ cảnh (hai chỗ theo bản có từ khoá, một chỗ ngược lại).

| Cấu hình | WER | CER | Từ trong danh sách ra đúng |
|---|--:|--:|--:|
| Gipformer, không từ khoá (trước) | 14,4 % | 12,2 % | 49/79 |
| **Danh sách kèm theo, điểm 1.0 (chọn)** | **14,4 %** | **12,3 %** | **54/79** |
| Danh sách kèm theo, điểm 1.5 | 14,8 % | 12,6 % | 55/79 |
| Danh sách kèm theo, điểm 2.0 | 15,0 % | 12,9 % | |
| Thêm 10 từ họp tiếng Việt (biên bản, dự thảo, biểu quyết…), điểm 1.0 / 1.5 / 2 / 3 | 14,9 / 15,1 / 15,4 / 16,4 % | 12,6 / 12,9 / 13,2 / 14,3 % | |
| Chỉ 10 từ họp tiếng Việt, điểm 1.0 | 14,9 % | 12,5 % | |
| `max_active_paths` 8 (mặc định 4), không từ khoá | 14,3 % | 12,3 % | |
| `max_active_paths` 8 + danh sách, điểm 1.0 | 14,4 % | 12,4 % | |
| `blank_penalty` 0.5 | 17,0 % | 14,7 % | |
| Whisper large-v3, từng đoạn, không ngữ cảnh (chỉ để tham khảo, không triển khai được) | 53,9 % | 47,7 % | |

Lô 8 đoạn như trước #512 cho 16,8 % trên cùng đáp án; `max_active_paths` 2 và `blank_penalty` 1.0 đo ở lô 8 đều tệ hơn
(18,1 % và 20,2 %).

- **Chọn danh sách kèm theo ở điểm 1.0**: WER giữ nguyên, số từ trong danh sách ra đúng tăng từ 49 lên 54 trên 79 (commit,
  report, deploy, detect, mic, local), thêm 2 chỗ ra nhầm "BR". Điểm cao hơn được thêm một hai từ nhưng đổi cả những từ xung
  quanh, WER tăng. Từ họp tiếng Việt thì model vốn đã nhận đúng; cộng điểm chỉ chèn thêm "chủ", "họp", "tài liệu" lạc chỗ,
  nên không đưa vào.
- **Giữ nguyên cách giải mã**: `max_active_paths` 8 chỉ hơn một từ, `blank_penalty` làm tệ hơn.
- Hai từ dự án không sửa được bằng từ khoá: "voice" người nói đọc thành "voi" và "bug" thành "bấc/bức", model viết đúng
  các âm tiết đó dù được cộng điểm bao nhiêu.
- Tốc độ: từ khoá không làm chậm bước chuyển chữ (riêng bước này, 506 giây lời của hai đoạn, MacBook M1, 2 luồng, lấy lần nhanh nhất trong 3 lần chạy xen kẽ: RTF 0,020 không từ khoá, 0,019 có từ khoá).
- **Lời đọc thường không bị ảnh hưởng**: tập test VIVOS (760 câu đọc, 45 phút, 7.623 từ) qua hồ sơ `clip` cho WER khoảng 4,9 % cả khi có lẫn khi không có từ khoá; chia bốn phần thì từng phần bằng nhau tới 0,1 %.

**Thêm tên công nghệ và tên riêng (20/12/2026, [ADR-0114](../../docs/05-decisions/0114-tu-dien-ten-rieng-cho-du-thao-va-them-tu-khoa.md)).**
Đo trên bản ghi mic phòng buổi tập thuyết trình 20/12 (bốn đoạn, 17 phút), danh sách mới ở mức 1.0 sửa được "unit", "GitHub
Actions", "Redis" và câu giá "mười hai triệu bốn trăm tám mươi nghìn đồng"; tên sản phẩm (TrustCabinet, TrustSoft, BKAV
eCabinet, React 19) vẫn ra âm tiết Việt ("chất kinet", "trước shop", "ghét mười chín"). Cộng riêng các tên đó lên 4 thì ra
chữ cụt ("TRUST") và "REACT" ở chỗ không ai nói, nên không dùng; dự thảo AI sửa các tên này bằng từ điển thay vào đó.
Trên VIVOS (760 câu, hồ sơ `clip`) WER 4,7% và CER 2,8% với cả danh sách cũ lẫn mới.

Từ khoá riêng của từng cuộc họp (tên người tham dự, từ trong tên cuộc họp) chưa làm. sherpa-onnx đã cho truyền từ khoá
theo từng luồng (`create_stream(hotwords=…)`, cộng thêm vào danh sách chung), nên phần worker chỉ là một tham số mới của
`/v1/transcribe`; phần lớn việc nằm ở backend (gửi danh sách) và ở việc đo lại, vì tên riêng tiếng Việt là từ thường
("Hải", "Lộc") và dễ kéo nhầm. Đáng thử sau buổi bảo vệ.

### Cuộc họp dài, mic xa (25/11/2026)

Mic phòng buổi họp 24/11/2026 (62 phút, laptop trên bàn, −40 dBFS, nói tự nhiên, chen ngang) ra 20–25 "Người nói" cho
6–7 người, và nhiều từ máy không chắc. Cuộc họp thật không có đáp án ai nói lúc nào, nên đo trên các cuộc họp tổng hợp có
đáp án chính xác: câu đọc VIVOS đặt vào một phòng xa (`eval/far_meeting.py`: mỗi người một khoảng cách và độ vang, một
người qua loa laptop, ồn, rì rầm, 15–25% lượt nói chồng, người chỉ nói vài giây) và các cuộc họp ngắn của
`vivos_dataset.py`; đo bằng chính code worker (`eval/meeting_bench.py`, [eval/](eval/README.md#6-cuộc-họp-dài-mic-xa-tách-người-nói-và-chuyển-chữ-cả-buổi)).
Quyết định và các phương án đã thử: [ADR-0086](../../docs/05-decisions/0086-tach-nguoi-noi-va-chuyen-chu-mic-phong-dai.md).

Trên cuộc họp dài, gom nhóm để lại một đuôi nhóm nhỏ 3–124 giây bên cạnh người thật, phần lớn có độ thuần chỉ khoảng 0,5:
khung hai người nói chồng nhau, giọng nửa người này nửa người kia, không đủ giống ai để gộp lần hai (0,8) nhận. Hai thay
đổi:

1. Nhóm dưới **2% tổng thời lượng lời** (khoảng một phút trong buổi họp một giờ; dưới 2 giây với cuộc họp vài phút nên
   luật 2 giây cũ vẫn quyết định) về người gần nhất (`MIN_SPEAKER_SHARE`). Ngưỡng gom nhóm 0,72 và gộp lần hai 0,8 giữ
   nguyên: chúng được chỉnh trên giọng thật cùng phòng, còn giọng VIVOS khác nhau rõ hơn giọng thật.
2. Chuyển chữ bằng **Gipformer bản gốc fp32** thay bản int8: bản int8 mất từ nhiều hơn ở chỗ xa và ồn.

| Bộ | WER trước → sau | CER trước → sau | DER trước → sau | Giọng trước → sau / người (≥ 30 giây) |
|---|--:|--:|--:|---|
| far-long (3 × 30–36 phút, 7 người) | 9,5% → **8,4%** | 7,2% → 6,4% | 16,2% → **13,3%** | 42 → **18** / 21 (18) |
| far-hard (2 × 50–52 phút, 6 người, ồn 10 dB) | 10,8% → **10,2%** | 8,2% → 7,9% | 18,1% → **16,5%** | 26 → **10** / 12 (8) |
| far-test (3 × 8–9 phút, người của VIVOS test) | 12,0% → **11,1%** | 8,8% → 8,3% | 21,0% → 20,4% | 26 → 18 / 18 (14) |
| vivos-room (12 × 2–4 phút) | 6,2% → **5,9%** | 3,7% → 3,5% | 27,4% → 27,4% | 52 → 52 / 61 |
| vivos-clean (12 × 2–4 phút) | 5,1% → 5,1% | 3,1% → 3,1% | 19,6% → 19,6% | 60 → 60 / 61 |

- WER/CER trên chữ của máy chuyển chữ, bỏ dấu câu, số viết bằng chữ, có từ khoá ưu tiên. DER kiểu NIST, không chừa biên,
  mỗi giọng ứng nhiều nhất một người. DER hai bộ `vivos-*` cao vì đáp án gồm cả khoảng lặng hai đầu mỗi câu.
- Cái giá: người chỉ nói 2–15 giây giữ được nhãn riêng ở 5/10 trường hợp trước, 1/10 sau; lời họ nằm dưới giọng người gần
  nhất cho tới khi Thư ký sửa.
- Riêng model (cùng đoạn cắt): VIVOS test 4,9% → 4,7%, VietMed (nói tự nhiên, 573 câu) 24,0% → 23,6%, VietMed phát qua
  phòng xa 23,0% → 22,1%, far-test 11,6% → 10,9%. Hai model tiếng Việt khác của sherpa-onnx (zipformer-vi 2025-04-20 huấn
  luyện trên 70 nghìn giờ, Zipformer 30M) ngang hoặc tệ hơn Gipformer int8.
- Tốc độ cả lượt (dấu câu, viết số, từ khoá; M1, 4 luồng, process chạy nền): 50 phút RTF 0,133 → 0,137, 8 phút 0,139 →
  0,153; bộ nhớ đỉnh 1,49 → 1,63 GB. Bước chuyển chữ chậm hơn khoảng 45%, nhưng ít giọng hơn thì các bước theo giọng nhanh
  hơn.

**Gộp sau gộp lần hai, theo lượt (25/11/2026).** Bản đầu gộp từng khung 3 giây trước gộp lần hai. Trên buổi họp 24/11 nó
dời 15% số khung (khoảng 13 phút lời) vào các nhóm lớn; các nhóm bị lẫn đó không còn đạt 0,8 của gộp lần hai, nên một
người nói 17 phút ra ba giọng (11, 4 và 2 phút) và Thư ký phải gán cả ba cho cùng một người. Gộp sau gộp lần hai, từng
lượt theo cả lượt, người đó còn một giọng 17 phút, vẫn 8 giọng. Trên bộ tổng hợp (chỉ phần tách người nói, `--diar-only`):

| Bộ | DER gộp theo khung → theo lượt | Giọng / người | Người nói rất ít giữ nhãn riêng |
|---|--:|---|---|
| far-long | 13,3% → 13,3% | 18 → 18 / 21 | 0/3 → 0/3 |
| far-hard | 16,5% → **16,0%** | 10 → 10 / 12 | 1/4 → 1/4 |
| far-test | 20,4% → **20,2%** | 18 → 18 / 18 | 0/3 → 1/3 |
| vivos-room | 27,4% → 27,4% | 52 → 52 / 61 | — |

Hai người nói đan nhau trong 2–3 giây (một câu chen, một tiếng "có") từng ra một lượt của một người, vì giọng được xét
theo khung 3 giây. Từ 30/11/2026, bước xét lại theo từng từ ([ADR-0095](../../docs/05-decisions/0095-tach-nguoi-noi-theo-tung-tu.md))
tách được câu chen từ khoảng 0,8 giây và hai từ trở lên. Từ cùng ngày, các từ được chia theo người nói cục bộ của
pyannote segmentation ([ADR-0096](../../docs/05-decisions/0096-pyannote-chia-doan-khi-xet-lai-tung-tu.md)). Đo trên
bộ tổng hợp, chạy cả chuyển chữ (DER / gán nhầm người; WER không đổi: 11,0% và 10,5%):

| Bộ | Không xét lại | Khung 1,5 giây (ADR-0095) | pyannote + khung 1,5 giây (ADR-0096) |
|---|--:|--:|--:|
| far-test (3 cuộc, 8–9 phút) | 20,2% / 7,2% | 19,5% / 6,6% | **19,0% / 6,0%** |
| far-hard (2 cuộc, 13 phút, 25% nói chồng) | 18,6% / 8,0% | 17,7% / 7,0% | **17,0% / 6,3%** |

Chưa xử lý: hai người nói **cùng lúc** vẫn ra một giọng cho mỗi từ, vì máy chuyển chữ chỉ ra một chuỗi từ. pyannote
nhận ra chỗ nói chồng nhưng không tách được chữ; muốn tách cần một model tách nguồn âm trước khi chuyển chữ.

### Gộp lần hai trên 16 bản ghi phòng thật (12/12/2026)

Buổi bảo vệ 03/12/2026 ra sai tên ở gộp lần hai 0.8: hai cặp người bị gộp (Hải với Khánh ở 0.84, một thầy chưa có tài
khoản với thầy Lâm ở 0.81), rồi Voice ID đặt cho mỗi giọng gộp tên một trong hai người
([ADR-0108](../../docs/05-decisions/0108-gop-lan-hai-0-9-va-nguoi-noi-n-theo-giong-la.md)). Đo lại trên 16 bản ghi mic
phòng trên server từ 20/11 đến 03/12/2026, chép vào thư mục tạm và xoá sau khi đo: gom nhóm một lần, rồi chạy lại bước
gộp và bước nhập giọng nhỏ ở từng ngưỡng. Điểm so với giọng mẫu tính trong container app. "Người thật" của một nhóm
trước khi gộp là người khớp nhất, khi người đó từ 0.6 trở lên và hơn người thứ hai 0.05.

Giống nhau giữa các nhóm (mỗi nhóm từ 10 giây, cả hai có người thật): hai người khác nhau tới **0.844** (Lộc và Nguyễn
Quang Huy, 22/11), 6 cặp từ 0.8; hai nửa của cùng một người 0.80–0.93, 24 cặp từ 0.86, 2 cặp từ 0.9.

| Gộp lần hai | Số giọng | Giây đặt đúng tên | Giây đặt **sai** tên | Giây có người thật mà không tên |
|---|--:|--:|--:|--:|
| 0.8 (cũ) | 90 | 18 855 | 562 | 1 110 |
| 0.86 | 120 | 18 330 | 72 | 1 906 |
| **0.9** | **137** | **17 948** | **72** | **2 180** |
| không gộp | 139 | 18 728 | 72 | 1 324 |

72 giây sai còn lại ở mọi ngưỡng là một giọng không qua bước gộp (*Cuộc họp LiveKit 29/11*: khớp Lộc 0.74, máy đặt Trường
Huy 0.63 vì Lộc đã có giọng khác). Từ 0.86 không còn giây sai do gộp, nhưng 0.86 chỉ cách 0.844 của hai người khác nhau
0.016; 0.9 cách 0.056 mà vẫn gộp hai nửa gần như chắc chắn. Giây đúng tên ở 0.9 thấp hơn khi không gộp vì bước nhập
giọng nhỏ đổi giọng đầu của một người (22/11: Lộc 856 giây mất tên khi giọng 13 của Lộc được chọn làm giọng đầu), không
phải do gộp nhầm. Số "Người nói N" mỗi bản ghi gần như không đổi (0.8 → 0.9: từ bớt 1 đến thêm 6, nhiều nhất ở *Test họp kết hợp
24/11*, nơi đa số lời không khớp giọng mẫu nào).

## Hiệu năng

Đo trên MacBook M1 (16 GB), 4 luồng:

| Việc | Âm thanh | Chạy trực tiếp (venv) | Trong Docker (Linux arm64) |
|---|---|---|---|
| Chuyển chữ + tách người nói | 23 s wav, tổng hợp | 2.1 s (RTF 0.09) | — |
| Chuyển chữ + tách người nói | 94 s m4a | 9.3 s (RTF 0.10) | — |
| Chuyển chữ + tách người nói | 300 s mp3, cuộc họp thật | 23 s (RTF 0.08) | 78 s (RTF 0.26) |
| Chuyển chữ + tách người nói | 608 s mp3 | 43 s (RTF 0.07) | 132 s (RTF 0.22), RAM đỉnh 1.5 GB |
| Chỉ chuyển chữ | 23 s | 0.5 s (RTF 0.02) | — |
| Vector mẫu giọng | ~10 s | ~0.4 s | — |
| Riêng bước dấu câu | 880 từ | 1.3 s (~680 từ/giây) | — |

RTF là thời gian xử lý chia cho độ dài âm thanh. Thời gian tăng tuyến tính theo độ dài. Bước dấu câu
thêm khoảng 2% thời gian (cuộc họp thật 300 s: 20.7 s → 21.2 s) và khoảng 270 MB RAM, WER không đổi
(16.1%) vì model không đổi từ nào. Với RTF
0.25, một giờ họp mất khoảng 15 phút. Container lúc rảnh dùng khoảng 700 MB RAM (hai process con, mỗi process
khoảng 385 MB, đo 24/11/2026; trước khi có dấu câu và làn nhẹ là 260 MB). Process con giữ lại bộ nhớ đã dùng cho
tới khi được khởi động lại (xem [Cách chạy bên trong](#cách-chạy-bên-trong)). Docker ở
đây chạy trong máy ảo Linux của Docker Desktop (8 CPU), chậm hơn chạy trực tiếp khoảng 3 lần.

Chưa đo trên máy chủ x86.

# Đo tải phòng họp trực tuyến và ghi âm

Bộ script đo xem server chịu được bao nhiêu khi nhiều người cùng vào phòng gọi, cùng nói (ghi âm theo micro từng
người, SCRUM-109) và cùng bật mic phòng (ADR-0041). Không chạy trong CI; chạy tay khi cần số liệu, rồi dọn dữ liệu.

| Script | Đo cái gì | Công cụ |
|---|---|---|
| [`setup.py`](setup.py) | Tạo `loadNN@…` và các cuộc họp `[TEST] Đo tải …` đang diễn ra, ghi `out/fixture.json` | Python (thư viện chuẩn) |
| [`make_audio.sh`](make_audio.sh) | Sinh giọng nói tổng hợp (giọng *Linh* của macOS) nên không cần giọng ai thật | `say`, `ffmpeg` |
| [`call.js`](call.js) | Nhiều người vào phòng cùng lúc: đọc phòng, lấy token LiveKit, giữ hub SignalR | [k6](https://k6.io) |
| [`speech-clips.js`](speech-clips.js) | Số câu nói mỗi phút tăng dần; mỗi câu được gỡ băng trước khi request trả về | k6 |
| [`room_mic.py`](room_mic.py) | Mic phòng: gửi từng phần 10 giây, tắt mic, chờ gỡ băng; nhiều cuộc họp cùng lúc hoặc nhiều lượt nối tiếp | Python |
| `lk load-test` | Media (SFU): người phát hình/tiếng, người xem; k6 không nói được WebRTC | [LiveKit CLI](https://docs.livekit.io/home/cli/) |
| [`monitor.py`](monitor.py) | CPU, RAM từng container trong lúc đo (qua `ssh` nếu là server) | Python |
| [`cleanup.py`](cleanup.py) | Xoá bản ghi, kết thúc cuộc họp, vô hiệu hoá `loadNN` | Python |

## Chạy

```bash
brew install k6 livekit-cli ffmpeg
tests/load/make_audio.sh                                   # out/audio/*.wav
python3 tests/load/setup.py --base http://localhost:5225 --users 30 \
  --modes Online,Hybrid,Hybrid,Hybrid,Hybrid > tests/load/out/fixture.json

cd tests/load
python3 monitor.py --out out/stats.csv --pid "$(pgrep -f TrustCabinet.Web | head -1)" &
k6 run -e TABS=4 -e SPREAD=10 -e HOLD=60 call.js           # 30 người × 4 tab vào trong 10 giây
k6 run -e PEAK=180 -e STEP=2m --out csv=out/clips.csv.gz speech-clips.js
python3 room_mic.py --fixture out/fixture.json --audio out/audio/room-300s.wav --takes 3 --speed 10
python3 room_mic.py --fixture out/fixture.json --audio out/audio/room-60s.wav --rounds 4 --offset 3 --speed 10
lk load-test --url ws://localhost:7880 --api-key trustcabinet-dev --video-publishers 8 --subscribers 16 \
  --layout 3x3 --duration 1m                               # LIVEKIT_API_SECRET lấy từ .env
python3 cleanup.py --fixture out/fixture.json
```

Trên server test:

- **Base URL:** dùng `--base https://trustcabinet.workspace-hub.space`. Python bản python.org cần `SSL_CERT_FILE=/etc/ssl/cert.pem`.
- **Mật khẩu `loadNN`:** đặt một mật khẩu ngẫu nhiên qua `LOAD_MEMBER_PASSWORD`.
- **Theo dõi tài nguyên:** chạy `monitor.py --ssh tc-server --stop-mem 85`.
- **`speech-clips.js`:** tự dừng khi p95 vượt 30 giây.
- **`lk load-test`:** chạy trong một container cạnh LiveKit trên chính server, vì mạng nhà chỉ tải xuống khoảng 10 Mbps, đo từ máy nhà thì chỉ đo được mạng nhà. Secret không ra khỏi server:

  ```bash
  ssh tc-server "docker run --rm --network trustcabinet-test_default \
    --env-file <(grep '^LIVEKIT_API_SECRET=' ~/TrustCabinet/deploy/.env) livekit/livekit-cli:latest \
    perf load-test --legacy-auth --url ws://livekit:7880 --api-key trustcabinet-test \
    --video-publishers 8 --subscribers 16 --layout 3x3 --duration 1m"
  ```

  Từ LiveKit CLI 3.0 lệnh là `lk perf load-test` và phải thêm `--legacy-auth` thì mới dùng API key với server tự
  dựng; `lk load-test` cũ báo *No help topic*. Bộ tạo tải ăn CPU ngang LiveKit, nên số đo này là mức **thấp**.
  Server thật không phải gánh bộ tạo tải.

## Kết quả 14/12/2026: chuyển chữ (server 4 vCPU, 8 GB)

Câu hỏi: server chịu được bao nhiêu việc chuyển chữ cùng lúc thì không theo kịp. Đo trên server test Lightsail 4 vCPU,
8 GB, commit `a3d00b12`, máy chuyển chữ chính và dự phòng đều là container `speech` trên server (`SPEECH_THREADS=4`,
giới hạn 4,5 GB). Âm thanh tổng hợp của `make_audio.sh`. Không có ai họp thật trong lúc đo.

Hai cách đo:

- **Qua app:** `setup.py` (12 người, 5 cuộc họp), `speech-clips.js`, `room_mic.py`, rồi `cleanup.py`. Số đo gồm cả mạng
  từ nhà tới server.
- **Thẳng vào máy chuyển chữ:** một script Python chạy trong container `speech`, gọi `/v1/transcribe` không qua app,
  để thấy giới hạn của riêng máy chuyển chữ. App thì gửi tối đa 2 câu cùng lúc và chép từng bản ghi mic phòng một.

### Ghi âm theo micro từng người (qua app)

Số câu/phút tính theo phút thực đo; thời gian tính từ lúc gửi câu tới lúc nhận chữ.

| Câu/phút (toàn server) | p50 | p95 |
|---|---|---|
| 40–70 | 0,7–0,9 s | 0,9–1,1 s |
| 107 | 2,1 s | 8,2 s |
| 114 | 15,6 s | 22,3 s |
| 240 (bậc cuối, tự dừng khi p95 vượt 30 s) | — | 30,2 s |

Không câu nào lỗi `503` ở lượt lên tới 180 câu/phút; câu chỉ xếp hàng lâu hơn. **Ngưỡng của server là khoảng 100
câu/phút** (03/11, 2 vCPU: khoảng 85), tương đương 7–10 cuộc họp trực tuyến có một người nói tại một thời điểm.

Thẳng vào máy chuyển chữ: 120 câu/phút p95 0,9 s; 180 câu/phút p95 25 s; 360 câu/phút p95 107 s, vẫn không lỗi.

### Mic phòng

| Tải | Kết quả |
|---|---|
| 1 bản 5 phút, thẳng vào máy chuyển chữ | 39 s (hệ số thời gian thực 0,13) |
| 2 bản cùng lúc | bản đầu 43 s, bản sau 85 s |
| 4 bản cùng lúc | bản đầu 44 s, bản cuối 160 s, không lỗi |
| 3 cuộc họp tắt mic cùng lúc, qua app (`--takes 3 --speed 10`) | bản cuối chờ 79 s, chạy 44 s (hệ số 0,15) |

Máy chuyển chữ chạy từng bản một, nên nhiều bản cùng lúc không làm sập mà chỉ xếp hàng: bản thứ K chờ K−1 bản trước.

### Trộn

| Tải | Câu nói theo micro từng người |
|---|---|
| 60 câu/phút trong lúc chép một bản mic phòng (thẳng) | p95 0,8 s |
| 120 câu/phút trong lúc chép một bản mic phòng (thẳng) | p95 11,9 s |
| 87 câu/phút qua app, cùng 3 phòng gọi 6 người (3 camera, 6 mic) | p50 13,3 s, p95 17,5 s; gọi 0% mất gói |

Ở dòng cuối, bộ tạo tải LiveKit chạy trên chính server nên cũng ăn CPU; số câu/phút đó là mức thấp.

### Nhận xét

- **Không lần nào sập.** Container `speech` không bị OOM, không khởi động lại; RAM cao nhất 1,8 GB trên giới hạn 4,5 GB.
- **Cái cạn trước là CPU của máy chuyển chữ.** Lúc quá tải nó dùng gần hết 4 vCPU (tới 398%), app và PostgreSQL dưới 70%.
- **Khi vừa họp trực tuyến vừa chép mic phòng**, câu nói chỉ theo kịp khoảng 60 câu/phút.
- **Gọi video** giữ nguyên số đo 12/12 bên dưới: khoảng 10 cuộc họp 6 người cùng lúc.

## Kết quả 12/12/2026 (server 4 vCPU, 8 GB)

Bản HTML để đọc nhanh: [ket-qua-2026-12-12.html](ket-qua-2026-12-12.html) (tải về rồi mở bằng trình duyệt).

Hội đồng hỏi: server chịu được bao nhiêu cuộc họp trực tuyến cùng lúc, mỗi cuộc 5–8 người, và bao nhiêu người chia sẻ
màn hình cùng lúc. Đo trên server test Lightsail 4 vCPU, 8 GB, commit `26280b6a`, LiveKit `v1.13.7`, LiveKit CLI
`3.0.1`. App, PostgreSQL và máy chuyển chữ vẫn chạy nhưng không có ai họp thật; máy chuyển chữ rảnh trong lúc đo.

### Cách đo

- **Bộ tạo tải:** `lk perf load-test` chạy trong container trên chính server, nối thẳng `ws://livekit:7880`. Mỗi
  cuộc họp là một container riêng, chạy song song, mỗi bậc 60 giây, nghỉ 10 giây giữa hai bậc.
- **Một cuộc họp 6 người:** cả 6 người bật mic, 3 người bật camera, cả 6 người xem lưới (`--audio-publishers 6
  --video-publishers 3 --subscribers 6 --layout 3x3`). Camera 720p có simulcast, giống `ROOM_OPTIONS` của app
  (`h720`, `simulcast: true`).
- **Người phát và người xem tách nhau:** công cụ tách người phát và người xem thành hai kết nối, nên một cuộc họp 6
  người là 12 kết nối. Mỗi người xem nhận 9 luồng (6 tiếng, 3 hình), tức 54 luồng mỗi cuộc họp. Họp thật 6 người chỉ
  khoảng 45 luồng vì không ai nhận lại hình, tiếng của chính mình. Số đo vì thế hơi nặng hơn thực tế.
- **Cuộc họp 8 người:** 8 mic, 4 camera, 8 người xem, 96 luồng mỗi cuộc họp.
- **Chia sẻ màn hình:** thêm vào cuộc họp 6 người một người phát hình 720p **không** simulcast
  (`--video-publishers 1 --no-simulcast --video-resolution high`).
  - Không simulcast thì mọi người xem nhận nguyên lớp chất lượng cao. Đây là cách màn hình chia sẻ nặng nhất với SFU:
    nó không hạ chất lượng cho ô nhỏ được.
  - Đo được khoảng 1,3 Mbps mỗi người xem. Một màn hình 1080p tĩnh (slide, tài liệu) thường tốn ít hơn; video chạy
    trên màn hình chia sẻ thì tốn hơn.
  - Mỗi màn hình chia sẻ nằm trong một cuộc họp riêng.
- **Số đo:**
  - CPU LiveKit và bộ tạo tải lấy từ `docker stats`, 400% = 4 vCPU.
  - CPU cả máy và RAM lấy từ `/proc/stat` và `free`, 100% = cả máy.
  - Mỗi bậc lấy 6 mẫu, mẫu cách nhau khoảng 10 giây.
  - Luồng nhận được, bitrate và mất gói lấy từ bảng tổng kết của CLI.
  - CLI không đo độ trễ, nên bảng không có cột này. Độ trễ qua mạng thật xem ở kết quả 03/11 bên dưới.

### Cuộc họp 6 người cùng lúc

| Cuộc họp (người) | CPU LiveKit TB / max | Bộ tạo tải | CPU cả máy | RAM | Luồng nhận được | Bitrate mỗi người xem | Mất gói TB / max |
|---|---|---|---|---|---|---|---|
| 2 (12) | 22% / 23% | 35% | 14% | 37% | 108/108 | 1,8 Mbps | 0% |
| 4 (24) | 45% / 49% | 64% | 30% | 42% | 216/216 | 1,8 Mbps | 0% |
| 6 (36) | 64% / 70% | 100% | 45% | 47% | 324/324 | 1,8 Mbps | 0% |
| 8 (48) | 77% / 93% | 141% | 66% | 51% | 432/432 | 1,8 Mbps | 0% |
| **10 (60)** | **98% / 111%** | 176% | 82% | 56% | 540/540 | 1,7–1,8 Mbps | 0% / 0,02% |
| 12 (72) | 123% / 128% | 198% | 90% | 63% | 648/648 | 1,0–1,5 Mbps | **3,3% / 5,4%** |
| 14 (84) | 117% / 123% | 210% | 91% | 70% | 756/756 | 0,7–1,0 Mbps | 4,3% / 6,5% → dừng tăng |

Cuộc họp 8 người:

| Cuộc họp (người) | CPU LiveKit TB / max | Bộ tạo tải | CPU cả máy | RAM | Luồng nhận được | Mất gói TB / max |
|---|---|---|---|---|---|---|
| **6 (48)** | 106% / 111% | 160% | 73% | 52% | 576/576 | 0% |
| 8 (64) | 125% / 129% | 180% | 86% | 61% | 768/768 | **5,5% / 6,2%** |

**Server chịu được khoảng 10 cuộc họp 6 người cùng lúc (60 người), hoặc khoảng 6 cuộc họp 8 người (48 người).**

Bậc kế tiếp (12 cuộc họp 6 người, 8 cuộc họp 8 người) không rớt ai nhưng mất 3–6% gói tin và bitrate tụt. Đây là
dấu hiệu CPU cả máy đã cạn.

### Chia sẻ màn hình cùng lúc

Mỗi màn hình chia sẻ nằm trong một cuộc họp 6 người như trên (3 camera, 6 mic).

| Màn hình chia sẻ (cuộc họp) | CPU LiveKit TB / max | Bộ tạo tải | CPU cả máy | RAM | Luồng nhận được | Bitrate mỗi người xem | Mất gói TB / max |
|---|---|---|---|---|---|---|---|
| 1 (1) | 13% / 14% | 20% | 9% | 44% | 60/60 | 3,1 Mbps | 0% |
| 2 (2) | 26% / 28% | 42% | 17% | 40% | 120/120 | 3,1 Mbps | 0% |
| 4 (4) | 53% / 57% | 80% | 39% | 45% | 240/240 | 3,1 Mbps | 0% |
| 6 (6) | 72% / 85% | 128% | 60% | 51% | 360/360 | 3,1 Mbps | 0% |
| **8 (8)** | **85% / 108%** | 163% | 75% | 57% | 480/480 | 3,1 Mbps | 0% |
| 10 (10) | 103% / 123% | 186% | 86% | 64% | 600/600 | — | **2,0% / 2,3%** → dừng tăng |

**Server chịu được khoảng 8 người chia sẻ màn hình cùng lúc, mỗi người trong một cuộc họp 6 người riêng.** Trong một
cuộc họp app chỉ giữ một màn hình chia sẻ (người sau chia sẻ thì người trước tự dừng), nên con số này cũng là số cuộc
họp đang trình chiếu cùng lúc.

### Nhận xét

- **Cái cạn trước là CPU cả máy, không phải LiveKit.**
  - Lúc bắt đầu mất gói, LiveKit mới dùng khoảng 1,2 trong 4 vCPU.
  - Bộ tạo tải dùng khoảng 2 vCPU, phần còn lại là app, PostgreSQL và hệ điều hành.
  - RAM luôn dưới 70%, không ai bị rớt khỏi phòng, mọi luồng đều tới đủ.
- **Đây là mức thấp.** Khi không phải gánh bộ tạo tải, server còn thêm khoảng 2 vCPU. Theo tỉ lệ đo được, khoảng
  10–11% CPU LiveKit cho mỗi cuộc họp 6 người, server có thể gánh gấp đôi. Đó là ngoại suy, chưa đo.
- **Mạng chưa phải giới hạn.** 10 cuộc họp 6 người là khoảng 110 Mbps ra từ LiveKit. 8 màn hình chia sẻ là khoảng
  150 Mbps. Cả hai đều đi trong mạng Docker nên không đo được giới hạn băng thông thật của Lightsail.
- **RAM LiveKit:**
  - Tăng tới khoảng 900 MB ở bậc 14 cuộc họp.
  - Sau đợt đo còn giữ khoảng 540 MB (lúc rảnh khoảng 45 MB), chưa trả hết ngay.
- **Máy chuyển chữ rảnh trong lúc đo.** Nếu các cuộc họp cũng ghi âm và gỡ băng, máy chuyển chữ dùng chung CPU, nên
  số cuộc họp chịu được sẽ thấp hơn. Xem phần ghi âm ở kết quả 03/11.
- **So với 03/11:**
  - Server 2 vCPU chạm trần ở khoảng 24 người xem 12 hình.
  - Server 4 vCPU đi tới 60 người trong 10 cuộc họp với 0% mất gói.

## Kết quả 03/11/2026

Server test: Lightsail 2 vCPU, 4 GB. Máy chuyển chữ dùng `SPEECH_THREADS=2`, giới hạn 2,5 GB.
Local: MacBook Apple Silicon, máy chuyển chữ giới hạn 2 CPU giống server. Commit `1ad9ec32`.

### Vào phòng họp (`call.js`)

| Nơi | Tải | `GET call` + `POST call/join`, p95 | Hub sẵn sàng, p95 | Lỗi |
|---|---|---|---|---|
| Server | 30 người trong 10 giây | 169 ms | 355 ms | 0 |
| Server | 120 kết nối (30 × 4 tab) trong 10 giây | 1,53 s | 1,26 s | 0 |
| Local | 500 kết nối trong 5 giây | 64 ms | 33 ms | 0 |

Lúc 120 kết nối ập vào, PostgreSQL có một mẫu CPU 178%. Mẫu này chỉ xuất hiện một lần, chưa rõ truy vấn nào gây ra.

### Ghi âm theo micro từng người (`speech-clips.js`, server)

Mỗi câu dài 1–6 giây. Thời gian tính từ lúc gửi câu tới lúc nhận chữ.

| Câu/phút (toàn server) | p50 | p95 |
|---|---|---|
| 10–60 | 0,9–1,3 s | 1,2–2,3 s |
| 68 | 0,9 s | 1,5 s |
| 81 | 1,1 s | 1,7 s |
| 88 | 7,7 s | 12,7 s |
| 86 (phút kế tiếp) | 20,3 s | 27,6 s → tự dừng; 8 câu nhận `503 MSG312` (trình duyệt giữ câu và gửi lại) |

**Ngưỡng của server là khoảng 85 câu/phút**, tương đương 5–6 người nói liên tục cùng lúc trên cả server. Một cuộc họp có một
người nói tại một thời điểm tạo khoảng 10–15 câu/phút. Phòng hybrid mà ba laptop cùng thu một người nói thì gấp ba.
Máy local tới 60 câu/phút p95 0,5 s; 300 câu/phút thì p95 13,7 s.

### Mic phòng (`room_mic.py`, server)

| Tải | Gửi xong | Phần chậm nhất | Chờ trong hàng | Gỡ băng | Hệ số thời gian thực |
|---|---|---|---|---|---|
| 3 cuộc họp, mỗi cuộc 5 phút, cùng lúc | 32–33 s (gửi nhanh gấp 10) | 1,7 s | 3 s / 66 s / 124 s | 58–63 s | 0,19–0,21 |
| 1 cuộc họp, 4 lượt 1 phút nối nhau | 7 s mỗi lượt | 0,6 s | 2–3 s | 15 → 27 → 38 → 51 s | 0,21–0,25 |

- **Hàng chờ:** máy chuyển chữ nhận từng bản ghi một, nên bản thứ K phải chờ K−1 bản trước.
- **Chi phí mỗi lượt:** mỗi lượt mới chạy lại cả băng (quyết định PO 01/11, như AI-eCabinet), nên lượt thứ n tốn thời gian của n lượt.
- **Ước tính cho cuộc họp 2 giờ chia 12 lượt 10 phút:**
  - tổng việc khoảng 0,2 × 10 phút × 78 ≈ 2,6 giờ máy;
  - bản cuối xong khoảng 24 phút sau lượt cuối;
  - trong lúc đó máy chuyển chữ bận, các câu nói của cuộc họp trực tuyến khác phải xếp hàng sau.

### Media LiveKit (`lk load-test`, bộ tạo tải trên chính server, mỗi bậc 1 phút)

| Người phát / người xem | CPU LiveKit (200% = 2 vCPU) | CPU cả máy | Luồng nhận được | Mất gói |
|---|---|---|---|---|
| 4 hình / 8 | 32% | 41% | 32/32 | 0% |
| 8 hình / 16 | 53% | 71% | 128/128 | 0% |
| 12 hình / 24 | 80% | 86% → dừng tăng | 216/288 | 0% |
| 10 tiếng / 40 (50 người, không camera) | 71% | 84% | 360/400 | 0% |
| 6 hình / 44 (50 người) | 172% | bão hoà | 264/264 | 0% |

Đo qua mạng thật (3 trình duyệt headless ở Việt Nam, camera 360p và mic giả, token lấy từ `/call/join`):

| Chỉ số | Kết quả |
|---|---|
| Thời gian vào phòng | 1–2,4 s |
| RTT | 59–66 ms |
| Mất gói | 0% |
| Jitter | ≤ 4 ms |
| Video | 20 fps |
| Đường truyền | UDP |

### Kết luận

- **Một cuộc họp:** tới 25–30 người, bật dưới 8 camera, kèm ghi âm theo micro từng người, chạy thoải mái. 50 người
  (`max_participants`) thì chạm trần CPU 2 vCPU, nhất là khi máy chuyển chữ cũng đang chạy.
- **Máy chuyển chữ dùng chung:** đây là giới hạn chính.
  - Nó dùng chung 2 vCPU với LiveKit.
  - Sau đợt đo nó giữ 1,74 GB RAM (lúc rảnh khoảng 400 MB), để lại khoảng 900 MB cho phần còn lại.
  - Muốn vài cuộc họp lớn cùng lúc thì cần máy 4 vCPU, hoặc tách máy chuyển chữ sang máy riêng
    ([ADR-0036](../../docs/05-decisions/0036-may-chuyen-chu-tren-may-nhom-qua-tailscale.md) đã có đường đi).
- **Mic phòng nhiều lượt:** tốn thời gian máy theo bình phương số lượt.
- **Join API và hub:** không phải điểm nghẽn ở quy mô này.

# Server test chung

Một bản TrustCabinet chạy 24/7 để cả nhóm (Tester, BA, giảng viên) mở bằng trình duyệt, không cần
cài gì. Chạy trên **một máy AWS Lightsail** bằng Docker Compose: app, PostgreSQL, Redis, LiveKit (phòng
họp trực tuyến), Caddy (tự lấy chứng chỉ HTTPS), và máy chuyển chữ (§10). Mỗi lần merge vào nhánh của server và CI xanh, server **tự cập nhật**. Lý do chọn cách
này: [ADR-0015](../docs/05-decisions/0015-server-test-tren-lightsail.md).

> **Đây là môi trường test, không phải production.** App chạy ở chế độ `Staging` (lỗi không trả stack
> trace, [ADR-0047](../docs/05-decisions/0047-server-test-chay-staging-deploy-an-toan.md)), nhưng database có
> sẵn tài khoản demo với mật khẩu công khai trong repo: ai có URL cũng đăng nhập được bằng quyền quản trị.
> **Chỉ nhập dữ liệu giả** — không tải lên tài liệu, ghi âm hay thông tin cá nhân thật (Luật Bảo vệ dữ liệu
> cá nhân 91/2025/QH15).

**Một server, nhánh `app`** ([ADR-0068](../docs/05-decisions/0068-app-la-nhanh-chinh.md), [ADR-0082](../docs/05-decisions/0082-go-server-demo-main.md)):

| Nhánh | Server Lightsail | URL | Bản |
|---|---|---|---|
| `app` | `trustcabinet-app` (compute-optimized 4 vCPU, 8 GB, từ 24/11) | https://app.trustcabinet.workspace-hub.space | **Nhánh chính**, backend bốn project (Clean Architecture) |

Server `app` lưu tài liệu trên kho tệp tự host (§9). Server demo của nhánh `main` (`trustcabinet-4gb`,
https://trustcabinet.workspace-hub.space) đã xoá ngày 24/11 cùng bản ghi DNS; nhánh `main` vẫn giữ trên GitHub ở
commit đóng băng nhưng không còn được deploy ([ADR-0082](../docs/05-decisions/0082-go-server-demo-main.md)).

## Dành cho người test

Mở <https://app.trustcabinet.workspace-hub.space>. Tài khoản, mật khẩu chung `TrustCabinet@2026`:

| Email | Vai trò |
|---|---|
| `quantri@trustcabinet.local` | Quản trị |
| `chutoa@trustcabinet.local` | Chủ toạ (phê duyệt) |
| `thuky@trustcabinet.local` | Thư ký (tạo cuộc họp) |
| `thanhvien@trustcabinet.local` | Thành viên |

Cần thử nhiều vai trò cùng lúc thì mở thêm cửa sổ ẩn danh hoặc profile Chrome khác — mỗi cửa sổ
giữ một phiên đăng nhập.

### Phòng họp trực tuyến

Cuộc họp demo **"Rà soát kế hoạch chuyển đổi số"** đang diễn ra và họp trực tuyến, với ba thành
phần: `chutoa@` (chủ toạ), `thuky@` (thư ký), `thanhvien@` (thành viên). Mở cuộc họp → **Vào phòng
họp**, cho trình duyệt dùng micro và camera. Muốn thấy nhau thì mỗi người một cửa sổ, đăng nhập bằng
một tài khoản khác nhau.

- Server có 4 GB RAM nhưng chỉ 2 vCPU chia sẻ. Số đo ở mục dưới: một cuộc họp tới **25–30 người, dưới 8
  camera** chạy thoải mái; máy chuyển chữ dùng chung CPU nên là giới hạn chính.
- Media đi thẳng tới server qua cổng **7882/UDP**, mạng chặn UDP thì qua **7881/TCP**. Wi-Fi công ty
  hay trường học chặn cả hai thì không vào được phòng (vẫn dùng được các màn khác); khi đó dùng 4G
  hoặc mạng nhà. Server test không có TURN qua cổng 443.

### Sức chịu tải (đo 03/11/2026)

Đo bằng bộ [`tests/load/`](../tests/load/README.md) trên chính server này (Lightsail 2 vCPU, 4 GB). Số liệu đầy đủ
và cách chạy lại nằm trong README đó.

| Hạng mục | Kết quả |
|---|---|
| Vào phòng họp (API + hub) | 120 kết nối trong 10 giây: p95 1,5 s, không lỗi |
| Họp trực tuyến có camera | 25–30 người, dưới 8 camera: thoải mái; 50 người (`max_participants`) chạm trần CPU |
| Gọi thật từ Việt Nam | RTT ~60 ms, mất gói 0%, video 20 fps qua UDP |
| Ghi âm theo micro từng người | ~85 câu/phút trên cả server (≈5–6 người nói liên tục cùng lúc); quá mức đó câu phải chờ, trình duyệt tự gửi lại (`503 MSG312`) |
| Mic phòng (họp trực tiếp) | 5 phút âm thanh gỡ băng trong ~1 phút; các bản ghi xếp hàng từng bản một; mỗi lượt mới chạy lại cả băng |

- Máy chuyển chữ dùng chung 2 vCPU với LiveKit và giữ tới ~1,7 GB RAM sau khi chạy nhiều. Muốn vài cuộc họp lớn
  cùng lúc thì cần máy 4 vCPU, hoặc tách máy chuyển chữ ra máy riêng.
- Chưa đo riêng lúc CPU burst của Lightsail đã cạn, nên số trên là số lúc còn burst. Trước buổi demo nên deploy
  sớm một ngày để burst hồi lại.

Mỗi server chạy đúng code của nhánh của nó (`app` là nhánh đang phát triển). Merge PR xong khoảng 10 phút (CI rồi deploy) là bản mới lên server;
tính năng chưa merge thì chưa có.

## Tự động deploy

[.github/workflows/deploy.yml](../.github/workflows/deploy.yml) là job cuối của CI trên `main` và `app`, chạy
khi build & test đã xanh (hoặc được bỏ qua vì commit không đụng tới): build image trên runner của
GitHub, chép sang server của nhánh đó qua SSH, đưa code trên server về đúng commit đó rồi khởi động lại container.
Không build trên server: tự build trên máy 1 GB mất 15–20 phút và đốt hết CPU burst; máy 4 GB vẫn chỉ có
2 vCPU burst.

App không tự migrate khi khởi động. Khi image app đổi, workflow làm theo thứ tự
([ADR-0047](../docs/05-decisions/0047-server-test-chay-staging-deploy-an-toan.md)):

1. **Backup**: `pg_dump` database vào `~/backups` trên server, giữ 14 bản mới nhất (mục *Backup database*).
2. **Migrate**: `docker compose run --rm app --migrate` bằng image mới, trong một container chạy một lần. Lỗi thì
   dừng ở đây, container app vẫn chạy bản cũ.
3. **Đổi container** sang image mới, rồi **kiểm tra** `/api/health` (có kiểm database) và LiveKit.
4. Kiểm tra đỏ hoặc migrate lỗi thì **quay lại**: tag `latest` về image trước, code trên server về commit trước,
   chạy lại. Job vẫn đỏ. Image cũ chỉ bị xoá khi bản mới đã qua kiểm tra.
5. **Mã hoá dữ liệu cũ** (ADR-0105), chỉ khi bản mới đã qua kiểm tra: `docker compose run --rm app --encrypt-existing`,
   lần nào cũng chạy cho tới khi một lần xong hết (đánh dấu bằng tệp `~/.trustcabinet-encrypted-at-rest`). Chưa xong thì
   cảnh báo vàng, không quay lại. Mục *Khoá mã hoá dữ liệu*.

Quay lại chỉ đổi code, **không hoàn tác migration** đã chạy: migration thường chỉ thêm cột, bảng, nên code cũ vẫn chạy được.

**Migration không chỉ thêm** (đổi tên, đổi kiểu hay xoá thứ bản đang chạy còn dùng) thì phải có chữ `deploy: not-additive` trong
tệp `.cs` của nó; `EncryptMeetingDataAtRest` (ADR-0105) là migration đầu tiên có. Gặp chữ này, workflow làm khác hai chỗ:

- **Dừng app từ trước lúc backup** tới khi bản mới lên, để bản cũ không ghi vào schema mới. Người dùng gặp lỗi 502 trong lúc đó
  (thường dưới một phút), nên merge ngoài giờ họp, và đừng bấm *Cancel* giữa chừng: app sẽ nằm im cho tới lần deploy sau hay
  `docker compose -f deploy/docker-compose.yml up -d`.
- **Quay lại là khôi phục cả database** từ backup vừa chụp, rồi mới chạy bản cũ. App đã dừng trước lúc backup nên không mất gì bản cũ
  đã ghi. Thứ ghi trong lúc bản mới chạy thử (tối đa 150 giây) nằm trong `~/backups/tay-truoc-khoi-phuc-<lần chạy>.dump`. Khôi phục
  lỗi thì app nằm im, không chạy trên database dở dang: làm tay theo mục *Khôi phục database*.

Mỗi image chỉ build lại khi code của nó đổi: image app theo `backend/`, `frontend/` và `Dockerfile`,
máy chuyển chữ theo `workers/speech/`. Commit chỉ sửa docs hay `deploy/` vẫn deploy (server chuyển
sang commit mới, đổi Caddyfile thì khởi động lại Caddy) nhưng không build image nào.

- Xem đã deploy xong chưa: bấm dấu tích cạnh commit mới nhất trên trang chủ repo — check *CI / Deploy
  server test / Build & deploy* xanh là server đã chạy bản đó. Mục **Deployments** ở cột phải trang
  chủ repo ghi lần deploy gần nhất, kèm link mở server.
- Deploy lại mà không cần push: tab **Actions** → *Deploy server test* → **Run workflow**, nhánh `app`.
- CI đỏ thì không deploy; server giữ bản cũ. Trên pull request, check deploy hiện là *Skipped*.

**Chỉ `app` được deploy.** Chọn nhánh khác ở *Run workflow* thì workflow đỏ
ngay bước đầu: deploy một nhánh có migration chưa merge rồi quay về sẽ để lại schema mà nhánh đó không biết.

**Không lùi.** Hai PR merge sát nhau, CI của commit trước có thể xong sau commit sau. Commit cần deploy cũ hơn
commit server đang chạy thì workflow bỏ qua, vẫn xanh, kèm thông báo *Bỏ qua: server đã chạy …*. Deploy lại
đúng commit đang chạy thì vẫn làm.

### Thiết lập một lần

Workflow cần ba secret, đặt trong **environment** `server-app` (**GitHub → repo → Settings → Environments →
server-app → Add environment secret**). Environment `server-test` và ba secret cấp repo của server `main` đã xoá
ngày 24/11. Làm trong terminal của server (Lightsail → máy →
**Connect using SSH**):

1. Tạo SSH key riêng cho GitHub Actions và cho phép nó đăng nhập server:
   ```bash
   ssh-keygen -t ed25519 -N "" -C github-actions-deploy -f ~/.ssh/ci_deploy
   cat ~/.ssh/ci_deploy.pub >> ~/.ssh/authorized_keys
   cat ~/.ssh/ci_deploy
   ```
   Secret **`DEPLOY_SSH_KEY`** = toàn bộ khối vừa in, từ `-----BEGIN` đến hết `-----END ...-----`.
   Lưu secret xong thì xoá bản trên server: `rm ~/.ssh/ci_deploy`.
2. Secret **`DEPLOY_HOST`** = IP tĩnh của server.
3. Secret **`DEPLOY_HOST_KEY`** = kết quả của lệnh dưới (dạng `ssh-ed25519 AAAA...`), để workflow
   nhận đúng server chứ không tin bất kỳ máy nào trả lời ở IP đó:
   ```bash
   awk '{print $1" "$2}' /etc/ssh/ssh_host_ed25519_key.pub
   ```

Thử bằng **Run workflow**; bước *Kiểm tra* xanh là xong.

### Bật phòng họp trên server dựng trước khi có LiveKit

Chỉ một việc: thêm hai rule firewall **7881/TCP** và **7882/UDP** như ở bước 2 của *Dựng server lần
đầu*. Secret của LiveKit thì lần deploy kế tiếp tự sinh trên server, và bước *Kiểm tra* của workflow
xác nhận LiveKit đã chạy sau Caddy.

## Việc làm tay trên server

### Xem log, kiểm tra

```bash
docker compose -f deploy/docker-compose.yml ps
docker compose -f deploy/docker-compose.yml logs -f app        # Ctrl+C để thoát
docker compose -f deploy/docker-compose.yml logs caddy | grep -i certificate
docker compose -f deploy/docker-compose.yml logs livekit | grep -i nodeIP   # IP báo cho trình duyệt
```

App in mọi câu SQL ra log — rối nhưng không phải lỗi; tìm dòng `fail:`, `crit:` hay `Exception`. Ở bước
migrate trên database rỗng, dòng `Failed executing DbCommand ... __ef_migrations_history` là bình thường:
EF Core hỏi bảng lịch sử migration trước khi tạo nó.

### Migrate bằng tay

Workflow tự migrate mỗi lần deploy. Chỉ cần làm tay khi tự build hay tự đổi image trên server:

```bash
docker compose -f deploy/docker-compose.yml run --rm -T app --migrate   # in "Database is up to date at migration ..."
docker compose -f deploy/docker-compose.yml up -d
```

Lệnh thoát với mã khác 0 khi migrate lỗi; khi đó đừng `up -d`.

### Backup database

Mỗi lần deploy có image app đổi, workflow chạy `pg_dump -Fc` vào `~/backups/trustcabinet-<giờ UTC>-<commit>.dump`
(chỉ user `ubuntu` đọc được) và giữ 14 bản mới nhất. Backup tay, ví dụ trước khi sửa trực tiếp database:

```bash
cd ~/TrustCabinet && mkdir -p -m 700 ~/backups
docker compose -f deploy/docker-compose.yml exec -T postgres pg_dump -U trustcabinet -d trustcabinet -Fc \
  > ~/backups/tay-$(date -u +%Y%m%dT%H%M%SZ).dump
```

Bản tên `tay-…` không bị workflow xoá. Bản backup nằm cùng máy: mất máy là mất cả backup. Muốn giữ ngoài máy thì
chép về: `scp ubuntu@<IP tĩnh>:backups/<tên file> .`. Backup chứa dữ liệu của nhóm: xoá cùng máy sau khi bảo vệ.

### Khôi phục database

Dùng khi deploy đỏ, workflow đã quay code về bản trước (*Quay lại bản trước* xanh) nhưng bản đó không chạy được
trên schema mà migration mới đã đổi (migration quên ghi `deploy: not-additive`), hoặc khi chính bước *Quay lại* lỗi lúc khôi phục.
Khôi phục bản backup **ngay trước lần deploy hỏng** (tên có commit của lần
đó). Mọi thứ ghi vào database sau lúc backup sẽ mất.

```bash
cd ~/TrustCabinet
ls -lt ~/backups | head                                  # chọn bản cần khôi phục
compose="docker compose -f deploy/docker-compose.yml"
$compose stop app
$compose exec -T postgres pg_dump -U trustcabinet -d trustcabinet -Fc > ~/backups/tay-truoc-khoi-phuc.dump
$compose exec -T postgres dropdb -U trustcabinet --force trustcabinet
$compose exec -T postgres createdb -U trustcabinet trustcabinet
$compose exec -T postgres pg_restore -U trustcabinet -d trustcabinet --no-owner < ~/backups/<tên file>.dump
$compose start app
rm -f ~/.trustcabinet-encrypted-at-rest                    # dump có thể chứa dữ liệu chưa mã hoá: lần deploy sau mã hoá lại
```

Xoá rồi tạo lại database chứ không `pg_restore --clean`: `--clean` chỉ xoá những gì có trong bản backup, nên bảng
do migration mới tạo vẫn còn và lần migrate sau sẽ báo bảng đã tồn tại. Khôi phục xong, đừng *Run workflow* lại
cho tới khi nhánh của server đã có bản sửa: deploy lại cùng commit là chạy lại đúng migration đó. Cách được ưu tiên vẫn là
sửa tiến: một PR mới với migration sửa lỗi.

### Khoá mã hoá dữ liệu

Tài liệu (SeaweedFS), tệp âm thanh (`recordings`) và nội dung biên bản, dự thảo AI, kết quả biểu quyết trong database được mã
hoá bằng `ENCRYPTION_KEY` trong `deploy/.env` ([ADR-0105](../docs/05-decisions/0105-ma-hoa-du-lieu-luc-luu.md)). Nó chống lộ
**bản backup, snapshot, volume và bản dump**; nó không chống người có root trên server đang chạy (khoá nằm trong biến môi
trường của container app).

- **Sinh một lần.** Workflow deploy tự thêm `ENCRYPTION_KEY=$(openssl rand -base64 32)` vào `deploy/.env` nếu chưa có.
  Dựng server bằng tay thì làm ở §6. Không bao giờ đổi hay xoá dòng này: **đổi khoá là mất mọi dữ liệu đã mã hoá**, app vẫn chạy
  nhưng biên bản, phiếu, tài liệu và bản ghi cũ báo lỗi khi mở.
- **Cất giữ, ngay sau lần deploy đầu có dòng này:** `grep ENCRYPTION_KEY ~/TrustCabinet/deploy/.env`, chép vào trình quản lý mật
  khẩu của nhóm, mục *TrustCabinet app — ENCRYPTION_KEY*, chia sẻ cho **đúng hai người**. Không lưu cạnh bản backup
  (`~/backups`, snapshot, nơi chép backup ra ngoài), không gửi qua chat hay email. GitHub secret **không** tính là một bản: không
  đọc lại được.
- **Dòng `ENCRYPTION_KEY` biến mất** khỏi `deploy/.env` sau khi đã có khoá (tệp đánh dấu `~/.trustcabinet-encryption-key`): workflow
  dừng và báo lỗi chứ không sinh khoá khác, vì khoá mới không mở được dữ liệu cũ. Đặt lại khoá cũ từ trình quản lý mật khẩu.
- **Khôi phục ở máy khác** (từ snapshot hoặc `pg_dump` + volume): đặt lại đúng `ENCRYPTION_KEY` cũ vào `deploy/.env` trước khi
  `up -d`. Thiếu khoá thì app không khởi động (log: `Encryption:Key is not set`).
- **Dữ liệu lưu trước bản mã hoá** vẫn đọc được; bước 5 của deploy mã hoá nó. Chạy tay (dừng giữa chừng và chạy lại được):
  ```bash
  cd ~/TrustCabinet
  docker compose -f deploy/docker-compose.yml run --rm -T app --encrypt-existing; echo "exit $?"
  ```
  `exit 0` là xong; `exit 3` là còn tệp âm thanh vừa ghi trong một giờ qua, chạy lại sau; `exit 1` là lỗi, xem log.
- **Xoá bản sao còn dạng rõ, khi bản mới đã chạy ổn và lệnh trên đã `exit 0`.** Mã hoá không với tới các bản chụp từ trước:
  - dump cũ: `ls -lt ~/backups`, xoá các tệp có giờ trước lúc mã hoá xong, và mọi bản đã chép ra ngoài;
  - snapshot Lightsail chụp trước đó: xoá, rồi chụp một bản mới;
  - SeaweedFS giữ đối tượng cũ tới khi một volume có quá 30% rác mới tự dọn. Dọn ngay:
    `echo 'lock; volume.vacuum -garbageThreshold=0.0001; unlock' | docker compose -f deploy/docker-compose.yml exec -T files weed shell`.
- **Không quay lại được bản trước ADR-0105.** Bản cũ không đọc được dữ liệu đã mã hoá, và migration `EncryptMeetingDataAtRest`
  đổi cột `vote_choices`, `voting_options` khiến bản cũ lỗi ngay. Riêng lần deploy đầu tiên mang bản này, migrate lỗi hay *Kiểm tra*
  đỏ thì workflow tự khôi phục database rồi chạy lại bản cũ (mục *Tự động deploy*), vì lúc đó dữ liệu cũ chưa mã hoá. Đã qua *Kiểm
  tra* thì chỉ còn sửa tiến; `Down()` của migration từ chối chạy khi đã có giá trị mã hoá.

### Xoá sạch dữ liệu, seed lại từ đầu

```bash
docker compose -f deploy/docker-compose.yml down -v     # -v xoá luôn database và file ghi âm
docker compose -f deploy/docker-compose.yml run --rm -T app --migrate --seed-demo
docker compose -f deploy/docker-compose.yml up -d
```

Mọi cuộc họp, người dùng và vai trò tạo thêm đều mất. `--seed-demo` tạo lại tài khoản demo và cuộc họp mẫu;
thiếu nó thì database không có tài khoản nào để đăng nhập.

### Sửa trực tiếp database

Trên server:

```bash
docker compose -f deploy/docker-compose.yml exec postgres psql -U trustcabinet -d trustcabinet
```

Từ DBeaver ở máy mình: PostgreSQL không mở ra Internet, chỉ nghe ở `127.0.0.1:5432` của server, nên
DBeaver đi qua SSH. Tải key SSH của Lightsail: **Account → SSH keys → Default keys → Singapore →
Download**. Rồi tạo kết nối PostgreSQL mới:

| Tab | Trường | Giá trị |
|---|---|---|
| Main | Host / Port | `localhost` / `5432` (là localhost **của server**, nhìn từ đầu SSH) |
| Main | Database / Username | `trustcabinet` / `trustcabinet` |
| Main | Password | `POSTGRES_PASSWORD` trong `deploy/.env` trên server |
| SSH | Use SSH Tunnel | bật |
| SSH | Host / Port / User | IP tĩnh / `22` / `ubuntu` |
| SSH | Authentication | Public Key, chọn file `.pem` vừa tải |

Nhớ đây là database cả nhóm đang test — sửa tay có thể làm hỏng kịch bản của người khác.

## Dựng server lần đầu

Chỉ làm một lần, toàn bộ trên giao diện web của AWS và GitHub. Chi phí khoảng 7 USD/tháng.

### 1. Tạo máy

Lightsail → **Create instance**:

- Location: **Singapore**.
- Platform **Linux operating system**, blueprint **Ubuntu 24.04 LTS**.
- Plan **General purpose**, network **Dual-stack**, size **$24** (4 GB RAM, 2 vCPU) để chạy được máy chuyển
  chữ (§10 cách A); chỉ cần web và phòng họp thì **$7** (1 GB) là đủ. Tài khoản AWS mới có thể bị Lightsail
  chặn gói lớn hơn $7; khi đó gửi case *Account and billing* cho AWS Support.
- Đặt tên `trustcabinet`, bỏ qua snapshot, tag, advanced settings → **Create instance**.

### 2. Mạng

Máy `trustcabinet` → tab **Networking**:

- **Attach static IP** — không có IP tĩnh thì IP đổi khi máy khởi động lại. IP tĩnh không tốn tiền
  khi đang gắn vào máy, nhưng **tính tiền khi nằm không**: xoá máy thì xoá luôn IP tĩnh.
- **Firewall rules → Add rule → HTTPS**, nguồn *Any IPv4 or IPv6 address*. SSH (22) và HTTP (80) có
  sẵn; HTTP cần để Caddy xin chứng chỉ và chuyển hướng sang HTTPS.
- Thêm hai rule nữa cho media của phòng họp, cùng nguồn *Any IPv4 or IPv6 address*: **Custom, TCP,
  7881** và **Custom, UDP, 7882**. Thiếu hai rule này thì trang vẫn mở được nhưng vào phòng họp sẽ
  báo mất kết nối.

### 3. Tên miền

Trỏ một bản ghi **A** về IP tĩnh — hiện là `trustcabinet` → IP tĩnh trong DNS của
`workspace-hub.space` (Namecheap → Advanced DNS). Chưa có tên miền thì dùng `sslip.io`, dịch vụ DNS
miễn phí trả về IP nằm ngay trong tên: IP `13.250.1.2` → `13-250-1-2.sslip.io`.

### 4. Cài Docker

Terminal của server (**Connect using SSH**):

```bash
# 4 GB swap: đỡ cho máy khi RAM đầy
sudo fallocate -l 4G /swapfile && sudo chmod 600 /swapfile
sudo mkswap /swapfile && sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab

curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker ubuntu
```

Đóng terminal, mở lại để nhóm `docker` có hiệu lực.

### 5. Lấy code

Repo là private, nên server cần một **deploy key**: SSH key riêng của server, chỉ được **đọc** đúng
repo này.

```bash
ssh-keygen -t ed25519 -N "" -C lightsail-trustcabinet -f ~/.ssh/github_deploy
printf "Host github.com\n  IdentityFile ~/.ssh/github_deploy\n  IdentitiesOnly yes\n" > ~/.ssh/config
ssh-keyscan -t ed25519 github.com >> ~/.ssh/known_hosts
cat ~/.ssh/github_deploy.pub
```

Người có quyền admin repo dán dòng vừa in vào **GitHub → repo → Settings → Deploy keys → Add deploy
key**, để trống ô *Allow write access*. Rồi:

```bash
git clone git@github.com:callmehai/TrustCabinet.git
cd TrustCabinet
```

### 6. Cấu hình và chạy

```bash
cat > deploy/.env <<EOF
SITE_ADDRESS=trustcabinet.workspace-hub.space
POSTGRES_PASSWORD=$(openssl rand -hex 24)
SIGNING_KEY=$(openssl rand -hex 32)
LIVEKIT_API_SECRET=$(openssl rand -hex 32)
ENCRYPTION_KEY=$(openssl rand -base64 32)
EOF
chmod 600 deploy/.env
docker compose -f deploy/docker-compose.yml build app
docker compose -f deploy/docker-compose.yml run --rm -T app --migrate --seed-demo
docker compose -f deploy/docker-compose.yml up -d
```

- `SITE_ADDRESS` — tên miền ở bước 3. Đổi về sau thì sửa dòng này rồi `up -d`.
- `POSTGRES_PASSWORD`, `SIGNING_KEY` — sinh một lần, đừng đổi: đổi `POSTGRES_PASSWORD` sau khi
  database đã tạo thì app không kết nối được nữa; đổi `SIGNING_KEY` thì mọi người bị đăng xuất, và mọi link mời Khách đã gửi
  (UC-04) chết theo vì link ký bằng khoá suy ra từ nó — Thư ký phải mời lại từng Khách.
- `LIVEKIT_API_SECRET` — khoá để backend ký vé vào phòng họp. Quên dòng này cũng không sao: workflow
  deploy tự sinh và thêm vào `deploy/.env` nếu chưa có.
- `ENCRYPTION_KEY` — khoá mã hoá dữ liệu lúc lưu. Workflow cũng tự sinh nếu thiếu, nhưng **phải chép ra trình quản lý mật khẩu
  ngay** và không bao giờ đổi: mục *Khoá mã hoá dữ liệu*.

Lần đầu build trên server mất 15–20 phút; các lần sau GitHub Actions build hộ. Xong khi `logs caddy`
có `certificate obtained successfully`. Cuối cùng làm phần **Tự động deploy → Thiết lập một lần**.

### 7. Đăng nhập bằng Google (tuỳ chọn)

Nút "Đăng nhập bằng Google" chỉ chạy khi origin của server có trong OAuth client. Người quản lý
OAuth client `1024662324975-…` trên Google Cloud Console thêm `https://<SITE_ADDRESS>` vào
**Authorized JavaScript origins**. Chưa thêm thì nút Google báo lỗi; đăng nhập email + mật khẩu vẫn
bình thường.

### 8. Gửi email thật (tuỳ chọn)

Mặc định tắt. Server gửi qua Resend, từ `no-reply@<SITE_ADDRESS>`
([ADR-0031](../docs/05-decisions/0031-gui-email-qua-resend.md)). Làm một lần:

1. **Tên miền gửi.** Trên [resend.com](https://resend.com) → *Domains* → *Add Domain*, nhập đúng `SITE_ADDRESS`
   (ví dụ `trustcabinet.workspace-hub.space`), region Tokyo (gần server Singapore). Resend đưa ra 3 bản ghi: TXT
   `resend._domainkey` (DKIM), CNAME `rsend` và CNAME `send` (SPF, địa chỉ nhận thư dội). Thêm chúng ở Namecheap →
   *Advanced DNS*. Ô *Host* chỉ ghi phần trước tên miền gốc, ví dụ `resend._domainkey.trustcabinet`,
   `rsend.trustcabinet`, `send.trustcabinet`; giá trị chép đúng từ trang của Resend. Chờ Resend báo *Verified*.
2. **API key.** *API Keys* → *Create*, quyền **Sending access**, chỉ trên tên miền vừa xác minh. Key chỉ hiện một
   lần.
3. **Webhook.** *Webhooks* → *Add Endpoint*: URL `https://<SITE_ADDRESS>/api/email/resend/webhook`, chọn các sự kiện
   `email.delivered`, `email.delivery_delayed`, `email.bounced`, `email.complained`, `email.suppressed`,
   `email.failed`. Mở webhook vừa tạo, chép *Signing Secret* (`whsec_…`).
4. **`deploy/.env`.** Thêm từng dòng một bằng `nano` (key và secret là một dòng, không dán nhiều dòng một lúc):
   `RESEND_API_KEY=re_…`, `RESEND_FROM=no-reply@<SITE_ADDRESS>`, `RESEND_WEBHOOK_SECRET=whsec_…`, rồi
   `RESEND_ENABLED=true`, và chạy `docker compose -f deploy/docker-compose.yml up -d`.

Email chỉ đến được những người dùng có địa chỉ thật. Thư tới các tài khoản `@trustcabinet.local` được đánh dấu
`Failed` ngay, không gửi đi (`Email:UndeliverableDomains` trong `appsettings.Staging.json`): gửi tới đó chỉ
bị dội lại, mà tỉ lệ dội cao thì Resend khoá tài khoản.

Bật lần đầu thì mọi lời mời tích lại từ lúc tắt được tạo thành thư và gửi một lượt. Gói miễn phí cho 100 thư/ngày:
quá thì Resend trả `429`, thư ở lại hàng đợi và được thử lại sau. Xem hàng đợi và kết quả giao thư bằng
`docker compose -f deploy/docker-compose.yml exec postgres psql -U trustcabinet -d trustcabinet -c "select status,
delivery_state, count(*) from email_messages group by 1, 2"`, hoặc trên trang *Emails* của Resend.

Quay lại SMTP (ví dụ máy chủ thư nội bộ): `EMAIL_PROVIDER=Smtp`, các biến `SMTP_*` và `SMTP_ENABLED=true` (xem
[note SMTP](../docs/03-api/07-gui-email-thu-moi-note-cai-dat-may-moi.md#4-cấu-hình-smtp)).

### 9. Kho tệp tài liệu

Tài liệu tải lên lưu byte trên kho S3 tự host chạy cạnh app: service `files` (SeaweedFS) trong `docker-compose.yml`,
chỉ chạy khi bật profile `files`; tệp nằm trong volume `files` trên đĩa server, không ra khỏi máy. Chưa cấu hình thì
app vẫn chạy, nút tải lên báo `MSG166`. **Mỗi server một bucket riêng**: việc dọn tệp mồ côi của server này xoá mọi
tệp mà database của nó không biết, tức là xoá tệp của server khác nếu dùng chung.

Các biến cấu hình kho tệp vẫn mang tên `R2_*` vì lịch sử (trước đây dùng Cloudflare R2, đã bỏ —
[ADR-0024](../docs/05-decisions/0024-luu-file-tai-lieu-tren-cloudflare-r2.md),
[ADR-0082](../docs/05-decisions/0082-go-server-demo-main.md)); app đọc chúng như cấu hình một kho S3 bất kỳ. Thêm vào
`deploy/.env` (khoá `local` không cần bí mật: kho không mở cổng ra ngoài, chỉ app gọi trong mạng Docker):

```bash
COMPOSE_PROFILES=speech,files
R2_ENDPOINT=http://files:8333
R2_BUCKET=trustcabinet-refactor
R2_ACCESS_KEY_ID=local
R2_SECRET_ACCESS_KEY=local
```

Rồi `docker compose -f deploy/docker-compose.yml up -d` và tạo bucket một lần (`weed shell` bị treo, dùng HTTP PUT):

```bash
docker run --rm --network trustcabinet-test_default curlimages/curl:8.11.1 -s -X PUT http://files:8333/trustcabinet-refactor
```

Tổng dung lượng tài liệu của cả hệ thống mặc định **250 GB**
([ADR-0034](../docs/05-decisions/0034-han-muc-luu-tru-toan-he-thong.md),
[ADR-0084](../docs/05-decisions/0084-han-muc-luu-tru-250-gb.md)): tệp nằm trên SSD 309 GB của server, chung đĩa với
database, nên hạn mức chừa khoảng 35 GB cho database và hệ thống. Đầy thì mọi lần tải lên trả `409 MSG346`.
Đổi bằng `STORAGE_MAX_GB` trong `deploy/.env` (khi bàn giao, bên nhận đặt theo dung lượng đĩa của họ).

Trình duyệt không gọi thẳng kho tệp nên CSP trong `Caddyfile` giữ nguyên.

### 10. Máy chuyển chữ (tuỳ chọn)

Chuyển bản ghi thành chữ, Voice ID và ghi theo micro từng người đều cần worker nhận dạng giọng nói
([`workers/speech`](../workers/speech/README.md), [ADR-0026](../docs/05-decisions/0026-tu-chay-nhan-dang-giong-noi.md)).
Chưa bật thì app vẫn chạy, các chức năng đó báo `MSG312`. Worker cần khoảng 2,5 GB RAM, máy $7 (1 GB) **không chạy
nổi**: bật trên máy 1 GB thì server hết RAM. Có ba cách, chỉ khác nhau ở `deploy/.env`. Server test chạy
**cách A** từ 01/11/2026; **cách C** (Mac chạy trước, server dự phòng) là A cộng B.

Dù chọn cách nào, đặt khoá mã hoá giọng mẫu **một lần** rồi giữ nguyên (đổi khoá là mất mọi giọng mẫu đã lưu):

```bash
echo "VOICE_ID_KEY=$(openssl rand -base64 32)" >> ~/TrustCabinet/deploy/.env
```

#### Cách A: worker chạy trên server (cần máy 4 GB, $24/tháng)

Âm thanh không rời server; worker không mở cổng, chỉ app gọi vào trong mạng Docker.

1. **Lên máy 4 GB**: Lightsail → máy `trustcabinet` → **Stop**, rồi **Snapshots → Create snapshot**. Dừng
   máy trước để PostgreSQL ghi xong xuống đĩa. Từ **đúng snapshot vừa chụp** (xem ngày: tạo nhầm từ snapshot cũ
   là mất dữ liệu từ ngày đó tới nay) → **Create new instance**, chọn size **$24** (4 GB). Lightsail không đổi
   size tại chỗ. Tài khoản bị chặn gói này thì gửi case *Account and billing* cho AWS Support (xem §1).
2. **Chuyển IP tĩnh** sang máy mới: menu trái **Networking** → IP tĩnh → **Detach** khỏi máy cũ → **Attach**
   vào máy mới. Tên miền giữ nguyên. Mở lại firewall như §2 (máy mới tạo từ snapshot không mang theo firewall).
   Máy mới có **SSH host key mới**: cập nhật secret `DEPLOY_HOST_KEY` như bước 3 của *Thiết lập một lần*, không
   thì deploy báo `REMOTE HOST IDENTIFICATION HAS CHANGED`.
3. Trên máy mới, thêm vào `deploy/.env`:

   ```bash
   COMPOSE_PROFILES=speech
   SPEECH_URL=http://speech:8090
   ```

4. GitHub → **Actions → Deploy server test → Run workflow**. Lần đầu workflow build image worker (~950 MB) rồi
   chép sang, mất thêm vài phút. Các lần sau chỉ chép lại khi `workers/speech` đổi. Bước *Kiểm tra máy chuyển
   chữ* xanh là xong.
5. Xoá máy 1 GB cũ và các snapshot khi máy mới đã chạy ổn: máy đã Stop và snapshot vẫn bị tính tiền.

CPU của Lightsail là loại *burst*: chạy hết công suất được trong thời gian ngắn, chạy liên tục thì bị giới hạn.
Một câu nói chuyển chữ trong vài giây. Một bản ghi dài chạy chậm dần, và lúc đó phòng họp cũng có thể giật.

#### Cách B: worker chạy trên máy của nhóm, qua Tailscale

Server giữ nguyên máy 1 GB và gọi worker trên một máy của nhóm qua [Tailscale](https://tailscale.com), một mạng riêng
mã hoá giữa các máy đăng nhập cùng tài khoản ([ADR-0036](../docs/05-decisions/0036-may-chuyen-chu-tren-may-nhom-qua-tailscale.md)).
Không máy nào mở cổng ra internet. Âm thanh rời server sang máy đó nên chỉ dùng dữ liệu thử; máy đó tắt hoặc ngủ thì
các chức năng giọng nói báo `MSG312` như chưa bật.

1. **Máy chạy worker** (macOS): `brew install --cask tailscale-app && open -a Tailscale`, đăng nhập. Lấy IP:
   `tailscale ip -4` (dạng `100.x.y.z`). Chưa có lệnh `tailscale` thì dùng
   `/Applications/Tailscale.app/Contents/MacOS/Tailscale ip -4`.
2. **Server**: cài Tailscale và đăng nhập **cùng tài khoản** (lệnh in ra một link, mở link đó trên trình duyệt):

   ```bash
   curl -fsSL https://tailscale.com/install.sh | sh && sudo tailscale up
   ```

3. **Server**: thêm vào `deploy/.env`, **không** có dòng `COMPOSE_PROFILES=speech`:

   ```bash
   SPEECH_URL=http://100.x.y.z:8090
   SPEECH_API_KEY=<openssl rand -hex 32>
   ```

4. **Máy chạy worker**: chạy worker bằng venv (theo [`workers/speech/README.md`](../workers/speech/README.md)), nghe trên IP
   Tailscale, cùng khoá ở bước 3. `caffeinate -i` giữ máy không ngủ khi đang chạy:

   ```bash
   cd workers/speech && SPEECH_HOST=$(tailscale ip -4) SPEECH_API_KEY=<khoá> caffeinate -i .venv/bin/python -m speech
   ```

5. **Server**: kiểm tra server thấy worker, rồi khởi động lại app để nhận `.env` mới:

   ```bash
   curl -s http://100.x.y.z:8090/health && cd ~/TrustCabinet && docker compose -f deploy/docker-compose.yml up -d app
   ```

Muốn quay về cách A thì đổi `SPEECH_URL` thành `http://speech:8090` và thêm `COMPOSE_PROFILES=speech`.

#### Cách C: Mac chạy trước, worker trên server dự phòng

Mac M1 chạy thẳng bằng venv nhanh hơn server 2 vCPU 5–10 lần (RTF 0,07–0,10 so với 0,2–0,26), nhưng không bật suốt.
Cách C để Mac làm máy chính và worker của cách A làm dự phòng ([ADR-0081](../docs/05-decisions/0081-chuyen-chu-chay-may-mac-truoc-server-du-phong.md)):

- Mac không nhận kết nối trong 5 giây (tắt, ngủ, rời Tailscale), hoặc kết nối đứt khi đang chạy, thì app gửi lại cả
  tệp âm thanh sang worker trên server, và **2 phút** sau mới hỏi lại Mac. Trong 2 phút đó mọi việc đi thẳng sang
  server, câu nói theo micro không phải chờ 5 giây nữa.
- Mac đã trả lời thì không chuyển, kể cả khi đó là lỗi (`401` sai khoá, `400` tệp hỏng, `500`): lỗi đó cần sửa, không
  che đi. Sai khoá ở Mac thì mọi việc báo lỗi cho tới khi sửa khoá, không tự về server.
- Thanh tiến độ hỏi đúng máy đang chạy bản ghi. Mỗi lần chuyển, log app có một dòng
  `Speech primary unreachable ..., using backup`.
- Voice ID không đổi: hai máy chạy cùng model đã ghim mã băm, nên mẫu giọng thu lúc Mac bật vẫn so được với bản ghi chuyển
  chữ trên server và ngược lại. Mac phải chạy **đúng bản `workers/speech` của nhánh `app`**; lệch model thì mẫu giọng chỉ
  không được so, không so nhầm.

Âm thanh mọi cuộc họp, kể cả Mật, và mẫu giọng đi sang Mac khi Mac bật (qua Tailscale, mã hoá; worker không lưu gì).
Giữ Mac như giữ server: có mật khẩu, worker chỉ nghe trên IP Tailscale, có khoá.

1. **Server**: làm xong cách A (máy 4 GB, `COMPOSE_PROFILES=speech`) và bước 1–2 của cách B (Tailscale ở cả hai máy).
2. **Mac, một lần**: cài và tải model (Python 3.12 qua [uv](https://docs.astral.sh/uv/), `ffmpeg` để đọc webm, m4a, mp3):

   ```bash
   brew install uv ffmpeg
   git switch app && git pull                 # trong thư mục repo trên Mac
   cd workers/speech
   uv venv -p 3.12 .venv && uv pip install -p .venv -r requirements.txt
   .venv/bin/python fetch_models.py      # ~230 MB vào ~/.cache/trustcabinet-speech/models, kiểm tra mã băm
   ```

   Mỗi lần `workers/speech` trên `app` đổi (nhất là `models.manifest` hay `requirements.txt`): `git pull`, chạy lại hai
   lệnh `uv pip install` và `fetch_models.py`, rồi khởi động lại worker.
3. **Mac, mỗi lần chạy**: worker nghe trên **IP Tailscale** của Mac, không phải `0.0.0.0`: ở wifi quán cà phê,
   `0.0.0.0` mở worker cho mọi máy cùng mạng. `caffeinate -i` giữ máy không ngủ khi đang chạy:

   ```bash
   cd workers/speech                          # trong thư mục repo trên Mac
   SPEECH_HOST=$(tailscale ip -4) SPEECH_PORT=8090 SPEECH_API_KEY=<khoá> caffeinate -i .venv/bin/python -m speech
   ```

   `SPEECH_THREADS` để mặc định (4 luồng trên M1). Log in `listening on 100.x.y.z:8090, bearer auth on` là đúng.

   Muốn worker tự chạy khi đăng nhập thì tạo một LaunchAgent trong `~/Library/LaunchAgents/` (không có sẵn trong repo):
   `ProgramArguments` là `caffeinate -i <đường dẫn>/.venv/bin/python -m speech`, `WorkingDirectory` là thư mục
   `workers/speech`, `EnvironmentVariables` đặt `SPEECH_HOST` (ghi thẳng IP `100.x.y.z`, launchd không chạy được
   `$(…)`), `SPEECH_API_KEY` và `PATH` có `/opt/homebrew/bin` (để thấy `ffmpeg`), `KeepAlive` bật để launchd chạy lại
   khi worker thoát (lúc Tailscale chưa lên, worker không nghe được trên IP đó và thoát ngay). Nạp bằng
   `launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/<tên>.plist`.
4. **Server**: thêm vào `deploy/.env` (giữ `COMPOSE_PROFILES=speech`), rồi khởi động lại app:

   ```bash
   SPEECH_URL=http://100.x.y.z:8090
   SPEECH_BACKUP_URL=http://speech:8090
   SPEECH_API_KEY=<cùng khoá ở bước 3>
   ```

   ```bash
   curl -s http://100.x.y.z:8090/health && cd ~/TrustCabinet && docker compose -f deploy/docker-compose.yml up -d app
   ```

   Worker trong Docker không đặt khoá nên nhận request mang khoá của Mac. Hai máy phải báo cùng mã `embedding` trong
   `/health`; so với worker trên server:

   ```bash
   docker compose -f deploy/docker-compose.yml exec speech python -c "import urllib.request; print(urllib.request.urlopen('http://127.0.0.1:8090/health').read().decode())"
   ```

Bỏ cách C thì xoá `SPEECH_BACKUP_URL` và đổi `SPEECH_URL` về `http://speech:8090` (cách A).

### 11. Máy AI viết dự thảo biên bản (tuỳ chọn)

Nút "Tạo dự thảo" ở tab Biên bản cần một máy chạy model ngôn ngữ ([ADR-0054](../docs/05-decisions/0054-ai-du-thao-bien-ban-chay-tai-cho.md)).
Server test 4 GB không chạy nổi model, nên model chạy trên máy của nhóm, server gọi qua Tailscale như cách B ở §10.
Thiếu máy này thì app vẫn chạy; chỉ nút tạo dự thảo báo "Máy AI chưa sẵn sàng".

1. **Máy chạy AI**: cài Ollama, tải model, cho Ollama nghe trên IP Tailscale. `caffeinate -i` giữ máy không ngủ:

   ```bash
   brew install ollama && ollama pull qwen2.5:7b-instruct
   OLLAMA_HOST=$(tailscale ip -4):11434 caffeinate -i ollama serve
   ```

   Dùng llama.cpp thay Ollama cũng được: `llama-server -m <model>.gguf --host $(tailscale ip -4) --port 8080`, khi đó
   `AI_URL=http://100.x.y.z:8080/v1`.

2. **Server**: thêm vào `deploy/.env`, rồi khởi động lại app:

   ```bash
   AI_URL=http://100.x.y.z:11434/v1
   AI_MODEL=qwen2.5:7b-instruct
   ```

   ```bash
   curl -s http://100.x.y.z:11434/v1/models && cd ~/TrustCabinet && docker compose -f deploy/docker-compose.yml up -d app
   ```

3. **Máy dự phòng (tuỳ chọn)**: một máy thứ hai của nhóm làm như bước 1, cùng model, rồi thêm
   `AI_BACKUP_URL=http://100.a.b.c:11434/v1` vào `deploy/.env` và khởi động lại app như bước 2. Máy chính không nhận
   kết nối trong 10 giây thì dự thảo chuyển sang máy dự phòng, và 2 phút sau mới hỏi lại máy chính
   ([ADR-0063](../docs/05-decisions/0063-may-ai-du-phong.md)). Nút "Thử kết nối" ở trang Máy AI báo riêng từng máy.

Lời thoại cuộc họp đi từ server sang máy này, nên chỉ dùng máy của nhóm, qua Tailscale. Không trỏ `AI_URL` hay
`AI_BACKUP_URL` sang dịch vụ AI bên ngoài. Chọn model nào thì chạy bộ đo [`tests/ai/`](../tests/ai/README.md) trước để so.

## Sau khi bảo vệ xong

Xoá máy `trustcabinet-app` **và** IP tĩnh `trustcabinet-refactor-ip` trên Lightsail, các snapshot còn lại, rồi đóng tài khoản AWS. Tài khoản đang ở Paid
plan: hết credit là AWS trừ tiền thẻ.

## Lỗi thường gặp

| Hiện tượng | Kiểm tra |
|---|---|
| Trang không mở được, trình duyệt báo hết thời gian | Firewall Lightsail phải có HTTPS (443) |
| Trình duyệt báo chứng chỉ không hợp lệ | `logs caddy`; bản ghi DNS phải trỏ đúng IP tĩnh, `SITE_ADDRESS` phải khớp tên miền |
| `502 Bad Gateway` | App đang khởi động hoặc chết — `logs app` |
| Workflow deploy đỏ ở bước SSH | `DEPLOY_HOST` / `DEPLOY_HOST_KEY` sai, hoặc đã đổi IP tĩnh |
| Workflow deploy đỏ ở bước *Khởi động lại* | Log của bước: `pg_dump` lỗi (đĩa đầy, `postgres` không chạy) hay `--migrate` lỗi (dòng `crit:`). Server đã quay về bản trước; sửa migration trên nhánh của server bằng PR mới. Bản trước không chạy được thì *Khôi phục database* |
| Workflow deploy đỏ ở bước *Kiểm tra*, `/api/health` trả `503` | App không tới được database: `logs app`, `logs postgres`. Server đã quay về bản trước |
| Đăng nhập xong bị văng ra ngay | Phải vào bằng `https://`; cookie refresh token chỉ gửi qua HTTPS |
| Hết ổ đĩa | `docker system prune -f` (không có `-v`, để giữ database) |
| Vào phòng họp báo mất kết nối, hoặc quay mãi không thấy ai | Firewall Lightsail phải có 7881/TCP và 7882/UDP; `logs livekit \| grep -i nodeIP` phải ra IP tĩnh, không phải 172.x; thử bằng 4G để loại trừ Wi-Fi chặn cổng |
| Workflow deploy đỏ ở bước *Kiểm tra*, báo `/rtc/validate` | `logs livekit` và `logs caddy`; container `livekit` phải đang chạy (`ps`). `/rtc/validate` trả 200 là Caddy còn chạy Caddyfile cũ: `docker compose -f deploy/docker-compose.yml restart caddy` (Caddyfile mount từng file, sửa file xong container không tự đọc lại) |

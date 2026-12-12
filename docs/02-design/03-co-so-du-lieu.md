# Cơ sở dữ liệu — cài đặt và migration

**Migration SCRUM-26:** `AddAttendanceVersions` thêm đúng hai cột `attendance_version bigint NOT NULL DEFAULT 0` trên `meeting_participants` và `meeting_guest_invitations`, giữ nguyên dữ liệu nghiệp vụ. Tách khỏi migration SCRUM-20; không chỉnh migration cũ. Down chỉ dùng cho database test dùng một lần vì xóa lịch sử version. Không tự áp dụng lên server chung. [Contract](../03-api/10-diem-danh.md#5-database-và-vận-hành).

**Migration SCRUM-20:** `20261014114845_MeetingParticipantLifecycleAndGuestInvitations` có preflight dừng khi legacy Guest/delegation hoặc nhiều Chair; không tự xóa/mapping dữ liệu. Downgrade bị chặn nếu đã phát sinh Guest/grants/dispatch/removed history. Chuẩn bị backup và forward fix/mapping được review trước khi áp dụng lên database dùng chung; chi tiết [API §6](../03-api/09-thanh-phan-tham-du.md#6-migration). Test migration chạy trên database PostgreSQL riêng, không sửa schema thủ công của dự án.

PostgreSQL + EF Core 10 (Npgsql), **code-first**: mô hình nằm trong code C#, schema sinh ra từ
migration. Không sửa database bằng tay — sửa entity rồi tạo migration.

Mô hình dữ liệu: [02-erd.md](02-erd.md). Vì sao PostgreSQL chứ không phải SQL Server:
[ADR-0003](../05-decisions/0003-chon-postgresql-thay-cho-sql-server.md).

## Lần đầu trên máy mới

### 1. Dựng PostgreSQL

**Cách nhanh nhất — Docker** (repo có sẵn [docker-compose.yml](../../docker-compose.yml)):

```bash
cp .env.example .env        # rồi mở .env đặt mật khẩu của riêng bạn
docker compose up -d
docker compose ps           # chờ STATUS là "healthy" — thường dưới 10 giây
```

`.env` đã nằm trong `.gitignore`. Đừng commit nó, và đừng dùng lại mật khẩu này ở đâu khác.

Ảnh `postgres:17-alpine` có sẵn bản arm64 nên chạy native trên cả máy Apple Silicon lẫn Intel,
không phải emulation.

**Hoặc cài trực tiếp**: PostgreSQL 15 trở lên, bằng installer chính thức, Homebrew hay apt đều
được. Nhớ tạo database và user trùng với `docker-compose.yml`, hoặc sửa chuỗi kết nối cho khớp.

### 2. Khai báo chuỗi kết nối

Chuỗi kết nối **không nằm trong repo**. `appsettings.json` để trống có chủ đích — mỗi người tự đặt
bằng user-secrets:

```bash
dotnet user-secrets set "ConnectionStrings:TrustCabinet" \
  "Host=localhost;Port=5432;Database=trustcabinet;Username=trustcabinet;Password=<mật khẩu trong .env>" \
  --project backend/TrustCabinet.Web
```

user-secrets lưu ngoài thư mục repo nên không thể commit nhầm. `UserSecretsId` đã nằm sẵn trong
`TrustCabinet.Web.csproj` nên không cần chạy `dotnet user-secrets init`. Khi triển khai thật thì
dùng biến môi trường `ConnectionStrings__TrustCabinet`.

Chưa đặt mà chạy app thì backend dừng ngay với thông báo chỉ đúng vào lệnh trên — đó là cố ý, chạy
với database sai còn tệ hơn là không chạy.

### Cấu hình PostgreSQL cho integration test

Các repository test chạy trên PostgreSQL thật không dùng connection string trong source code hay
user-secrets của ứng dụng. Chúng đọc cấu hình theo thứ tự:

1. `TRUSTCABINET_TEST_CONNECTION_STRING` — dùng khi cần chỉ định đầy đủ host, port và tài khoản;
2. biến môi trường `POSTGRES_PASSWORD`;
3. `POSTGRES_PASSWORD` trong file `.env` ở gốc repo hoặc worktree đang chạy test.

Vì vậy mỗi Git worktree phải có `.env` riêng, hoặc terminal chạy test phải có một trong hai biến môi
trường trên. Thiếu cả ba nguồn thì toàn bộ integration test PostgreSQL sẽ thất bại trước khi chạy
assertion. CI đặt `POSTGRES_PASSWORD` cho PostgreSQL service dùng một lần.

### 3. Chạy ứng dụng

```bash
dotnet run --project backend/TrustCabinet.Web
```

Ở môi trường Development, ứng dụng **tự chạy migration và seed dữ liệu mẫu khi khởi động**, nên
không cần nhớ lệnh nào sau khi `git pull` về một migration mới. Muốn tự kiểm soát thì đặt
`Database:MigrateAndSeedOnStartup` thành `false` trong `appsettings.Development.json`.

Ngoài Development thì **không bao giờ** tự migrate khi khởi động. Migrate là một bước riêng của
triển khai: `dotnet TrustCabinet.Web.dll --migrate` áp dụng migration còn thiếu cùng dữ liệu tham chiếu
rồi thoát, không mở web server (mã thoát 0 là xong, 1 là lỗi). Server test chạy lệnh này ở mỗi lần
deploy, sau khi backup database và trước khi đổi sang bản mới
([ADR-0047](../05-decisions/0047-server-test-chay-staging-deploy-an-toan.md),
[deploy/README.md](../../deploy/README.md)). Ở máy mình cũng chạy được:
`dotnet run --project backend/TrustCabinet.Web -- --migrate`.

### 4. Phòng họp trực tuyến (chỉ khi làm phần gọi)

Phòng họp chạy trên LiveKit ([ADR-0010](../05-decisions/0010-phong-hop-truc-tuyen-dung-livekit-sfu.md)).
Không làm phần này thì bỏ qua: backend vẫn chạy, các endpoint gọi trả `503`.

```bash
# 1. Đặt secret (ít nhất 32 ký tự) trong .env — xem .env.example
echo "LIVEKIT_API_SECRET=$(openssl rand -hex 24)" >> .env

# 2. Cho backend biết cùng secret đó
dotnet user-secrets set "LiveKit:ApiSecret" "<giá trị vừa đặt>" --project backend/TrustCabinet.Web

# 3. Chạy LiveKit (profile riêng, docker compose up -d thường không bật nó)
docker compose --profile calls up -d livekit
curl http://localhost:7880        # trả "OK"
```

Địa chỉ và tên key đã có sẵn trong `appsettings.Development.json`. Cuộc họp demo
"Rà soát kế hoạch chuyển đổi số" đang `InProgress` và có sẵn ba thành phần tham dự (`chutoa@`,
`thuky@`, `thanhvien@`) để thử phòng họp.

Trên Linux, webhook từ container gọi về `host.docker.internal:5225` có thể không tới Kestrel đang
bind `localhost`. Chạy backend với `--urls http://0.0.0.0:5225`, hoặc bỏ qua: job đối soát bù lại
trong 30 giây.

### 5. Kho tệp tài liệu

Tài liệu cuộc họp lưu trên kho đối tượng có API S3: SeaweedFS tự host ở server `app` (chỉ nằm trong mạng Docker, không mở cổng ra ngoài,
xem [deploy/README.md §9](../../deploy/README.md)) và SeaweedFS ở máy dev. Không làm phần tài liệu thì bỏ qua:
backend vẫn chạy, tải tài liệu trả `503/MSG166`.

`docker compose up -d` đã bật SeaweedFS ở `http://localhost:8333` (không xác thực). Tạo bucket một lần, rồi
cho backend biết địa chỉ — bốn giá trị đều phải có, key bất kỳ vì SeaweedFS dev không kiểm:

```bash
# Tạo bucket trước. Đừng để SeaweedFS tự tạo ở lần ghi đầu: bucket đó ghi được nhưng đọc lại báo NoSuchBucket.
curl -X PUT http://localhost:8333/trustcabinet-dev      # PowerShell: curl.exe -X PUT ...

dotnet user-secrets set "FileStorage:ServiceUrl" "http://localhost:8333" --project backend/TrustCabinet.Web
dotnet user-secrets set "FileStorage:BucketName" "trustcabinet-dev" --project backend/TrustCabinet.Web
dotnet user-secrets set "FileStorage:AccessKeyId" "dev" --project backend/TrustCabinet.Web
dotnet user-secrets set "FileStorage:SecretAccessKey" "dev" --project backend/TrustCabinet.Web
```

Test tự động không cần kho thật: chúng dùng bản giả trong bộ nhớ.

## Dữ liệu tham chiếu — bắt buộc phải seed

Khác với dữ liệu mẫu ở mục dưới (chỉ có ở Development), **ma trận `role_capabilities` là dữ liệu
tham chiếu mà mọi môi trường đều phải có**. Bảng này quyết định vai trò nào làm được gì.

Từ `SCRUM-60`, model **không còn khai báo các dòng này bằng `HasData`** nữa. Quản trị viên sửa
được ma trận lúc chạy, mà `HasData` thì khiến migration sau sinh `UPDATE`/`DELETE` đè lên đúng
những sửa đổi đó — lý do đầy đủ ở
[ADR-0007](../05-decisions/0007-ma-tran-phan-quyen-sua-duoc-luc-chay.md).

**Database migrate từ đầu vẫn có sẵn ma trận**, vì migration `InitialCreate` có lệnh `InsertData`
chèn đúng 5 dòng đó, và migration đã lên `main` thì không sửa được nữa. Nên luồng thông thường
không phải làm gì thêm.

[`ReferenceDataSeeder`](../../backend/TrustCabinet.Infrastructure/Seed/ReferenceDataSeeder.cs) là
**lưới an toàn** cho trường hợp bảng rỗng: restore một bản dump không kèm dữ liệu của migration đó,
hoặc dựng schema bằng cách khác. Bảng rỗng nghĩa là không vai trò nào có `AdminUsers` → **không ai
đăng nhập vào sửa được**, chỉ còn cách `INSERT` thẳng vào database.

| Môi trường | Cách seed |
|---|---|
| Development | Tự động, cùng lúc với migrate và dữ liệu mẫu. Không phải làm gì thêm. |
| Ngoài Development | Bật `Database:SeedReferenceDataOnStartup` nếu muốn có lưới an toàn lúc khởi động. |

Seeder chỉ chèn khi bảng **rỗng hoàn toàn**, nên nó không bao giờ đè lên chỉnh sửa của quản trị
viên — kể cả khi chạy ở mỗi lần khởi động. Bù từng dòng thiếu thì không phân biệt được với một
dòng quản trị viên đã cố ý gỡ, nên seeder không làm việc đó.

Kiểm tra nhanh xem đã seed chưa:

```sql
SELECT role, capability FROM role_capabilities ORDER BY role;
```

## Dữ liệu mẫu

Seed chỉ chạy khi bảng `users` rỗng, nên khởi động lại không nhân bản hay đè lên dữ liệu bạn đang
làm dở. Muốn làm lại từ đầu: `docker compose down -v && docker compose up -d` rồi chạy lại app.

Gồm 4 người dùng (mỗi vai trò một người) và 5 cuộc họp giống hệt dữ liệu cứng mà giao
diện đang dùng, để màn hình nhìn không khác gì trước khi có backend.

Cả 4 tài khoản dùng chung một mật khẩu: **`TrustCabinet@2026`** (hằng số `DemoPassword` trong
`DevelopmentDataSeeder`). Mật khẩu được băm lúc seed chứ không dán sẵn hash vào source — một hash
trong repo public thì vẫn là credential, và nó sẽ âm thầm hết khớp nếu tham số của hasher đổi.

> **Mật khẩu biết trước này chỉ tồn tại trong Development và trên server test.** `DevelopmentDataSeeder`
> chỉ chạy khi app khởi động ở Development (xem `MigrateAndSeedDevelopmentAsync`), hoặc khi người vận hành
> gọi rõ `--migrate --seed-demo` để dựng lại server test từ database rỗng (ADR-0047). Không triển khai
> thật nào mang tài khoản mật khẩu công khai. Bản ghi trước đây của tài liệu này — *"để repo public mà seed
> sẵn mật khẩu biết trước là mời người ta vào"* — nói về việc seed mật khẩu cho **mọi** môi trường;
> ranh giới Development mới là thứ làm cho việc này an toàn, chứ không phải việc giấu mật khẩu đi.

Cơ sở dữ liệu Development dựng từ trước `SCRUM-11` có `password_hash` là chuỗi đánh dấu
`SET-BY-SCRUM-11`. Seeder tự thay giá trị đó bằng hash thật khi khởi động, nên không cần dựng lại
DB; nó chỉ đụng đúng những dòng mang chuỗi đó, không đè mật khẩu ai đặt tay.

## Quy ước đặt tên

Bảng và cột dùng **snake_case** (`meeting_status_history`, `created_by_id`), sinh tự động từ
`UseSnakeCaseNamingConvention()`. Lý do: PostgreSQL hạ chữ thường mọi identifier không đóng ngoặc
kép, nên để PascalCase thì mọi câu SQL viết tay đều phải gõ `SELECT * FROM "Meetings"`. Trong code
C# tên vẫn là `Meeting.Title` như bình thường — EF lo phần ánh xạ.

Bảng lịch sử migration cũng đổi thành `__ef_migrations_history` cho đồng bộ, thay vì
`__EFMigrationsHistory` mặc định của EF.

## Xem dữ liệu bằng DBeaver

Khi cần nhìn thẳng vào bảng — kiểm tra migration chạy đúng chưa, seed vào chưa, cột kiểu gì.

1. **Database → New Database Connection → PostgreSQL**.
   Lần đầu DBeaver sẽ hỏi tải driver, bấm *Download*.
2. Điền:

   | Trường | Giá trị |
   |---|---|
   | Host | `localhost` |
   | Port | `5432` |
   | Database | `trustcabinet` |
   | Username | `trustcabinet` |
   | Password | mật khẩu trong `.env` của bạn |

3. **Test Connection** → *Finish*. Không phải chỉnh gì về SSL: container dev không bật TLS và
   driver PostgreSQL không ép, khác hẳn SQL Server.

Duyệt tới bảng: `trustcabinet` → **Schemas** → `public` → **Tables**. Chuột phải một bảng →
*View Data*, hoặc mở SQL Editor (`Ctrl/Cmd + ]`) rồi chạy:

```sql
SELECT title, status, sensitivity, mode FROM meetings ORDER BY title;
SELECT full_name, email, role FROM users ORDER BY role;
SELECT role, capability FROM role_capabilities ORDER BY role;
SELECT from_status, to_status, occurred_at FROM meeting_status_history ORDER BY occurred_at;

-- EF ghi lại các migration đã áp ở đây
SELECT * FROM __ef_migrations_history;
```

`__ef_migrations_history` là chỗ đầu tiên nên nhìn khi nghi ngờ database lệch với code: nó liệt kê
đúng những migration đã chạy.

> **Chỉ đọc, đừng sửa.** Database là code-first — sửa bảng bằng tay sẽ lệch với migration, và
> người tiếp theo chạy `database update` sẽ gặp lỗi khó hiểu. Muốn đổi schema thì sửa entity rồi
> tạo migration.

Không dùng DBeaver cũng được — pgAdmin kết nối y hệt, hoặc gõ thẳng trong container:

```bash
docker exec -it trustcabinet-postgres psql -U trustcabinet -d trustcabinet -c "\dt"
```

## Vòng đời migration

```bash
# Sau khi sửa entity hoặc configuration
dotnet dotnet-ef migrations add TenMigrationRoRang \
  --project backend/TrustCabinet.Infrastructure \
  --startup-project backend/TrustCabinet.Web \
  --output-dir Migrations

# Áp lên database (Development thì app tự làm khi khởi động)
dotnet dotnet-ef database update \
  --project backend/TrustCabinet.Infrastructure \
  --startup-project backend/TrustCabinet.Web

# Gỡ migration mới tạo nhưng CHƯA commit và CHƯA ai áp
dotnet dotnet-ef migrations remove \
  --project backend/TrustCabinet.Infrastructure \
  --startup-project backend/TrustCabinet.Web
```

`dotnet-ef` được ghim phiên bản trong [dotnet-tools.json](../../dotnet-tools.json), chạy
`dotnet tool restore` một lần là có. Không cần cài global.

`migrations add` không cần database đang chạy: EF chỉ đọc mô hình, thông qua
`TrustCabinetDbContextFactory` trong project Infrastructure.

### Quy tắc

- **Migration đã merge vào `main` là bất biến.** Muốn sửa thì thêm migration mới, không sửa file cũ
  — người khác đã áp nó lên database của họ rồi.
- Commit cả file migration lẫn `TrustCabinetDbContextModelSnapshot.cs`. Thiếu snapshot thì
  migration kế tiếp sinh ra sai.
- Đặt tên migration theo việc nó làm (`AddDocumentTables`), không phải theo ngày.
- Hai người cùng thêm migration trong một sprint thì người merge sau phải rebase và sinh lại
  migration của mình — EF không tự trộn hai snapshot.

## PostgreSQL integration tests

Chạy `dotnet test TrustCabinet.sln` khi PostgreSQL dev đang hoạt động. Tài khoản test cần quyền
tạo database; test không được skip nếu PostgreSQL không kết nối được.

Các test case access/auth, notification, email và meeting dùng database có suffix GUID để các
lượt chạy không đụng dữ liệu của nhau. Các fixture access/auth, notification và email dùng
[`PostgreSqlTestDatabase`](../../tests/TrustCabinet.Web.Tests/PostgreSqlTestDatabase.cs) để sở hữu
`NpgsqlDataSource` và connection pool riêng. Khi teardown, đóng `DbContext` rồi dispose data source
trước khi `DROP DATABASE`. Không dùng `EnsureDeletedAsync`, `DROP DATABASE ... WITH (FORCE)` hoặc
`ClearAllPools` để cleanup các fixture này: chúng có thể cần quyền terminate process hoặc ảnh hưởng
pool của test khác. Fixture meeting đã có database riêng; teardown chỉ đóng pool của connection
string fixture đó bằng `ClearPool` rồi xóa database, không đóng pool của test khác. Assertion lỗi
nghiệp vụ và test concurrency vẫn chạy trên PostgreSQL thật.

Schema không dựng lại cho từng test case. Lần đầu một lượt chạy cần một schema (`EnsureCreated`,
migrate hết, hoặc migrate tới một migration cụ thể cho test migration),
[`PostgreSqlSchemaTemplates`](../../tests/TrustCabinet.Web.Tests/PostgreSqlSchemaTemplates.cs) dựng
nó một lần vào database mẫu `trustcabinet_template_<GUID v7>`, rồi mỗi test tạo database của mình
bằng `CREATE DATABASE … TEMPLATE` — bản sao y hệt, nhanh hơn nhiều so với chạy lại migration. Test
vẫn gọi `MigrateAsync`/`EnsureCreatedAsync` như cũ; trên bản sao các lệnh đó không còn gì để làm.
Fixture mới gọi `Database.CreateFromTemplateAsync(TestSchema.Migrated)` (hoặc schema nó cần) trước
kết nối đầu tiên; quên dòng đó thì test vẫn đúng, chỉ chậm vì tự migrate lại từ đầu.
Database mẫu chỉ thuộc lượt chạy đã dựng nó và bị xoá khi tiến trình test thoát; lượt bị kill giữa
chừng để lại mẫu thì lượt sau xoá các mẫu cũ hơn 12 giờ. Đừng mở kết nối vào database mẫu:
PostgreSQL từ chối sao chép database đang có phiên mở.

## Ba cái bẫy riêng của PostgreSQL

Ai từng làm SQL Server rất dễ vấp:

- **`DateTimeOffset` phải có offset bằng 0.** Npgsql ánh xạ nó sang `timestamptz` và ném lỗi nếu
  offset khác 0. Luôn dùng `DateTimeOffset.UtcNow`, và khi nhận giờ từ client thì
  `.ToUniversalTime()` trước khi lưu.
- **So sánh chuỗi phân biệt hoa thường.** Khác SQL Server. Cột `users.email` dùng kiểu `citext` nên
  so sánh không phân biệt hoa thường — cột nào khác cần điều đó thì phải khai báo rõ, đừng cho là
  mặc định.
- **`LIKE` cũng phân biệt hoa thường** — tìm kiếm cho người dùng phải dùng `ILIKE`. Tìm cuộc họp
  (`SCRUM-18`) còn bỏ qua dấu: `strpos(lower(unaccent(title)), lower(unaccent(q))) > 0` (extension
  `unaccent`, SCRUM-148). Đừng ghép `unaccent` với `LIKE`: nó biến `％ ＿ ＼` toàn độ rộng thành
  `% _ \`, tức wildcard, sau khi đã escape.

## Cấu trúc project

| Project | Chứa gì |
|---|---|
| `TrustCabinet.Domain` | Entity, enum, rule và policy. Không tham chiếu project hay package nào, không biết gì về database |
| `TrustCabinet.Application` | Service use case, DTO và port: interface repository, query, adapter và `IUnitOfWork`. Chỉ tham chiếu Domain, không biết EF Core |
| `TrustCabinet.Infrastructure` | `DbContext`, cấu hình bảng, migration, seed; repository và query cài port của Application; `EfUnitOfWork` và bộ dịch lỗi PostgreSQL trong `Persistence/` |
| `TrustCabinet.Web` | API, hub, worker. Gọi Application; chỉ `Program.cs` (gọi `AddApplication()` rồi `AddTrustCabinetDatabase()`) và `DatabaseMigrationCommand.cs` dùng Infrastructure |

Domain và Application tách khỏi EF để quy tắc nghiệp vụ không bị buộc vào một ORM cụ thể và unit test được không cần
PostgreSQL. Service ghi và đọc trong `IUnitOfWork.ExecuteAsync`; chỉ `Persistence/PersistenceExceptionTranslator` biết
`SqlState` và tên index, rồi dịch thành `UniqueConflictException`, `ReferenceConflictException`,
`ConcurrencyConflictException` hoặc `PersistenceUnavailableException`. Quyết định ở
[ADR-0064](../05-decisions/0064-backend-bon-project-clean-architecture.md), quy chuẩn ở
[11-quy-chuan-clean-architecture.md](11-quy-chuan-clean-architecture.md).

## Mã hoá lúc lưu (ADR-0105)

Tệp tài liệu trong SeaweedFS, tệp âm thanh trong `Recordings:StorageRoot` và bảy cột nội dung họp và kết quả biểu quyết
được mã hoá ở tầng ứng dụng ([ADR-0105](../05-decisions/0105-ma-hoa-du-lieu-luc-luu.md), SCRUM-291, SCRUM-292). Bản gỡ băng
không mã hoá.

- **Khoá.** `Encryption:Key`, base64 của 32 byte. Ở Development **không cần đặt**: khoá suy ra từ `Authentication:SigningKey`.
  Muốn thử đúng như server thì `dotnet user-secrets set "Encryption:Key" "$(openssl rand -base64 32)" --project backend/TrustCabinet.Web`;
  đổi khoá sau khi đã có dữ liệu là mất dữ liệu đó (xoá database và `App_Data/recordings` để làm lại). Ngoài Development thiếu
  khoá thì app không khởi động. Test tự đặt một khoá cố định (`tests/TrustCabinet.Web.Tests/TestEncryption.cs`).
- **Cột mã hoá** lưu `enc:v1:<base64>`: `meeting_summaries.content`, `meeting_minutes.content`, `meeting_minutes.rejection_reason`,
  `voting_sessions.conclusion`, `voting_sessions.conclusion_note`, `voting_options.ballot_count`, `vote_choices.voting_option`.
  Xem bằng DBeaver chỉ thấy bản mã; đọc qua app. Không viết `WHERE`, `ORDER BY` hay `SUM` lên các cột này: database chỉ thấy bản mã.
  Cột mới cần mã hoá thì cấu hình bằng `.IsEncryptedAtRest(...)` và thêm vào danh sách trong `DatabaseModelTests`.
- **Tệp** bắt đầu bằng dấu `89 54 43 45 4E 43 0D 0A` (`\x89TCENC\r\n`). Mở tệp âm thanh trên đĩa bằng trình phát sẽ không nghe được;
  nghe qua app.
- **Dữ liệu cũ** (lưu trước bản này, không có tiền tố hay dấu nhận dạng) vẫn đọc được.
  `dotnet run --project backend/TrustCabinet.Web -- --encrypt-existing` mã hoá nó một lần; chạy lại được, cái đã mã hoá thì bỏ qua.

## Dọn dữ liệu định kỳ

[ADR-0067](../05-decisions/0067-don-du-lieu-dinh-ky.md) — `DataRetentionWorker` chạy lúc khởi động rồi mỗi `Retention:IntervalMinutes` phút. Không cần
migration: các cột bị xoá trắng (`email_messages.body`, `html_body`, `calendar_attachment`) đã cho phép rỗng hoặc `null`.

| Khoá `Retention:*` | Mặc định | Làm gì |
|---|---|---|
| `IntervalMinutes` | `60` | Khoảng giữa hai lần chạy (1–1440) |
| `OrphanAudioGraceHours` | `24` | Tệp âm thanh dưới `Recordings:StorageRoot` không có dòng `recordings` (chưa `Deleted`) hay `speech_clips` nào trỏ tới, không được ghi trong ngần ấy giờ, thì bị xoá (tối thiểu 1) |
| `ReadNotificationDays` | `90` | Thông báo đã đọc, tạo quá ngần ấy ngày, bị xoá |
| `NotificationDays` | `180` | Mọi thông báo tạo quá ngần ấy ngày bị xoá (không nhỏ hơn `ReadNotificationDays`) |
| `GuestChallengeDays` | `1` | Mã OTP của Khách hết hạn quá ngần ấy ngày bị xoá |
| `EmailBodyDays` | `30` | Thư `Sent`/`Failed` tạo quá ngần ấy ngày bị xoá trắng nội dung, giữ dòng |

Job cũng xoá biểu quyết nháp còn sót trong cuộc họp đã huỷ. Không bao giờ xoá `meeting_status_history`, `audit_log`, biên
bản đã ban hành, dòng `recordings` đã xoá, `guest_sessions` và mẫu giọng (mẫu giọng theo sự đồng ý, không theo thời gian).

## Migration Agenda SCRUM-98

`SynchronizeAgendaWithPoRequirements` bỏ cột duration, thêm Guest presenter và conclusion/author/time nullable, check và FK Restrict. Cột presenter_name giữ nguyên dữ liệu lịch sử. Không reset seed, không đổi các bảng Meeting/Participants/Documents/Minutes/Notification/Email.

Trước rollout phải backup database và kiểm khả năng restore; Frontend phải được tích hợp contract mới. Down chủ động ném lỗi vì không thể khôi phục duration đã bỏ. Dùng backup đã kiểm chứng hoặc forward fix, không tạo duration giả. Khi phát triển/kiểm thử SCRUM-98 chỉ migrate database test riêng; không tự chạy startup Development hay migrate trên server chung.

# 07 · Class diagram

Một đầu mối cho **mục lục, quy ước Design Class Diagram (DCD) và kết quả rà soát**. Đọc file này
trước khi tạo, sửa hoặc review class diagram. Tên UML, stereotype, attribute và operation dùng
English; phần giải thích dùng tiếng Việt.

## 1. Mục lục và phạm vi

Mỗi feature có một source `.drawio` và một ảnh `.drawio.png` cùng tên. Source là bản editable;
PNG phải xuất từ đúng source đó. Các sơ đồ là **Design Class Diagram (DCD) theo feature**, được
xây dựng ở bước thiết kế trước triển khai từ Use Case, Business Rules, Sequence Diagram và
kiến trúc đã chốt.

| Feature | Source / PNG | UC trong phạm vi |
|---|---|---|
| FE-01 Authentication | [drawio](feature-01-auth-class-diagram.drawio) · [PNG](feature-01-auth-class-diagram.drawio.png) | UC-01–UC-04 |
| FE-02 User Management | [drawio](feature-02-user-management-class-diagram.drawio) · [PNG](feature-02-user-management-class-diagram.drawio.png) | UC-05–UC-08, gồm UC-06a–c |
| FE-03 Role Management | [drawio](feature-03-role-management-class-diagram.drawio) · [PNG](feature-03-role-management-class-diagram.drawio.png) | UC-09–UC-12, gồm UC-11a–c |
| FE-04 Meeting Management | [drawio](feature-04-meeting-management-class-diagram.drawio) · [PNG](feature-04-meeting-management-class-diagram.drawio.png) | UC-13–UC-22 |
| FE-05 Agenda Management | [drawio](feature-05-agenda-management-class-diagram.drawio) · [PNG](feature-05-agenda-management-class-diagram.drawio.png) | UC-23–UC-28, gồm UC-23a–d |
| FE-06 Meeting Participant Management | [drawio](feature-06-meeting-participant-management-class-diagram.drawio) · [PNG](feature-06-meeting-participant-management-class-diagram.drawio.png) | UC-29–UC-34, gồm UC-30a–c |
| FE-07 Personal Document Library & Meeting Document Management | [drawio](feature-07-document-management-class-diagram.drawio) · [PNG](feature-07-document-management-class-diagram.drawio.png) | UC-35–UC-42, gồm UC-35a–b, UC-36a–d, UC-37a, UC-40a–c và UC-41a–d |
| FE-08 Online Meeting Room | [drawio](feature-08-online-meeting-room-class-diagram.drawio) · [PNG](feature-08-online-meeting-room-class-diagram.drawio.png) | UC-43–UC-50, gồm UC-45a–d |
| FE-09 Meeting Recording | [drawio](feature-09-meeting-recording-class-diagram.drawio) · [PNG](feature-09-meeting-recording-class-diagram.drawio.png) | UC-51–UC-53, gồm UC-51a–c, UC-52a và UC-52c–e |
| FE-10 Transcription, Speaker Identification & Meeting Summary | [drawio](feature-10-transcription-voice-id-class-diagram.drawio) · [PNG](feature-10-transcription-voice-id-class-diagram.drawio.png) | UC-54–UC-61, gồm UC-54a–b, UC-55a–d, UC-56a–f và UC-57a–d |
| FE-11 Voting Management | [drawio](feature-11-voting-management-class-diagram.drawio) · [PNG](feature-11-voting-management-class-diagram.drawio.png) | UC-62–UC-68, gồm UC-62a–b và UC-68a–b |
| FE-12 Meeting Minutes & Approval | [drawio](feature-12-minutes-management-class-diagram.drawio) · [PNG](feature-12-minutes-management-class-diagram.drawio.png) | UC-69–UC-75 |
| FE-13 Email & In-App Notification | [drawio](feature-13-notification-management-class-diagram.drawio) · [PNG](feature-13-notification-management-class-diagram.drawio.png) | UC-76–UC-78, gồm UC-77a–b |
| FE-14 Reporting & Statistics | [drawio](feature-14-reporting-class-diagram.drawio) · [PNG](feature-14-reporting-class-diagram.drawio.png) | UC-79a–b |
| FE-15 Working Calendar & Meeting Time Search | [drawio](feature-15-calendar-sharing-class-diagram.drawio) · [PNG](feature-15-calendar-sharing-class-diagram.drawio.png) | UC-80a–f và UC-81a–c |

Mã UC trong bảng theo [danh mục hiện hành](../01-requirements/00-master-use-case-inventory.md#4-danh-mục-use-case-theo-feature).
Sơ đồ trình bày các lớp, cổng và quan hệ cần để hiểu từng feature. Tên thao tác có thể lược
`Async`, `CancellationToken` và kiểu bao `Task`. Các ghi chú ở §6–8 ghi lại từng đợt
thiết kế trước đây, với mã UC tại thời điểm đó.

Ở mục II của [Report 4](../08-reports/source/Report-4_Software%20Design%20Specification.docx),
Figure 1.1–15.1 lần lượt dùng 15 ảnh cùng tên trong bảng. FE-07, FE-09, FE-10 và FE-11 có thêm
ba trang chi tiết theo luồng trong mỗi source draw.io. Hình tổng quan giữ các lớp và cổng giải thích
luồng chính, quyền truy cập và ranh giới chức năng. Hình chi tiết giữ các cổng như khóa phiên khách
khi bình luận (7.1c), dựng lại bản ghi khi xoá nguồn (9.1c), xoá mẫu khi rút đồng ý Voice ID (10.1b),
đọc nguồn tóm tắt (10.1c), cập nhật biểu quyết (11.1a) và đính kèm tài liệu (11.1c). Các thao tác
phụ trợ như audit hoặc cập nhật sau giao dịch có thể hiện bằng trách nhiệm ở lớp điều phối.
Report 4 đặt các hình chi tiết ngay sau
hình tổng quan, ví dụ Figure 7.1a–7.1c. PNG cạnh source là bản xuất của trang đầu. Khi cập nhật
hình chi tiết, dùng `--page-index` (đếm từ 1) để xuất đúng trang rồi thay hình tương ứng trong DOCX.

## 2. Nguồn và cách xử lý khác biệt

1. **Yêu cầu mới nhất đã chốt:** Jira và ghi chú thay đổi; đối chiếu UC/BR trong
   [Report 3](../08-reports/Report-3_Software_Requirement_Specification.md),
   [UC inventory](../01-requirements/00-master-use-case-inventory.md),
   [UC Specification](../01-requirements/05-use-case-specifications.md) và
   [Business Rules](../01-requirements/06-business-rules.md). Kiểm tra phiên bản/ngày và tên UC;
   không suy ra UC hiện hành từ số cũ trong tiêu đề sequence.
2. **Sequence cùng phạm vi:** đọc toàn bộ source `.txt` của feature trong
   [06-sequencediagram](../06-sequencediagram/README.md), kiểm tra trạng thái phê duyệt và lập
   traceability. Sequence là bằng chứng về tương tác; mâu thuẫn với UC/BR phải được ghi riêng.
3. **Entity và kiến trúc:** dùng Entity Descriptions của Report 3,
   [ERD mục tiêu](../02-design/02-erd.md) và ADR đã chấp nhận còn phù hợp. ERD mục tiêu khác schema
   hiện tại; không tự đổi entity, enum, quyền hay lifecycle chỉ để khớp code.
4. **Đối chiếu khi review:** dùng code để phát hiện khác biệt giữa thiết kế và triển khai. DCD lấy
   trách nhiệm và quan hệ từ yêu cầu và quyết định thiết kế. Ghi rõ khác biệt cần xác nhận.
5. **Message:** nguồn chuẩn duy nhất là
   [catalogue MSG](../03-api/00-danh-muc-ma-thong-bao.md), kể cả khi Report 3 ghi khác.

Theo [development workflow](../DEVELOPMENT_WORKFLOW.md#21-changing-a-requirement-during-implementation),
BE/FE được điều chỉnh yêu cầu trong phạm vi UC và ghi vào Jira; BA chốt UC/diagram/BR sau tích hợp.
Không coi tài liệu chậm cập nhật là lý do tự động chặn implementation. Khi nguồn mâu thuẫn hoặc
chưa xác nhận, ghi `SOURCE_CONFLICT` / `NEEDS REVIEW`; class/DTO/interface mới chưa có bằng chứng
phải ghi `PROPOSED / NEEDS APPROVAL`, không trình bày như thiết kế đã chốt.

## 3. Quy trình tạo và sửa DCD

Luồng mặc định: **UC + BR → Sequence → Class → triển khai → đối chiếu khi review**. Giải quyết
mâu thuẫn giữa các tài liệu trong bước thiết kế. Duy trì một định nghĩa canonical cho mỗi logical type
trong feature, gộp operation từ tất cả UC. Domain diagram chỉ mô tả entity/value object; DCD theo
feature có thể gồm Boundary, Controller, Service, Repository và các type liên quan.

| Bước | Việc cần làm | Bằng chứng cần giữ |
|---|---|---|
| P0 · Phạm vi | Chốt feature, UC, phiên bản SRS, source diagram, sequence thiếu/chưa duyệt | Danh sách source và giới hạn review |
| P1 · Yêu cầu | Đọc actor, pre/postcondition, main/alternative/exception flow, BR và side effect | UC → hành vi/BR; audit, email, notification, kết thúc phiên nếu có |
| P2 · Lifeline | Chuẩn hóa alias thành type, phân loại và gộp instance trùng type | Lifeline → class/interface hoặc lý do loại |
| P3 · Operation | Ánh xạ lời gọi có ý nghĩa vào đúng class nhận message | Sequence/message → receiver → operation; chữ ký chưa biết phải ghi rõ |
| P4 · Cấu trúc | Bổ sung field/type/quan hệ từ domain, BR và kiến trúc đã chốt | Catalogue type và nguồn cho từng bổ sung |
| P5 · Vẽ | Sửa cục bộ, giữ ID, nội dung không liên quan và bố cục thủ công | Source editable và PNG đồng bộ |
| P6 · Đối chiếu | Chạy Gates A–F, ghi mâu thuẫn và kết luận có giới hạn | Traceability, discrepancy log, trạng thái review |

### Ánh xạ lifeline và message

- `:UserService` là ký hiệu instance ở sequence; tên class là `UserService`, bỏ dấu `:`.
  Hai instance `a:User`, `b:User` vẫn chỉ cho một type `User`.
- Actor là vai trò bên ngoài; Database là lifeline hạ tầng. Không tự tạo class `Admin`, `Database`
  hay kế thừa `Admin extends User`. Google là external system; gateway/interface chỉ thêm khi có
  căn cứ kiến trúc. DTO/enum/entity có thể cần trong DCD dù không là lifeline.
- Với `Controller -> Service: createUser(...)`, operation thuộc **Service**. Không sao chép cùng
  một method vào mọi tầng. Thông điệp ngôn ngữ tự nhiên chỉ chứng minh trách nhiệm, chưa chứng minh
  tên method, kiểu tham số hay kiểu trả về.
- Return, SQL I/O, activation, `alt`/`loop` và note không tự sinh operation. Self-call chỉ thành
  private operation khi cần thể hiện trách nhiệm nội bộ; thao tác UI có thể được ghi là UI event.
- Không suy ra `bool`/`void`, DTO, interface, field, FK, enum hay business rule từ tên action.
  Được ẩn getter/setter và chi tiết framework; không ẩn operation nghiệp vụ cần để hiểu sequence.

### Tên, chữ ký và trình bày

- Type dùng `PascalCase`; field/operation dùng `camelCase`. Chữ ký:
  `+ getUser(userId: UUID): User?`. `+` public, `-` private, `#` protected, `~` package.
  Ghi một attribute mỗi dòng, ví dụ `- folderId: UUID [0..1]`. Enum ghi từng literal đã có nguồn.
  Dùng `«interface»` cho port. Viết ràng buộc giữa các thuộc tính trong dấu ngoặc nhọn ở lớp sở hữu.
- Stereotype dùng `<<boundary>>`, `<<control>>`, `<<service>>`, `<<repository>>`, `<<entity>>`,
  `<<interface>>`, `<<enumeration>>`; đây là legend của dự án, không thay thế ngữ nghĩa UML.
- Căn giữa stereotype/tên, căn trái member; tách rõ name/attribute/operation compartment. Chiều
  ngang vừa dòng dài nhất với lề nhỏ; không cắt chữ, chồng class/label hay để cạnh xuyên class.
- Giữ style hiện có; FE-05/06 là mẫu bố cục và typography, **không phải bảo chứng đúng toàn bộ
  member/ngữ nghĩa**. Đường nối rõ đầu cuối, layer có khoảng cách; không thêm màu hoặc package dư.
- Dùng tên vai trò của lifeline trong sequence cho Controller, màn hình và Service. Ví dụ,
  `:Meeting Controller` tương ứng `MeetingController`. Giữ `AuditLogEndpoints` theo lifeline UC-12.
  Khi một Controller xuất hiện trong nhiều hình, mỗi hình có thể trình bày nhóm thao tác thuộc
  luồng của hình đó. Các interface đã chốt mô tả hợp đồng dùng chung giữa các lớp.
- Có thể lược hậu tố `Async` và kiểu bao `Task` khi viết thao tác thiết kế. Repository xác thực và
  quản trị là các abstraction khác phạm vi.

### Ánh xạ vai trò qua các hình

- FE-02 dùng `SessionService` cho kết thúc phiên khi vô hiệu hóa tài khoản và cổng đọc vai trò riêng
  khi gán vai trò hệ thống.
- FE-04 dùng `AgendaItemRepository` và `OnlineMeetingRoom` theo sequence tự kết thúc cuộc họp.
  DCD giữ thao tác hoàn tất nghị sự, đóng phòng, kết thúc hàng đợi phát biểu và xóa phiếu nháp.
- FE-06 thể hiện riêng nhánh `InvitationController → InvitationService → InvitationRepository` theo UC-31.

- FE-07 dùng `DocumentController` cho thao tác tài liệu và xác nhận đã đọc theo UC-37–UC-42.
  `FolderController` và `FolderService` trình bày luồng thư mục UC-41a–d. Hình 7.1b tách hợp đồng
  của `DocumentRepository` và `FolderRepository`. Hình 7.1c giao xác nhận đọc cho
  `DocumentReadService`, gồm kiểm tra quyền họp, tài liệu gắn biểu quyết và người đọc đủ điều kiện.
- FE-08 dùng `MeetingRoomController` cho cả thao tác phòng họp và đăng ký phát biểu theo UC-50.
  `MeetingRoomService` điều phối đăng ký phát biểu và giao quản lý hàng đợi cho `SpeakingService`.
- FE-10 tách `VoiceIdController` cho UC-56a–f và `VoiceCollectionController` cho UC-57a–d.
  Voice ID và thu hộ tiếp tục dùng chung cổng `IVoiceIdRepository`. Hình 10.1c dùng
  `TranscriptReader` cho lời thoại đã lọc và `AIClient` cho yêu cầu gửi đến `AIServer`.

- FE-13 giữ `NotificationRepository` cho trạng thái đọc. Worker nhắc lịch và giao email thể hiện
  phần xử lý nền của thiết kế thông báo.
- FE-14 giữ cổng tổng hợp cuộc họp và cổng truy vấn dòng báo cáo. FE-15 dùng vai trò
  `MeetingRepository` khi lưu cuộc họp nháp theo UC-81b.

## 4. Quan hệ UML

| Quan hệ | Ký hiệu và hướng | Điều kiện sử dụng |
|---|---|---|
| Association | Nét liền; navigability nếu cần | Tham chiếu/cấu trúc giữa instance |
| Dependency | Nét đứt, đầu mũi tên mở; client → supplier | Sự phụ thuộc đáng thể hiện; không vẽ mọi call tạm thời |
| Generalization | Nét liền, tam giác rỗng trỏ về parent | Quan hệ subtype thực sự |
| Interface Realization | Nét đứt, tam giác rỗng trỏ về interface | Implementation của interface đã có căn cứ |
| Aggregation | Nét liền, hình thoi rỗng ở whole | Whole–part chia sẻ có căn cứ; chưa rõ thì dùng association |
| Composition | Nét liền, hình thoi đặc ở owner | Sở hữu part với ràng buộc lifetime; không dùng cho “gọi service” |

Multiplicity (`1`, `0..1`, `0..*`, `1..*`, `m..n`) đặt **gần đầu association tương ứng**:
số tại đầu đó đếm instance tại đầu đó với một instance ở đầu đối diện. Không đặt multiplicity
trên dependency để diễn tả tần suất gọi. Nhãn `uses`/`manages` không thay thế ký hiệu quan hệ.
Không đưa activation bar, return message hay khung điều khiển sequence vào DCD.

Nguồn chuẩn notation: [OMG UML 2.5.1](https://www.omg.org/spec/UML/2.5.1/).
Hướng dẫn thiết kế bổ trợ: [Larman §16.21](https://www.informit.com/articles/article.aspx?p=1398623&seqNum=22),
[Operations and Methods §16.6](https://www.informit.com/articles/article.aspx?p=1398623&seqNum=7) và
[Fowler: Dependency and Association](https://martinfowler.com/bliki/DependencyAndAssociation.html).
Quy trình, traceability và style ở đây là quy ước TrustCabinet, không phải tất cả đều do OMG bắt buộc.

## 5. Kiểm tra trước khi bàn giao

| Gate | Điều kiện |
|---|---|
| A · Yêu cầu | Đúng UC/phiên bản; có sequence hoặc `MISSING_SEQUENCE`; đủ hành vi và side effect; không bịa yêu cầu |
| B · Traceability | Mọi lifeline nội bộ có mapping hoặc lý do loại; call quan trọng có receiver operation; không copy return/SQL thành method; type canonical thống nhất |
| C · Domain/type | Field, enum, ID, nullability, tham số/return và quyền khớp nguồn; proposed type và nguồn mâu thuẫn được ghi rõ |
| D · UML | Đúng kiểu/hướng arrow, ownership, stereotype; multiplicity có căn cứ và đặt đúng đầu; không nhầm actor role với class inheritance |
| E · Source/ảnh | XML hợp lệ, ID duy nhất, reference tồn tại; render và xem ảnh; không cắt/chồng chữ; PNG mở được và khớp tab nguồn tương ứng |
| F · Đối chiếu cuối | Class ↔ Sequence ↔ UC/BR ↔ ERD; code nếu as-built; log nguồn mâu thuẫn và giới hạn kiểm tra |

Kết quả chỉ là `PASS` khi đủ bằng chứng cho tất cả gate; `NEEDS REVIEW` khi nguồn/chữ ký/phê duyệt
chưa đủ; `FAIL` khi xác định sai hành vi hoặc notation. Báo cáo phải có feature/UC, phiên bản SRS,
sequence đã đọc, mapping lớp/operation và lý do loại, quan hệ đã kiểm tra, discrepancy, file thay đổi
và kết luận. Không ghi “fully verified” khi chưa đọc đủ source.

Khi sửa `.drawio`, dùng [drawio-skill](../../.agents/skills/drawio-skill/SKILL.md) và
[DRAWIO_EDITING_RULES.md](../../DRAWIO_EDITING_RULES.md). Chạy validator của skill và `git diff --check`;
xuất và xem PNG từ đúng tab. Tệp `.drawio` là nguồn chỉnh sửa. PNG trong repo và Report 4 là ảnh
raster dùng để xem hoặc in, xuất không nhúng model. Nhúng XML chỉ khi có yêu cầu bàn giao PNG
chỉnh sửa được và kiểm tra mở lại model bằng draw.io trước khi bàn giao.

`scripts/export_class_diagram_png.sh` chạy bằng bash, cần draw.io desktop CLI và Python 3 có Pillow:
mặc định script tìm `draw.io` tại `/c/Program Files/draw.io/draw.io.exe` (đường dẫn trên Windows khi
chạy Git Bash), đặt biến `DRAWIO` nếu CLI nằm chỗ khác; script gọi `python` cho bước đọc kích thước ảnh.
Ảnh xuất bằng `--disable-gpu --disable-software-rasterizer`, scale tự hạ để không bị draw.io thu nhỏ
khi nội dung rộng quá ~2900 px.

Sắp xếp lại toàn bộ một sơ đồ (28/11/2026, theo yêu cầu dàn lại cho dễ đọc):
`python scripts/normalize_class_diagrams.py --relayout <file.drawio>` bỏ bố cục tay, xếp class thành từng dải
theo stereotype từ trên xuống (boundary → control → service/policy/utility/interface → repository → entity →
enumeration/dto/value object), thứ tự trong dải chọn để ít cắt nhau, mỗi class canh dưới class nó nối tới; thử
nhiều bề rộng và thứ tự bắt đầu, route thật từng phương án, giữ phương án ít giao cắt nhất. Hai class đối diện có
phần chồng nhau thì đường nối đi thẳng. Không đổi class, member hay quan hệ. Mất khoảng 5–10 phút cho cả 15 sơ đồ;
sau đó xuất PNG và `python scripts/fill_report4_diagrams.py --write --refresh FE-01,…` để thay ảnh trong Report 4.

## 6. Đồng bộ theo Report 3 ngày 18/10/2026

Cập nhật 19/10/2026 theo UC/BR/MSG mới (trao đổi PO 16/10/2026, góp ý hội đồng lần 1). Chỉ sửa cục bộ member, thêm
class và cạnh cần thiết; giữ ID, bố cục và quan hệ cũ.

- **FE-04:** thêm `cancelMeeting` ở boundary/controller/service (UC-75), `saveCancellation` ở `MeetingRepository`,
  `notifyMeetingCancelled`, `queueCancellationEmails`; enum `MeetingStatus` thêm `Cancelled`. Lý do, người huỷ và thời
  điểm nằm ở `MeetingStatusHistory` (BR-298), nên `Meeting` không thêm field.
- **FE-05:** `AgendaItem` bỏ `plannedDurationMinutes`, `elapsedDuration`; thêm `conclusion`, `conclusionSavedById`,
  `conclusionSavedAt` (BR-309 → BR-311). Thêm `recordAgendaItemConclusion` (UC-77), `saveConclusion`,
  `verifyPresenter` (BR-306), class `MinutesRepository` (kiểm tra đã sinh nháp biên bản, BR-310) và `NotificationService`
  (báo Presenter, BR-307). Field Presenter cho Guest vẫn là `presenterId? / presenterName?` như Entity 9 — **NEEDS REVIEW**
  khi Report 3 §I.3.2 cập nhật entity.
- **FE-06:** thêm `handOverChair` (UC-73) ở boundary/controller/service/repository, `notifyChairHandedOver`,
  `removeAndClearPresenter` (UC-28c, BR-308).
- **Kiểm tra:** validator 0 lỗi cho cả ba source; đã render và xem ảnh. PNG FE-04/05/06 xuất bằng draw.io 31.7.0, nhúng
  model ở chunk `zTXt` keyword `mxGraphModel` (khác dạng `tEXt`/`mxfile` ghi ở §5). Đã giải mã chunk và đối chiếu
  nội dung với source; **chưa** mở lại PNG bằng draw.io để kiểm tra roundtrip.

## 6b. FE-07 — tài liệu cuộc họp · 22/10/2026

Vẽ mới từ UC-32a, UC-32c, UC-35 (bản sửa 22/10/2026) và ba sequence cùng tên trong
[document-management](../06-sequencediagram/document-management/README.md). Entity theo Report 3 §I.3.2 (Entity 19,
20, 20a, 21) — tức mô hình **đích**, chưa phải code: lúc đó code còn là `Document.MeetingId` + `DocumentVersion` (đã bỏ theo ADR-0018), migration làm
khi triển khai SCRUM-58/SCRUM-21. `MeetingAccessPolicy` dùng chung với FE-05; `FileStorage` là trách nhiệm đọc object
trong kho đối tượng, chưa có class tương ứng (**PROPOSED**). `MeetingDocumentGroups`, `FileContent` là DTO trả về,
không vẽ thành class. `AuditLogRepository` phục vụ BR-318. Validator 0 lỗi; đã render và xem ảnh. PNG xuất bằng draw.io
desktop, nhúng model ở chunk `zTXt`; chưa mở lại PNG bằng draw.io để kiểm tra roundtrip.

## 6c. FE-07 — đối chiếu as-built · 27/10/2026

Đợt BA Final Review của SCRUM-107 (UC-33a) và SCRUM-21 (UC-32a, UC-32c): đọc code đã merge rồi sửa **cục bộ** source
FE-07 cho khớp, giữ nguyên ID, bố cục và các quan hệ khác. Ảnh `feature-07-document-management-class-diagram.drawio.png`
đã xuất lại từ đúng source này (draw.io desktop, `--scale 2`, 4365×3279, không nhúng diagram) và đã xem lại ảnh.

- `MeetingDocumentsTab`: `switchGrouping(byItem | byVote | general)` (nhóm Biểu quyết có từ PR #224, 02/11/2026);
  `uploadDocuments(meetingId, files[])` — từ PR #224 server tự đếm trang PDF, không còn `pageCounts`
  ([ADR-0044](../05-decisions/0044-server-kiem-cau-truc-va-dem-trang-pdf.md)).
- `MeetingDocumentController` / `MeetingDocumentService`: bỏ `fromRoom` (máy chủ trả `currentAgendaItemId`, trình duyệt tự
  đưa mục đang bàn lên đầu); `uploadDocuments(..., files, actor)`; `groupDocuments(documents, agenda)` — bỏ
  tham số `votes`.
- Thêm lớp `<<utility>> DocumentFileRules` (`validateFiles`, `detectContentType`, `uploadFolderName`, giới hạn 10 tệp /
  100 MB mỗi lần, 10 MB mỗi tệp — BR-319, BR-187; họp 19/11/2026, trước là 200 MB / 50 MB), vẽ cạnh phụ thuộc từ controller và service. Đây là lớp thật trong
  `TrustCabinet.Domain/Documents`, không phải lớp đề xuất.
- `MeetingDocumentRepository`: `addStoredFiles`, `findUploadFolder`, `addFolder`, `addUpload` thay cho `addUploads(...)`,
  đúng thứ tự "ghi dòng tệp lưu trữ → đẩy byte → transaction khoá cuộc họp" của ADR-0024 §4.
- Xoá lớp `FolderRepository` (code dùng chung `MeetingDocumentRepository` cho thư mục) và hai cạnh nối tới nó.

## 6d. FE-07 — kho cá nhân và gắn/gỡ tài liệu · 27/10/2026

Bước 5 của note bàn giao FE-07 (SCRUM-92): sửa cục bộ source, giữ ID và các quan hệ cũ. Lúc vẽ **chưa có code**;
đã chuyển as-built ở §6e (28/10/2026).
Theo yêu cầu BA (27/10/2026) diagram **không gắn nhãn PROPOSED**, khác quy ước ở §2.
Tên và chữ ký lúc đó lấy từ message controller → service của 13 sequence UC-33a–d, UC-34, UC-36, UC-71a/b/c, UC-72a/b/c/d.

- Class mới (làn đáy, luồng đi lên cho gần entity `Folder`/`Document`): `PersonalLibraryScreen`, `FolderController`,
  `FolderService`, `DocumentController`, `DocumentService`, `FolderRepository`, `DocumentRepository`.
- Class cũ thêm hàm: `MeetingDocumentsTab`, `MeetingDocumentController`, `MeetingDocumentService` thêm
  `addLibraryDocuments`, `removeDocument`, `attachDocuments`, `detachDocument` (UC-33a luồng chính, 33b, 33c, 33d);
  `MeetingDocumentRepository` thêm `findAgendaItem`, `findAgendaLinks`, `findAgendaLink`, `addLibraryDocuments`,
  `addAgendaLinks`, `addUploadsToAgendaItem`, `removeAgendaLink`, `markRemoved`. Không vẽ class agenda (phương án (b)).
- Tên: sequence gọi repository kho là `Document Repository` (UC-34/36/71) và `Library Document Repository` (UC-33a/b); diagram
  dùng một tên `DocumentRepository`. `DocumentController`/`DocumentService` là phía kho cá nhân, phân biệt với
  `MeetingDocumentController`/`MeetingDocumentService` là phía tài liệu cuộc họp (sequence UC-33 dùng lifeline
  `:Meeting Document Controller`, bí danh `DocumentController` trong source). Sequence ghi `addLibraryDocuments`; note ghi `addFromLibrary` — diagram theo sequence.
- Quan hệ `Folder` tự tham chiếu, `Folder`–`Document`, `Document`–`MeetingDocument`, `Document`–`StoredFile` đã có từ trước; không thêm.
- Chưa vẽ: phụ thuộc `MeetingDocumentService` → `DocumentRepository` (đọc kho khi chọn từ kho) và `DocumentService` →
  `FileStorage`/`DocumentFileRules` (UC-36), vì mọi đường nối đều xuyên qua các lớp khác; hàm tương ứng vẫn có đủ trên các class.
  `existsInMeeting` trong note không cần: service kiểm bằng `findCurrentByMeeting`.
- PNG xuất bằng draw.io desktop, `--scale 2`, không nhúng diagram (4904×6679); đã xem lại ảnh. Nối `StoredFileRepository` →
  `StoredFile` được đẩy xuống đáy để không cắt làn mới.

## 6e. FE-07 — as-built kho / gắn-gỡ · 28/10/2026 (BA Final Review)

Sửa cục bộ source đã vẽ ở §6d cho khớp code đã merge (SCRUM-110/111/112/113): giữ ID và bố cục.

- `MeetingDocumentController` / `MeetingDocumentService`: tách gắn mục nghị sự thành ba operation
  `attachMeetingDocuments` / `attachLibraryDocuments` / `attachUploadedDocuments` (ba endpoint
  `…/agenda/{id}/documents`, `…/from-library`, `…/upload`).
- `PersonalLibraryScreen` / `DocumentController` / `DocumentService`: thêm mở nội dung tệp kho
  (`openDocument` / `getDocumentContent`) — `GET /api/documents/{id}/content`.
- Đổi tên / di chuyển vẫn là operation `rename*` / `move*` (HTTP as-built: `PUT …/name`,
  `PUT …/folder` hoặc `PUT …/parent`; cây thư mục nằm trong `GET /api/documents`, không có
  `GET /api/folders`).
- Stereotype `<<control>> DocumentController` / `FolderController` giữ theo sequence; code thực tế
  là `MapPersonalLibraryEndpoints` + `PersonalLibraryService` (một service gộp thư mục và tài liệu).
- PNG xuất lại scale 1.2, `--disable-gpu --disable-software-rasterizer`.

## 6f. FE-11 — biểu quyết · 25/10/2026

Vẽ mới từ 9 sequence trong [voting-management](../06-sequencediagram/voting-management/README.md) (UC-52a, UC-52b, UC-53,
UC-54, UC-55, UC-56, UC-57, UC-76a, UC-76b), UC/BR/MSG đã chốt 25/10/2026 và schema voting trong [ERD](../02-design/02-erd.md)
cùng `Domain/Entities/Vot*.cs`, `Vote*.cs`. Đây là **thiết kế**, chưa có endpoint. 30 class: 4 lớp Boundary/Control/Service/Policy,
8 repository/interface, 12 entity, 3 enumeration của domain và 3 type đề xuất. Nét đứt ở viền class = `PROPOSED / NEEDS APPROVAL`
(không có trong schema, ERD hay sequence): `VoteInput`, `VoteDocumentSource`, `VoteDraftOperation`, `PersonalDocumentRepository`,
`FileStorage`, `DocumentReadConfirmationRepository` và entity `DocumentReadConfirmation` (UC-74 chưa có bảng). Tái dùng từ FE-05/06/07:
`MeetingAccessPolicy`, `MeetingParticipantRepository`, `MeetingDocumentRepository`, `MeetingDocument`, `Document`,
`MeetingGuestInvitation`, `User`, `Meeting`, `MeetingRole`. Phiếu có `VoterId`/`GuestInvitationId` (đúng một, hoặc cả hai null ở
`VoteChoice` kín) nên Guest không bao giờ là `User` ([ADR-0016](../05-decisions/0016-khach-tham-gia-nhu-thanh-vien.md)).

| Sequence (message tới receiver) | Class → operation |
|---|---|
| UC-52a `listMeetingVotes` | `VoteService.listMeetingVotes`; `VoteRepository.findVisibleByMeeting` (lọc Draft, BR-253); `MeetingAccessPolicy.canViewMeeting` |
| UC-52b `getVoteStatus` | `VoteService.getVoteStatus`; `VoteRepository.findWithMeeting` / `findWithDetail`; `VoteReceiptRepository.countByVote`; `VoteChoiceRepository.countByOption` / `findWithVoters` |
| UC-53 `manageVoteDraft` | `VoteService.manageVoteDraft`, `validateVoteInfo`; `VoteRepository.findWithMeetingAndOpenVote`, `addDraft`, `updateDraft`, `deleteDraft`; mở từ form → UC-54 |
| UC-54 `openVote` | `VoteService.openVote`; `MeetingParticipantRepository.verifyChairAssignment`, `findEligibleHolders`; `VoteRepository.saveOpened` (chốt người đủ điều kiện, `eligibleCount`, tài liệu) |
| UC-55 `castVote` | `VoteService.castVote`, `validateOption`; `VoteRepository.findForBallot`; `VoteReceiptRepository.findByVoter` / `add`; `VoteChoiceRepository.add`; `DocumentReadConfirmationRepository.findByVoterAndVoteDocuments`; `ref` UC-74 không vẽ (thuộc FE-07) |
| UC-56 `closeVote` | `VoteService.closeVote`; `VoteChoiceRepository.countByOption`; `VoteRepository.saveClosed` |
| UC-57 `recordVoteConclusion` | `VoteService.recordVoteConclusion`; `VoteRepository.saveConclusion` |
| UC-76a `attachVoteDocuments` | `VoteService.attachVoteDocuments`, `validateUploadedFiles`; `MeetingDocumentRepository.findAvailableForVote`, `addUploads`; `PersonalDocumentRepository.findOwnedAvailable`; `FileStorage.write`; `VoteRepository.attachDocuments` |
| UC-76b `detachVoteDocument` | `VoteService.detachVoteDocument`; `VoteRepository.detachDocument` |

`VoteController` và `MeetingManagementPage` lặp lại tên operation của service; sequence chỉ có message tự nhiên ở hai tầng này
nên tên/tham số là **PROPOSED**. Return, SQL I/O, activation và `alt` không sinh operation.

**Chỗ lệch và việc chờ quyết định**

- **UC-56 và schema:** UC nói ghi trạng thái Closed cùng kết quả kiểm phiếu, nhưng schema không có cột/bảng lưu tally. Diagram vẽ
  `saveClosed(voteId)` (trạng thái, `closedAt`) và tally tính từ `VoteChoice`. **NEEDS REVIEW:** BA/PO chốt tally là dữ liệu tính hay lưu.
- **Loại `VoteDocumentSource`, `VoteInput`, `VoteDraftOperation`** suy từ tham số `source`, `voteInfo`, `operation` của sequence; tên và
  literal chưa có nguồn.
- **UC-74** (`DocumentViewer`, `DocumentReadService`) chưa có class diagram ở FE-07; chỉ vẽ phần UC-55 gọi, tức repository đọc xác nhận. Bảng `DocumentReadConfirmation` đã ghi ERD đích (28/10/2026); code thuộc SCRUM-96.
- **`PersonalDocumentRepository`:** trên diagram là tên sequence UC-76; as-built FE-07 dùng `DocumentRepository` / `PersonalLibraryService` — BE map sang đó, không tạo repository thứ hai.
- **`MeetingRole`:** FE-06 vẽ 3 giá trị, schema và diagram này có thêm `Guest`; FE-06 cần cập nhật khi chạm vào.
- `MeetingAccessPolicy` ở sequence truy vấn Database trực tiếp; class không có repository phía sau (như FE-05/07).
  `MeetingParticipant` không vẽ, `MeetingParticipantRepository` chỉ nhận message.
- `VotingSession.title`, `description`, `createdById` có trong entity C# nhưng UC chỉ nói "content": giữ theo code.
- **Hình học:** validator báo 3 cạnh giao nhau ở cụm `User`/`MeetingGuestInvitation` (mỗi trong 3 entity phiếu nối tới cả hai, hai tầng nên
  không tránh được). Không có chồng chữ hay cạnh xuyên class. PNG xuất bằng draw.io 29.6.1, chunk `zTXt` đã viết lại zlib + CRC đúng, `IEND`
  đủ, XML nhúng khớp source; CLI hiện tại không mở lại được PNG (kể cả FE-06 cũ) nên **chưa kiểm roundtrip bằng draw.io**.


## 6g. FE-09 và FE-10 — ghi âm, gỡ băng và Voice ID · 30/10/2026

Dựng 2 class diagram của FE-09 và FE-10, đối chiếu với code `main` (9442794) ngày 30/10/2026, và 24 sequence của
[meeting-recording](../06-sequencediagram/meeting-recording/README.md),
[transcription-voice-id](../06-sequencediagram/transcription-voice-id/README.md) và
[`UC45a_RecordSpeechWhileMicrophoneOn`](../06-sequencediagram/online-meeting-room/UC45a_RecordSpeechWhileMicrophoneOn.txt):
`feature-09-meeting-recording-class-diagram.drawio` (+ `.drawio.png`) và
`feature-10-transcription-voice-id-class-diagram.drawio` (+ `.drawio.png`). Kế hoạch:
[plan 19 §8](../notes/ban-giao-ba-final-review/19-plan-fe-09-fe-10-ghi-am-go-bang-voice-id.md).

Nguồn chữ ký: `Domain/Recordings/{RecordingContracts,SpeechClipContracts}.cs`, `Domain/Transcription/TranscriptionContracts.cs`,
`Domain/VoiceId/VoiceIdContracts.cs`, `Domain/Entities/{Recording,SpeechClip,Transcript,TranscriptSegment,TranscriptSpeaker,VoiceConsent,VoiceSample}.cs`,
`Domain/Enums/RecordingEnums.cs` và cấu hình EF trong `Infrastructure/Configurations/`. Tên operation là tên interface bỏ `Async` và
`CancellationToken`, viết thường chữ đầu. Lớp `<<boundary>>` liệt kê hàm `frontend/src/api/{recordings,speech,transcripts,voice}.ts`
mà component gọi; lớp `<<control>>` là nhóm route Minimal API (`RecordingEndpoints`, `SpeechClipEndpoints`, `TranscriptEndpoints`,
`VoiceIdEndpoints`) — route không có tên hàm nên tên operation ở tầng này đặt theo service nó gọi. Hai `BackgroundService`
(`RecordingRetentionWorker`, `TranscriptionWorker`) vẽ là `<<control>>` vì chúng khởi phát UC-44b AF-2, UC-44e AF-1 và sơ đồ hệ thống UC-45c.

Quan hệ theo cấu hình EF: `Meeting 1 — 0..* Recording`; `Recording 1 ◆— 0..1 Transcript` (cascade, `recording_id` unique);
`Recording 1 ◆— 0..* RecordingTake` (cột JSON); `Transcript 1 ◆— 0..* TranscriptSegment`, `1 ◆— 0..* TranscriptSpeaker`;
`Meeting 1 — 0..* SpeechClip`; `User 1 — 0..* SpeechClip` (speaker); `SpeechClip 1 ◆— 0..* SpeechClipSegment` (cột JSON);
`TranscriptSpeaker 0..* — 0..1 User` hai lần (suggestedUser, assignedUser); `User 1 — 0..* VoiceConsent`;
`VoiceConsent 1 — 0..* VoiceSample`; `User 1 — 0..* VoiceSample`. Các khoá tới `User` khác (`editedBy`, `excludedBy`,
`assignedBy`) chỉ ghi ở thuộc tính, không vẽ cạnh.

### Bảng đối chiếu Sequence → Class → Operation

| Sequence (message tới receiver) | Class → operation |
|---|---|
| UC-39a AF-2 `canCapture`, `add` | `ISpeechClipService.canCapture`, `add`; `IMeetingRepository.findWorkflow`; `SpeechClipRules.accepts`, `RecordingRules.canListen`; `ISpeechEngine.transcribe` (một câu); `IRecordingStorage.save`; `ISpeechClipRepository.add` thêm câu; `ISpeechChangePublisher.publish` |
| UC-43a `list` (câu), `list` (bản ghi) | `ISpeechClipService.list`; `IRecordingService.list`; `IMeetingRepository.findWorkflow`; `IRecordingRepository.list`; `RecordingRules.isSecretary`, `uploadAllowed`, `hasRoom`, `canRecord`, `export` |
| UC-43b `playback` | `IRecordingService.playback` + `IRecordingPlaybackSigner.sign`; `ISpeechClipService.playback` + `ISpeechClipAudioSigner.sign`; tải âm thanh: `findPlayable` / `findAudio` + `IRecordingStorage.openRead` |
| UC-43c `download` | `IRecordingService.download`; `RecordingRules.export`; `IAuditService.record`; `IRecordingPlaybackSigner.sign(download = true)` |
| UC-44a `begin`, `append` | `IRoomTakeService.begin`, `append`; `IRecordingRepository.list`, `findRoomRecording`, `add`, `find(forUpdate)`; `IRecordingStorage.create`, `writeAt`, `truncate`; `IAuditService.record`; `ISpeechChangePublisher.publish` |
| UC-44b `complete` | `IRoomTakeService.complete` (hệ thống: `completeIdle`); `IRecordingStorage.truncate`, `sealWav`, `concat`, `delete`; `IRecordingRepository.findRoomRecording`, `remove`; `ITranscriptRepository.findByRecording`, `add`; `IAuditService.record`; `ISpeechChangePublisher.publish` |
| UC-44c `canUpload`, `add` | `IRecordingService.canUpload`, `add`; `IRecordingStorage.save`, `delete`; `RecordingRules.validate`; `IRecordingRepository.add`; `IAuditService.record` |
| UC-44d `deleteTake` | `IRoomTakeService.deleteTake`; `IRecordingStorage.cut`, `sealWav`, `delete`; `ITranscriptRepository.findByRecording`; `IAuditService.record` |
| UC-44e `erase` | `IRecordingService.erase` (hệ thống: `eraseExpired`); `IRecordingRepository.deleteTranscript`, `saveChanges`; `IRecordingStorage.delete`; `IAuditService.record` |
| UC-80 `delete` | `ISpeechClipService.delete`; `ISpeechClipRepository.find`, `remove` xoá câu; `IRecordingStorage.delete`; `IAuditService.record` |
| UC-45a `get` | `ITranscriptionService.get`; `IRecordingRepository.find`; `ITranscriptRepository.findByRecording`; `SpeakerMatcher.sameAs` (chỉ Thư ký) |
| UC-45b `export` | `ITranscriptionService.export`; `ISpeechClipService.export`; `RecordingRules.export`; `IAuditService.record` |
| UC-45c `retry` | `ITranscriptionService.retry`; `ITranscriptRepository.findByRecording`, `add`, `saveChanges`; `IAuditService.record` (chạy lại bản đã xong) |
| UC-45c hệ thống `processNext` | `TranscriptionWorker.execute`; `ITranscriptionService.processNext` (`requeueInterrupted` khi khởi động); `ITranscriptRepository.claimNext`, `findForProcessing`, `reload`, `deleteSegments`, `addSegments`, `deleteSpeakers`, `addSpeakers`; `IRecordingStorage.openRead`; `ISpeechEngine.transcribe` (diarize); `IVoiceIdRepository.listMatchableSamples`; `IVoiceprintProtector.unprotect`; `SpeakerMatcher.suggest`; `ISpeechChangePublisher.publish` |
| UC-46a `editSegment`, `edit` | `ITranscriptionService.editSegment` + `ITranscriptRepository.findSegment`; `ISpeechClipService.edit`; `IAuditService.record` |
| UC-46b `assignSpeaker` | `ITranscriptionService.assignSpeaker`; `IMeetingRepository.findWorkflow` (thành phần); `ITranscriptRepository.findByRecording`, `saveChanges`; `IAuditService.record` |
| UC-46c `setExclusion` | `ISpeechClipService.setExclusion`; `SpeechClipRules.runsRecord`; `IAuditService.record` |
| UC-46d `delete` | `ISpeechClipService.delete`; `IRecordingStorage.delete`; `IAuditService.record` |
| UC-81a `get` | `IVoiceIdService.get`; `IVoiceIdRepository.findActiveConsent`, `listSamples` |
| UC-81b `grant` | `IVoiceIdService.grant`; `VoiceIdRules.NoticeVersion`; `IVoiceIdRepository.inTransaction`, `findActiveConsent`, `add(consent)`; `IAuditService.record` |
| UC-81c `addSample` | `IVoiceIdService.addSample`; `IVoiceEmbedder.embed`; `IVoiceprintProtector.protect`, `protectAudio`; `IVoiceIdRepository.add(sample)`; `IAuditService.record` |
| UC-81d `sampleAudio` | `IVoiceIdService.sampleAudio`; `IVoiceIdRepository.listSamples`; `IVoiceprintProtector.unprotectAudio` |
| UC-81e `deleteSample` | `IVoiceIdService.deleteSample`; `IVoiceIdRepository.listSamples`, `remove`; `IAuditService.record` |
| UC-81f `withdraw` | `IVoiceIdService.withdraw`; `IVoiceIdRepository.inTransaction`, `deleteSamples`, `clearSuggestions`; `IAuditService.record` |

Lifeline sequence → class: `:Meeting Repository` → `IMeetingRepository`; `:Speech Clip Repository` → `ISpeechClipRepository`;
`:Playback Link Signer` → `IRecordingPlaybackSigner` / `ISpeechClipAudioSigner`; `:Speech Recognition Service` → `ISpeechEngine`
(gỡ băng) / `IVoiceEmbedder` (giọng mẫu), cùng cài đặt `SpeechWorkerClient`; `:Speaker Matcher` → `SpeakerMatcher`.
Return, activation, `alt` và self-call kiểm quyền không sinh operation; kiểm quyền nằm ở `RecordingRules` / `SpeechClipRules`.

### SOURCE_CONFLICT / NEEDS REVIEW

- **`RecordingSource.CallRoom`, `RecordingStatus.Failed`** còn trong `Domain/Enums/RecordingEnums.cs` nhưng không còn đường nào ghi:
  ADR-0040 bỏ ghi cả cuộc gọi, form tải lên chỉ nhận `Upload`, mic phòng ghi `BrowserCapture`; không code nào đặt `Failed`.
  Diagram vẽ kèm chú thích. **NEEDS REVIEW (BE):** bỏ hai giá trị bằng migration hay giữ cho dữ liệu cũ.
- **`MeetingSummary`** có entity và bảng `meeting_summaries` nhưng không có service, endpoint hay màn hình (UC-47 → UC-51 là Placeholder,
  plan 19 D3): **không vẽ**.
- **Guest được ghi theo micro của chính mình từ SCRUM-129** ([ADR-0051](../05-decisions/0051-khach-ghi-theo-micro-cua-minh.md)):
  `…/speech-clips` nhận token Khách (gửi, đọc, nghe lại, xoá câu của mình, chỉ khi phiên đã xác nhận thông báo ghi âm, `MSG380`);
  `recordings` và `transcript*` vẫn chặn Khách bằng `RequireActiveUser`, nên Khách không đọc được bản ghi hay bản gỡ băng.
  Ghi chú D6 cũ ("Guest không được ghi theo micro") đã hết đúng; diagram FE-09/FE-10 chưa vẽ lại nhánh Khách.
- **Truy cập Khách không có repository** (FE-01, UC-04, vẽ lại 13/11/2026 theo E2E Khách D16): `GuestAccessService` dùng thẳng
  `TrustCabinetDbContext`; diagram vẽ `<<repository>> GuestAccessRepository` thay cho một interface không tồn tại. Sáu thao tác
  của controller/service khớp `IGuestAccessService` (`Open`, `SendCode`, `Verify`, `GetSession`, `SaveProfile`, `SignOut`), tra theo
  `invitationId` + `linkToken`; ba entity `MeetingGuestInvitation`, `GuestVerificationChallenge`, `GuestSession`. Không vẽ các lớp
  kỹ thuật `GuestCredentials`, `GuestSessionAccess`, `GuestInvitationLinkProvider`, `GuestTokenIdentityResolver`. FE-08 (phòng họp
  trực tuyến, SCRUM-59) chưa có class diagram.
- **Câu nói có repository từ CA-14 (SCRUM-179):** `SpeechClipService` (nay ở `TrustCabinet.Application`) đọc ghi qua
  `ISpeechClipRepository`, cài bằng `SpeechClipRepository` ở Infrastructure; diagram vẽ `<<repository>> ISpeechClipRepository`
  (sửa 17/11/2026, §6i). Trước đó service dùng thẳng `TrustCabinetDbContext.SpeechClips`.
- **Không có hồ sơ giọng gộp:** mỗi `VoiceSample` một đặc trưng mã hoá; `SpeakerMatcher.suggest` lấy mẫu giống nhất của từng người.
  Xoá một mẫu (UC-81e) không tính lại gì — bản nháp trước ghi "recalculate composite voiceprint" là sai.
- **Đặc trưng giọng của cuộc họp không lưu:** `SpeechSpeaker.Embedding` chỉ dùng trong `processNext` rồi bỏ; chỉ
  `TranscriptSpeaker.suggestedUserId` và `suggestionScore` được lưu.
- **Người nói của một câu** là giọng của câu (`TranscriptSegment.speakerLabel` → `TranscriptSpeaker`); đổi người nói của một câu
  là chuyển câu sang giọng của người đó. Cột `speakerUserId` chưa từng được ghi đã bỏ (migration `DropTranscriptSegmentSpeakerUser`).
- **Lớp ngoài feature** (`Meeting`, `User`, `IMeetingRepository`, `IAuditService`, phần FE-09 dùng lại trong FE-10) chỉ vẽ phần được dùng,
  ghi "(used part)".
- **Hình học:** `validate.py --score` cả hai file: 0 lỗi, 0 cạnh xuyên class, 0 chồng hình; còn 38 (FE-09) và 34 (FE-10) cảnh báo cạnh giao
  nhau, đều ở bó cạnh service → hạ tầng (mỗi service phụ thuộc 3–5 interface hạ tầng, đi chung hành lang phía trên hàng service).
  PNG xuất bằng draw.io CLI scale 1 với `--disable-gpu --disable-software-rasterizer`, không nhúng XML; đã mở xem, không bị cắt.

## 6h. FE-03 — UC-13 nhật ký kiểm toán as-built · 11/11/2026

BA Final Review SCRUM-16 (PR #311, note 42). Sửa **cục bộ** source
`feature-03-role-management-class-diagram.drawio`, giữ ID lớp khác và toàn bộ quan hệ còn lại:

- `AuditLogController` → `AuditLogEndpoints` (`«control»`, Minimal API — không phải lớp controller), thao tác theo code:
  `getAuditLog(query: AuditLogQuery)` và `parseQuery(queryString)` (`AuditLogQueryParser`).
- `AuditLogQueryService`: `getPage(query): AuditLogPage` (code: `GetPageAsync`) và `nameActors(page)`; bỏ
  `validateCriteria` vì bộ đọc tham số nằm ở endpoints.
- Xoá lớp `AuditLogRepository` cùng hai cạnh `e16`/`e17`; thêm cạnh phụ thuộc `e17` từ `AuditLogQueryService` thẳng tới
  thực thể `AuditLogEntry` — service đọc `AuditLogEntry` qua `TrustCabinetDbContext` của Infrastructure, không có
  repository riêng.
- Không vẽ DTO `AuditLogPage` / `AuditLogItem` / `AuditActor` thành lớp, cùng quy ước với FE-07 (DTO không vẽ thành
  class).
- XML hợp lệ, ID duy nhất, mọi cạnh còn `source`/`target` hợp lệ; PNG xuất lại bằng draw.io desktop `--scale 2` và đã
  mở xem: hai lớp mới không bị cắt chữ, cạnh mới không chồng lên cạnh khác.
- Dòng 176 (FE-07, `AuditLogRepository` phục vụ BR-318) **giữ nguyên** — đó là feature khác, không phải UC-13.

## 6i. Backend bốn project — CA-19 (SCRUM-184) · 17/11/2026

Sau refactor Clean Architecture ([ADR-0064](../05-decisions/0064-backend-bon-project-clean-architecture.md)) tên lớp,
interface và method không đổi (quy chuẩn R2), nên các sơ đồ thiết kế FE-01 → FE-06, FE-11, FE-13 giữ nguyên; DCD theo
feature không ghi project hay namespace và không vẽ `IUnitOfWork`. Đối chiếu ba sơ đồ as-built với
`refactor/clean-architecture` `e2c23dd0`:

- **FE-09:** lớp `clipStore` `<<repository>> TrustCabinetDbContext.SpeechClips` (`DbSet<SpeechClip>, no repository interface`)
  đổi thành `<<repository>> ISpeechClipRepository` với 10 thao tác mà `SpeechClipService` dùng trên các luồng của FE-09:
  `listRows`, `listRowsChangedSince`, `findRowByClientId`, `find`, `findPlayback`, `findAudio`, `listAudioCreatedBefore`,
  `deleteCreatedBefore`, `add`, `remove`. Giữ ID `clipStore` và hai cạnh `e27_clipSvc_clipStore` (service dùng),
  `e31_clipStore_clip` (lưu `SpeechClip`); hộp rộng 390, cao 262 để không đè `RecordingRules` và hành lang cạnh
  `e35_meeting_clip` ở y = 1630. Các thao tác cho Khách (`listGuestRows`, `findGuestClip`…) và bản ghi tổng hợp
  (`listMixable`, `findLastChange`) không vẽ, cùng lý do nhánh Khách chưa vẽ ở §6g. PNG xuất lại scale 1 với
  `--disable-gpu --disable-software-rasterizer`; `validate.py`: 0 lỗi, 10 cảnh báo như bản trước khi sửa.
- **FE-10:** mọi interface trên hình (`IRecordingRepository`, `ITranscriptRepository`, `IVoiceIdRepository`, `ISpeechEngine`,
  `IVoiceEmbedder`, `IVoiceprintProtector`…) vẫn đúng tên trong Application; không sửa. Port mới sau 30/10
  (`IVoiceCollectionService`, `IVoiceIdErasure`, `ICombinedRecordingService`) thuộc tính năng ADR-0060/ADR-0061, không phải
  refactor; để cho lần đối chiếu feature sau.
- **FE-07:** vẫn vẽ tên logic (`DocumentService`, `DocumentRepository`, `FolderRepository`…) như trước refactor; refactor
  không đổi tên nào trong đó, nên không sửa ở CA-19.

## 6j. FE-05, FE-12, FE-16 — theo review PR #419 · 20/11/2026

Sửa **cục bộ** ba source theo review của Hải; giữ ID cell, quan hệ và bố cục thủ công còn lại.

- **FE-05:** bỏ `meetingRepoUsed`/`minutesRepoUsed` — mỗi repository chỉ còn một box `meetingRepo`,
  `minutesRepo`, dùng chung cho cả làn Agenda và làn Ghi chú (UC-82); hai cạnh `uc82_n3`/`uc82_n4`
  được nối lại vào box chung, đi vòng dưới dải repository để không xuyên class.
- **FE-12:** `MeetingMinutes` thêm `revisionNumber: int` và `supersedesId?: UUID` cho luồng đính chính
  UC-83; hộp cao thêm 2 dòng.
- **FE-16:** `CalendarShare` sửa theo `Domain/Entities/CalendarShare.cs`: `ownerId`, `viewerId`,
  `initiatedBy`, `level`, `startDate`, `endDate`, `status`, các trường `pending*`, `decidedAt`,
  `closedAt`, `closedById` (bỏ `requesterId`/`createdAt` không có trong entity). Sơ đồ chỉ vẽ UC-84;
  UC-85a–c (tìm giờ họp) chưa có class diagram nên bảng §1 ghi rõ.
- **Kiểm tra:** validator draw.io 0 lỗi cho cả ba source (FE-05 còn cảnh báo cạnh giao nhau của các
  cạnh dài trong làn Ghi chú, không có cạnh xuyên class); đã render và xem ảnh, không cắt chữ.
- PNG của ba file được xuất lại và nén palette bằng `scripts/compress_png.py`.
- **Merge `main` vào `app` (20/11/2026):** FE-09 lấy bố cục chuẩn hoá của `main`; hộp `clipStore` giữ nội dung
  `ISpeechClipRepository` của §6i nhưng vẽ lại theo kiểu hộp chuẩn hoá, 370×230 tại (2120, 1163), ngay trên `SpeechClip`.

## 6k. FE-10 — giữ phần sửa tay khi chuyển chữ lại · 23/11/2026 (note 59, ADR-0077)

Sửa **cục bộ** source `feature-10-transcription-voice-id-class-diagram.drawio`, giữ ID (`segment`), quan hệ và bố cục còn lại:

- Entity `TranscriptSegment` thêm `speakerAssignedById: Guid?` và `speakerAssignedAt: DateTimeOffset?` — dấu câu Thư ký
  chuyển sang giọng khác, để lần chuyển chữ lại mang câu đó theo (BR-467); hộp rộng 180 → 240, cao 227 → 260.
- Validator draw.io 0 lỗi (10 cảnh báo cạnh giao nhau có sẵn, cùng họ với §6g); PNG xuất lại bằng draw.io desktop CLI
  scale 0.86 và đã mở xem: đủ hai dòng mới, không cắt chữ, không chồng hình.

## 6l. Đối chiếu code sau 28/11/2026 · 09/12/2026 (review PR #619)

Sửa **cục bộ** trên bố cục Huy đã chỉnh tay: giữ ID, quan hệ và vị trí các lớp có sẵn; lớp mới đặt vào
khoảng trống, không dàn lại hình.

- **Tên theo lifeline:** FE-01 `GuestSession` (bỏ chữ thường); FE-02 `UserRepository`, `VoiceIdErasure`
  `+ end(userId, actorId, reason)`, `Role` thêm `- id`, `- name`; FE-05 `AgendaRepository`; FE-06
  `ParticipantController`, `ParticipantService`, `ParticipantRepository`; FE-08 `OnlineMeetingRoomPage`,
  `MeetingRoomController`, `MeetingRoomService`, `LiveKitGateway` (và sửa nhãn bội số `sessionPresence` bị lệch);
  FE-15 `CalendarSharingPage`, `CalendarSharingController`, `CalendarSharingService`.
- **FE-01:** đăng xuất gọi server (`POST /api/auth/logout` thu hồi refresh token) — `AuthController + refresh() /
  signOut()`, `AuthService + refresh(refreshToken)`, `+ signOut(refreshToken)`, cạnh `sign out` từ trang.
- **FE-07:** `DocumentFileRules` nhận PDF, DOCX và XLSX (BR-069); `MeetingDocumentsTab.switchGrouping` về một dòng;
  `MeetingDocumentService` thêm `- stamp downloaded copy`, `- record view / download audit`; trang 7.1a thêm
  `«interface» IDocumentWatermarker + stampAsync(original, contentType, text)` (ADR-0103, lifeline
  `:Document Watermarker` của UC-35b). Giữ `DocumentRepository` cho kho cá nhân vì sáu sequence UC-37–UC-41 dùng
  tên này (code là `IPersonalLibraryRepository`).
- **FE-09:** `«interface» IPlaybackCopies + check(file) / makeNextAsync()` mà `RecordingService` dùng khi phát, và
  `«control» PlaybackCopyWorker` (5 giây một lần) tạo bản nghe — vẽ ở trang 9.1a và ở hình tổng quan (đặt dưới cùng,
  cạnh từ `IRecordingService` đi men lề trái).
- **FE-10:** `SpeakerMatcher.suggest` đủ tham số `secondVoice`, `inherit`; trang 10.1b thêm `VoiceprintProtector`
  và `SpeechRecognitionService` (tên lifeline UC-56c/d, UC-57b/c; code là `IVoiceprintProtector`, `IVoiceEmbedder`),
  phụ thuộc từ `VoiceIdService` và `VoiceCollectionService`; `SummaryService` thêm thao tác riêng ghi audit khi
  duyệt (`summary.reviewed`, UC-61).
- **FE-12:** `AuditService + recordDownload(actor, revision)` (`minutes.downloaded`).
- **FE-15:** tạo nháp từ khung giờ mang vai trò (một Chủ trì, các Thư ký — UC-81b, MSG277).
- **Kiểm tra:** mọi source parse được, ID không trùng, `source/target/parent` đều trỏ tới cell có thật; đã render và
  xem từng trang sửa: không cắt chữ, không chồng lớp, cạnh mới không xuyên lớp.

## 7. Rà soát hiện trạng · 14/10/2026

Đã đọc 7 source DCD, 44 sequence `.txt` theo feature, các README tương ứng, UC/BR/Entity Descriptions
trong snapshot Report 3 local và các điểm implementation được dẫn trong log bên dưới. Snapshot
Report 3 và một số tài liệu yêu cầu đang có thay đổi chưa commit; lần rà soát này không xác nhận
phê duyệt trên Jira và không đóng dấu BA Final Review.

- Cả 7 source XML có ID duy nhất, không có edge reference hỏng; validator báo **0 lỗi, 0 cảnh báo**.
  103 quan hệ được kiểm tra kiểu arrow; không thấy dùng inheritance/realization sai ký hiệu.
- Lifeline nội bộ của cả 44 sequence đều có type tương ứng sau chuẩn hóa alias. Actor/Database
  được loại khỏi mapping class; Google vẫn là external system. Không tìm thấy duplicate class
  trong một feature; field khác nhau giữa các view được ghi ở DCD-02.
- Có 33 call ghi rõ tên operation, 24 call trùng tên operation của receiver. 9 call còn lại thuộc
  FE-05/06 ở DCD-06/07. Các message ngôn ngữ tự nhiên được đối chiếu trách nhiệm, chưa chứng minh
  toàn bộ chữ ký hay tất cả guard nghiệp vụ; bảng dưới ghi operation chính của từng UC.
- Đã render mới và xem cả 7 diagram: chưa thấy cắt chữ, chồng class hoặc cạnh xuyên class.
  Multiplicity ở FE-05/06 cần chỉnh cách ghi theo DCD-09; validator hình học không xác minh được
  ý nghĩa này. Các kiểu dependency/association/composition hiện dùng có hình dạng phù hợp.
- **6/7 PNG cũ không giải mã được**; đã xuất lại FE-01/02/03/04/06/13 từ source không đổi.
  FE-05 hiển thị được nhưng draw.io không đọc được model nhúng, nên sửa riêng metadata và giữ
  nguyên pixel. Cả 7 PNG được chuẩn hóa metadata theo định dạng editable của draw.io.
  Sau sửa: 7/7 ảnh giải mã đầy đủ, XML nhúng khớp source. Đã dùng draw.io mở từng PNG và xuất lại
  XML: ID, member, style, source/target và geometry đều khớp source, chỉ khác cách viết số tương
  đương như `505.0`/`505` và thứ tự attribute/whitespace của XML.

| Feature | Sequence đã đối chiếu | Kết luận thiết kế | Điểm cần xử lý |
|---|---|---|---|
| FE-01 | 4 | NEEDS REVIEW | DCD-02/03/04 |
| FE-02 | 7 | NEEDS REVIEW | DCD-02/05 |
| FE-03 | 6 | NEEDS REVIEW | DCD-08/10 |
| FE-04 | 9 | NEEDS REVIEW | DCD-11 |
| FE-05 | 7 | NEEDS REVIEW | DCD-06/09 |
| FE-06 | 7 | NEEDS REVIEW | DCD-07/09/12 |
| FE-13 | 4 | NEEDS REVIEW | DCD-02/10/13 |

Kết quả Gates A–F: **A NEEDS REVIEW** (số UC/phê duyệt nguồn), **B NEEDS REVIEW** (operation gộp
và chữ ký chưa đủ), **C NEEDS REVIEW** (field/nullability/domain), **D NEEDS REVIEW** (multiplicity
FE-05/06; các kiểu arrow đã kiểm tra phù hợp), **E PASS** (source, render, PNG và native roundtrip),
**F NEEDS REVIEW** (các xung đột dưới đây còn mở). Đây là kết quả review tài liệu, không phải kết
luận implementation đã vi phạm yêu cầu hay yêu cầu BA sửa trước khi BE/FE hoàn thành.

### Discrepancy log

| ID | Bằng chứng và ảnh hưởng | Hướng xử lý / trạng thái |
|---|---|---|
| DCD-01 | PNG FE-01/02/03/04/06/13 lỗi metadata/container, bộ đọc PNG không mở được. FE-05 hiển thị được nhưng không mở lại model bằng draw.io. | **FIXED:** xuất lại 6 ảnh, sửa metadata cả 7 ảnh và kiểm tra PNG → XML bằng draw.io; source DCD không đổi. |
| DCD-02 | `User` ở FE-01 (`user`), FE-02 (`user`), FE-13 (`c7`) có `username`, `status`/`AccountStatus`; FE-04/06 dùng `isActive`. Report 3 §I.3.2 Entity 1 và `Domain/Entities/User.cs` dùng Email, GoogleSubjectId, IsActive; PasswordHash/GoogleSubjectId nullable. Các projection được phép bỏ field, nhưng không được tự thay biểu diễn trạng thái. UC-01 mới dùng email; sequence UC01 và DCD vẫn dùng username. | **SOURCE_CONFLICT:** thống nhất conceptual model và tên đăng nhập giữa UC, sequence, DCD; phân biệt alias với field thật. Chưa sửa ngữ nghĩa nguồn. |
| DCD-03 | FE-01 `authController`/`authService` nhận `googleAccount: string`, `userRepository.findByGoogleAccount`; UC02 sequence cũng dùng tên chung này. Code `AuthenticationService.SignInWithGoogleAsync` xác minh `idToken` qua `googleTokenVerifier.VerifyAsync`, rồi tra subject. Diagram chưa giải thích được bước xác minh/định danh. | **NEEDS REVIEW:** làm rõ token/gateway và subject theo thiết kế được chốt; không kết luận diagram đã chứng minh an toàn chỉ từ tên `googleAccount`. |
| DCD-04 | UC03 sequence và FE-01 `authenticatedPage` chỉ thể hiện xóa JWT ở client. `Web/Endpoints/AuthEndpoints.cs.SignOutAsync` gọi `AuthenticationService.SignOutAsync` để xử lý refresh token phía server. | **DESIGN/CODE DIVERGENCE:** ghi rõ scope sign-out; đồng bộ UC/sequence trước khi bổ sung collaborator vào DCD. |
| DCD-05 | FE-02 có `SessionService.endActiveSessions` và UC06c đã gọi collaborator này: ghi chú cũ “thiếu hoàn toàn TokenService” không còn đúng với source hiện tại. Code `Users/UserService.cs` có các lần `refreshTokens.RevokeAllForUserAsync`. | **NEEDS REVIEW:** phân biệt trách nhiệm kết thúc phiên với tên implementation; rà soát trigger UC06b/06c/08 theo yêu cầu, không đổi tên máy móc. Xem phụ lục token bên dưới. |
| DCD-06 | FE-05 `service` chỉ ghi `create / update / delete agenda item`; UC23a/b/c gọi `createAgendaItem`, `updateAgendaItem`, `deleteAgendaItem` riêng. Repository còn dòng `saveOrder / saveExecutionState`; nhiều chữ ký thiếu type/return. `AgendaItem.elapsedDuration` chưa đánh dấu derived. | **NEEDS REVIEW:** khai báo từng operation theo receiver và chữ ký có căn cứ; elapsed duration là giá trị tính từ thời điểm, không ngầm thành cột persisted. |
| DCD-07 | FE-06 `service`: UC27 gọi `viewMeetingParticipants`, UC28a `addMeetingParticipants`, UC28b `manageMeetingRoleAndPermissions`, UC28c `removeMeetingParticipant`, UC29 `respondToMeetingInvitation`, UC30 `viewInvitationResponses`; DCD dùng alias hoặc câu gộp. Chỉ UC31 `recordMeetingAttendance` trùng tên. | **NEEDS REVIEW:** thống nhất operation canonical với 7 sequence; ghi rõ bulk input, kiểu trả về và atomic-save thay vì suy đoán từ câu gộp. |
| DCD-08 | FE-03 `rolePermissionController`/`rolePermissionService`/`rolePermissionRepository` có `resetRolePermissionsToDefault`, boundary có `confirmResetToDefault`. UC-11 Report 3 không có alternative reset; sequence UC11 cũng không gọi reset. | **UNTRACED OPERATION:** cần nguồn quyết định/UC hỗ trợ hoặc đánh dấu proposed/loại bỏ sau khi chốt; không coi operation đã được duyệt. |
| DCD-09 | FE-05 `a15/a16` và FE-06 `p12/p13` gộp multiplicity vào label giữa cạnh (`1 contains 0..*`, `0..1 linked agenda item`...). Hình thoi composition đặt phía Meeting, nhưng nhãn giữa cạnh không xác định rõ từng association end. | **NEEDS REVIEW:** chuyển số ra đúng đầu association, xác nhận cardinality với data model; không tự đoán số còn thiếu. |
| DCD-10 | Role sequence: UC10 có title UC-08, UC11 title UC-10, UC12a title UC-11, UC12b title UC-12a, UC12c title UC-12b. Notification UC66/67a/67b/68 có title UC-17/18/19/20. File và inventory đã theo số mới. | **SOURCE_CONFLICT:** sửa title trong nguồn sequence và đồng bộ ảnh/tab trong task sequence; lần này không sửa các source đó. |
| DCD-11 | FE-04 `meeting.actualStartTime/actualEndTime: DateTime` là non-null; Report 3 Entity 4 và `Domain/Entities/Meeting.cs` dùng ActualStartedAt/ActualEndedAt nullable. Method dùng AgendaItem nhưng không có định nghĩa type trong view. | **NEEDS REVIEW:** thống nhất alias/nullability; dẫn nguồn cho type được lược khỏi view. Không đưa MeetingSession trở lại. |
| DCD-12 | FE-06 `guest` chưa có Attendance, AttendanceRecordedById/At; `participant` cũng thiếu recorder/time. Report 3 Entity 7/8 và UC31 yêu cầu lưu attendance cho cả internal/Guest kèm Secretary và thời điểm. Entity 7a MeetingParticipantPermission đã có trong snapshot nhưng DCD chưa mô tả type hay nơi lưu grant bổ sung. | **NEEDS REVIEW:** làm rõ projection và persistence responsibility cho attendance/grants. Ma trận PermissionCode chưa chốt nên không tự thiết kế enum/schema mới. |
| DCD-13 | FE-13 `c6` có recipientUserId/kind/actionUrl; Entity 27 Report 3 dùng UserId/MeetingId/TargetType/TargetId/ReadAt; `Domain/Entities/Notification.cs` có Type, Title, Body, TargetId nullable và không có ActionUrl persisted. UC68 sequence còn “linked meeting or task”, trái ranh giới scope. | **SOURCE_CONFLICT:** phân biệt domain field với response/computed URL; loại task tracking khi chỉnh sequence theo nguồn đã chốt. |

### UC → Sequence → Class → Operation

Các đường dẫn là source đã đọc. Cột operation ghi **operation chính hiện có trong DCD**; dấu `≈`
là mapping trách nhiệm từ message tự nhiên/alias, không phải chứng minh trùng chữ ký. `Thiếu`
ghĩa là source sequence có call nhưng DCD chưa khai báo riêng. Các collaborator persistence,
audit/email/session và các mâu thuẫn còn lại được ghi ở log; bảng này không thay thế trace từng
message khi sửa thiết kế. Tất cả feature còn `NEEDS REVIEW` theo bảng kết luận phía trên.

| UC / feature | Sequence | Class → operation chính | Đối chiếu |
|---|---|---|---|
| UC-01 / FE-01 | [UC01_SignIn.txt](../06-sequencediagram/auth/UC01_SignIn.txt) | `AuthenticationService → signIn` | Trùng tên; DCD-02 |
| UC-02 / FE-01 | [UC02_SignInWithGoogle.txt](../06-sequencediagram/auth/UC02_SignInWithGoogle.txt) | `AuthenticationService → signInWithGoogle` | Trùng tên; DCD-03 |
| UC-03 / FE-01 | [UC03_SignOut.txt](../06-sequencediagram/auth/UC03_SignOut.txt) | `AuthenticatedPage → signOut / removeJwtToken` | ≈ UI event; DCD-04 |
| UC-04 / FE-01 | [UC04_AccessMeetingViaGuestInvitation.txt](../06-sequencediagram/auth/UC04_AccessMeetingViaGuestInvitation.txt) | `GuestAccessService → open / sendCode / verify / saveProfile / signOut` | Trùng tên với sequence sau E2E 12/11/2026 |
| UC-05 / FE-02 | [UC05_ViewUserAccount.txt](../06-sequencediagram/user-management/UC05_ViewUserAccount.txt) | `UserService → getUserAccounts / getUser` | ≈ đọc tài khoản; DCD-02 |
| UC-06a / FE-02 | [UC06a_CreateUserAccount.txt](../06-sequencediagram/user-management/UC06a_CreateUserAccount.txt) | `UserService → createUser` | ≈ tạo; audit |
| UC-06b / FE-02 | [UC06b_UpdateUserAccount.txt](../06-sequencediagram/user-management/UC06b_UpdateUserAccount.txt) | `UserService → updateUser` | ≈ sửa; DCD-05 |
| UC-06c / FE-02 | [UC06c_DeactivateReactivateUserAccount.txt](../06-sequencediagram/user-management/UC06c_DeactivateReactivateUserAccount.txt) | `UserService → changeStatus; SessionService → endActiveSessions` | ≈ đổi trạng thái; DCD-02/05 |
| UC-07 / FE-02 | [UC07_ResetUserPassword.txt](../06-sequencediagram/user-management/UC07_ResetUserPassword.txt) | `UserService → requestPasswordReset` | Trùng tên; token store/email/audit có collaborator |
| UC-08 / FE-02 | [UC08_AssignSystemRoleToUser.txt](../06-sequencediagram/user-management/UC08_AssignSystemRoleToUser.txt) | `UserService → assignSystemRole` | Trùng tên; DCD-05 |
| UC-10 / FE-03 | [UC09_ViewRolePermissionMatrix.txt](../06-sequencediagram/role-management/UC09_ViewRolePermissionMatrix.txt) | `RolePermissionService → getRolePermissionMatrix` | ≈ đọc; DCD-10 |
| UC-11 / FE-03 | [UC10_ConfigureRolePermissions.txt](../06-sequencediagram/role-management/UC10_ConfigureRolePermissions.txt) | `RolePermissionService → updateRolePermissions` | ≈ sửa; DCD-08/10 |
| UC-12a / FE-03 | [UC11a_CreateRole.txt](../06-sequencediagram/role-management/UC11a_CreateRole.txt) | `RoleService → createRole` | ≈ tạo; DCD-10 |
| UC-12b / FE-03 | [UC11b_UpdateRole.txt](../06-sequencediagram/role-management/UC11b_UpdateRole.txt) | `RoleService → updateRole` | ≈ sửa; DCD-10 |
| UC-12c / FE-03 | [UC11c_DeleteRole.txt](../06-sequencediagram/role-management/UC11c_DeleteRole.txt) | `RoleService → deleteRole` | ≈ xóa; DCD-10 |
| UC-13 / FE-03 | [UC12_ViewAuditLog.txt](../06-sequencediagram/role-management/UC12_ViewAuditLog.txt) | `AuditLogEndpoints (AuditLogQueryParser) → parseQuery / getAuditLog; AuditLogQueryService → GetPageAsync` | Sửa 11/11/2026: bỏ `AuditLogRepository`, đọc `Database` trực tiếp (BA Final Review SCRUM-16, note 42) |
| UC-14 / FE-04 | [UC13_CreateMeeting.txt](../06-sequencediagram/meeting-management/UC13_CreateMeeting.txt) | `MeetingService → createMeeting` | ≈ tạo |
| UC-15 / FE-04 | [UC14_UpdateMeeting.txt](../06-sequencediagram/meeting-management/UC14_UpdateMeeting.txt) | `MeetingService → updateMeeting / rescheduleMeeting` | ≈ cập nhật lịch |
| UC-16 / FE-04 | [UC15_ViewMeetingDetails.txt](../06-sequencediagram/meeting-management/UC15_ViewMeetingDetails.txt) | `MeetingService → getMeetingDetails` | Trùng tên |
| UC-17 / FE-04 | [UC16_ViewMeetingList.txt](../06-sequencediagram/meeting-management/UC16_ViewMeetingList.txt) | `MeetingService → getMeetingList` | Trùng tên |
| UC-18 / FE-04 | [UC17_SubmitMeetingForApproval.txt](../06-sequencediagram/meeting-management/UC17_SubmitMeetingForApproval.txt) | `MeetingService → prepareMeetingSubmission / submitMeetingForApproval` | Trùng tên |
| UC-19 / FE-04 | [UC18_ReviewMeetingApproval.txt](../06-sequencediagram/meeting-management/UC18_ReviewMeetingApproval.txt) | `MeetingService → reviewMeetingApproval` | Trùng tên |
| UC-20 / FE-04 | [UC19_PublishMeeting.txt](../06-sequencediagram/meeting-management/UC19_PublishMeeting.txt) | `MeetingService → publishMeeting` | Trùng tên; notification/invitation có collaborator |
| UC-21 / FE-04 | [UC20_StartMeeting.txt](../06-sequencediagram/meeting-management/UC20_StartMeeting.txt) | `MeetingService → startMeeting` | Trùng tên |
| UC-22 / FE-04 | [UC21_EndMeeting.txt](../06-sequencediagram/meeting-management/UC21_EndMeeting.txt) | `MeetingService → endMeeting` | Trùng tên; room/repository có collaborator |
| UC-23a / FE-05 | [UC23a_CreateAgendaItem.txt](../06-sequencediagram/agenda-management/UC23a_CreateAgendaItem.txt) | `AgendaService → create / update / delete agenda item` | Thiếu createAgendaItem; DCD-06 |
| UC-23b / FE-05 | [UC23b_UpdateAgendaItem.txt](../06-sequencediagram/agenda-management/UC23b_UpdateAgendaItem.txt) | `AgendaService → create / update / delete agenda item` | Thiếu updateAgendaItem; DCD-06 |
| UC-23c / FE-05 | [UC23c_DeleteAgendaItem.txt](../06-sequencediagram/agenda-management/UC23c_DeleteAgendaItem.txt) | `AgendaService → create / update / delete agenda item` | Thiếu deleteAgendaItem; DCD-06 |
| UC-23d / FE-05 | [UC23d_ReorderAgendaItems.txt](../06-sequencediagram/agenda-management/UC23d_ReorderAgendaItems.txt) | `AgendaService → reorderAgendaItems` | Trùng tên; chữ ký thiếu type |
| UC-24 / FE-05 | [UC24_SetCurrentAgendaItem.txt](../06-sequencediagram/agenda-management/UC24_SetCurrentAgendaItem.txt) | `AgendaService → setCurrentAgendaItem` | Trùng tên; chữ ký thiếu type |
| UC-25 / FE-05 | [UC25_CompleteAgendaItem.txt](../06-sequencediagram/agenda-management/UC25_CompleteAgendaItem.txt) | `AgendaService → completeAgendaItem` | Trùng tên; chữ ký thiếu type |
| UC-26 / FE-05 | [UC26_ViewMeetingAgenda.txt](../06-sequencediagram/agenda-management/UC26_ViewMeetingAgenda.txt) | `AgendaService → getMeetingAgenda; MeetingAccessPolicy → canViewMeeting` | Trùng tên service; ≈ policy; DCD-06 |
| UC-27 / FE-06 | [UC29_ViewMeetingParticipants.txt](../06-sequencediagram/meeting-participant-management/UC29_ViewMeetingParticipants.txt) | `MeetingParticipantService → listParticipants` | ≈ viewMeetingParticipants; DCD-07 |
| UC-28a / FE-06 | [UC30a_AddMeetingParticipant.txt](../06-sequencediagram/meeting-participant-management/UC30a_AddMeetingParticipant.txt) | `MeetingParticipantService → add / manageRoleAndPermissions / remove participant` | Thiếu addMeetingParticipants riêng; DCD-07 |
| UC-28b / FE-06 | [UC30b_AssignChangeMeetingRole.txt](../06-sequencediagram/meeting-participant-management/UC30b_AssignChangeMeetingRole.txt) | `MeetingParticipantService → add / manageRoleAndPermissions / remove participant` | ≈ manageMeetingRoleAndPermissions; DCD-07 |
| UC-28c / FE-06 | [UC30c_RemoveMeetingParticipant.txt](../06-sequencediagram/meeting-participant-management/UC30c_RemoveMeetingParticipant.txt) | `MeetingParticipantService → add / manageRoleAndPermissions / remove participant` | Thiếu removeMeetingParticipant riêng; DCD-07 |
| UC-29 / FE-06 | [UC31_RespondToMeetingInvitation.txt](../06-sequencediagram/meeting-participant-management/UC31_RespondToMeetingInvitation.txt) | `MeetingParticipantService → respondToInvitation` | ≈ respondToMeetingInvitation; DCD-07 |
| UC-30 / FE-06 | [UC32_ViewParticipantResponseStatus.txt](../06-sequencediagram/meeting-participant-management/UC32_ViewParticipantResponseStatus.txt) | `MeetingParticipantService → getResponseStatus` | ≈ viewInvitationResponses; DCD-07 |
| UC-31 / FE-06 | [UC33_RecordAttendance.txt](../06-sequencediagram/meeting-participant-management/UC33_RecordAttendance.txt) | `MeetingParticipantService → recordMeetingAttendance` | Trùng tên; DCD-12 |
| UC-66 / FE-13 | [UC76_ViewNotifications.txt](../06-sequencediagram/notification-management/UC76_ViewNotifications.txt) | `NotificationService → getNotifications / getUnreadCount` | ≈ đọc; DCD-10/13 |
| UC-67a / FE-13 | [UC77a_MarkNotificationAsRead.txt](../06-sequencediagram/notification-management/UC77a_MarkNotificationAsRead.txt) | `NotificationService → markAsRead` | ≈ đánh dấu đã đọc; DCD-10 |
| UC-67b / FE-13 | [UC77b_MarkAllNotificationsAsRead.txt](../06-sequencediagram/notification-management/UC77b_MarkAllNotificationsAsRead.txt) | `NotificationService → markAllAsRead` | ≈ đánh dấu tất cả; DCD-10 |
| UC-68 / FE-13 | [UC78_OpenNotificationTarget.txt](../06-sequencediagram/notification-management/UC78_OpenNotificationTarget.txt) | `NotificationService → openTarget` | ≈ điều hướng; DCD-10/13 |

<a id="phụ-lục--có-dùng-jwt-không-mà-sao-lại-có-session-server"></a>

## 8. Ghi chú tương thích với các tài liệu cũ

Các ghi chú A–F của README trước đây mô tả bản vẽ tháng 9/đầu tháng 10, không còn là checklist lỗi
hiện hành của bản vẽ ngày 13/10. Nội dung hữu ích đã được gộp vào quy ước và log phía trên; lịch sử
tracked README vẫn tra được bằng Git. Hai bản nháp `CLASS-DIAGRAM-CONVENTION.md` và
`README-CLASS-SECTION.md` đã được hợp nhất vào README này.

**Role và capability:** [ADR-0008](../05-decisions/0008-vai-tro-la-du-lieu.md) chốt Role là dữ liệu,
RoleCapability là mapping; không đổi Role trở lại enum theo đoạn review cũ. Capability không phải
bảng quyền cho admin tự tạo. Vấn đề reset quyền được giữ tại DCD-08, không coi là chức năng đã có.

**JWT và “SessionService”:** service trong diagram có thể diễn tả trách nhiệm kết thúc phiên.
Implementation hiện tại dùng access JWT và refresh token store phía server; hủy refresh token và
xóa JWT ở trình duyệt là hai việc khác nhau. Đọc `Domain/Authentication/IRefreshTokenStore.cs`,
`Application/Authentication/AuthenticationService.cs` và `Application/Users/UserService.cs`
trước khi đổi collaborator. Không suy ra có session server truyền thống từ tên class thiết kế.

> **Chuẩn hoá và xuất PNG (19/11/2026):** `python scripts/normalize_class_diagrams.py <file .drawio>` đưa mọi class về khung của FE-01..FE-04 (đường kẻ ngang full-width, ngăn thuộc tính và ngăn phương thức, Helvetica 12, rộng và cao vừa nội dung) rồi đi lại các đường nối trên lưới có coi mỗi class là vật cản, nên không còn đường nào chèn lên class hay chữ. Chạy lại được nhiều lần; `--no-boxes` chỉ đi lại đường nối. Nhãn bội số phải là nhãn con của đường nối (`parent` là id đường nối) mới đi theo khi đường nối đổi hướng. Xuất ảnh bằng `scripts/export_class_diagram_png.sh <file .drawio>`: Draw.io CLI trên máy này vẽ nội dung nhỏ lại còn 0,66 và để trống phần còn lại khi ảnh rộng quá khoảng 2900 px, nên script tự hạ scale cho vừa và báo `SHRUNK` nếu ảnh vẫn hỏng.

> **Cập nhật 12/12/2026:** FE-03 thêm `AuditLogEndpoints.getAiInput` và đường đọc hồ sơ đầu vào của dự thảo AI qua `SummaryService` (SCRUM-36, [ADR-0109](../05-decisions/0109-luu-dau-vao-ai-cua-du-thao.md)). FE-10 trang 1, 10.1b và 10.1c thêm xác nhận hoặc từ chối đồng ý Voice ID thu hộ, `VoiceIdRetentionWorker` và các cột lưu giữ của giọng mẫu (SCRUM-35, [ADR-0110](../05-decisions/0110-voice-id-thu-ho-dung-ngay.md)).

> **Cập nhật 14/12/2026 — ngăn của class:** thuộc tính và hàm nằm ở hai ngăn riêng; class chỉ có hàm thì chỉ có một ngăn, hàm public trước, private sau. Tách `VoiceIdRules` (FE-10 trang 1 và 10.1b) thành ngăn hằng số và ngăn hàm; gộp hai ngăn hàm thành một ở `GuestAccessService` (FE-01), `DocumentFileRules` (FE-07 trang 1 và 7.1a), `DocumentCommentService` (FE-07 trang 1 và 7.1c). Ngắt dòng `VoiceprintProtector` ở 10.1b để không bị cắt chữ. Không thêm, bớt member hay quan hệ. FE-07 còn được dàn lại đường nối và vị trí vài class ở trang 1 và trang 4. Sửa ba lỗi bố cục: chữ bị cắt ở `IRoomTakeService` (9.1a), đường nối đè lên `ISpeechClipRepository` (9.1c), đầu mũi tên vào `IVoteRepository` (11.1a). Mọi class diagram trong Report 4 và Report 7 (Figure 4.8–4.13) đã thay theo file nguồn ở thư mục này.

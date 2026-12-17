# Tài liệu Ôn tập Bảo vệ Đồ án cho BA — FE-07: Kho Tài liệu Cá nhân & Tài liệu Cuộc họp

> **Phạm vi:** Cụm chức năng **FE-07** (`UC-35` → `UC-42`, 18 UC con), Business Flow **BF-05**, 18 Business Rules cốt lõi (`BR-068` → `BR-085`) + 5 BR liên quan (`BR-010`, `BR-055`, `BR-094`, `BR-095`, `BR-157`), 19 Sequence Diagram và 1 Class Diagram.
> **Nguồn đối chiếu:** [05-use-case-specifications.md](../01-requirements/05-use-case-specifications.md) · [06-business-rules.md](../01-requirements/06-business-rules.md) · [04-luong-nghiep-vu-chinh.md](../02-design/04-luong-nghiep-vu-chinh.md) · [cam-nang-nghiep-vu-code-fe01-fe15.md](cam-nang-nghiep-vu-code-fe01-fe15.md) (đồng bộ tới **16/12/2026**).

---

## Mục lục
1. [Bức tranh tổng thể & Luồng nghiệp vụ BF-05 (kèm ảnh sơ đồ gốc)](#1-bức-tranh-tổng-thể--luồng-nghiệp-vụ-bf-05)
2. [Ma trận Quyền × Độ mật × Trạng thái (Bảng tra 10 giây)](#2-ma-trận-quyền--độ-mật--trạng-thái)
3. [18 Business Rules cốt lõi & Lý do thiết kế để trả lời Hội đồng](#3-business-rules-cốt-lõi--lý-do-thiết-kế)
4. [Giải thích chi tiết UC Spec — Từng bước Main Flow, AF & EX (UC-35 → UC-42)](#4-giải-thích-chi-tiết-uc-spec-uc-35--uc-42)
5. [Giải thích chi tiết Sequence Diagram (kèm ảnh sơ đồ thật & luồng rút gọn)](#5-giải-thích-chi-tiết-sequence-diagram)
6. [Giải thích chi tiết Class Diagram FE-07 (kèm ảnh sơ đồ thật & giải mã 4 tầng)](#6-giải-thích-chi-tiết-class-diagram-fe-07)
7. [10 câu hỏi phản biện Hội đồng "xoáy" vào FE-07 & Cách trả lời ăn điểm](#7-10-câu-hỏi-phản-biện-hội-đồng-về-fe-07)

---

## 1. Bức tranh tổng thể & Luồng nghiệp vụ BF-05

### 1.1. Ba trụ cột của FE-07
FE-07 nhìn có vẻ nhiều (18 UC con), nhưng thực chất chỉ xoay quanh **3 mảnh ghép** nối với nhau qua một thực thể trung tâm là **Tệp vật lý (`StoredFile`)**:

```mermaid
flowchart TB
    subgraph L["Trụ cột 1: Kho Tài liệu Cá nhân (Riêng tư)"]
        UC37["UC-37: Xem kho cá nhân<br/>UC-37a: Admin xem kho user bị khoá"]
        UC39["UC-39: Upload vào kho<br/>UC-40a-c: Xoá / Đổi tên / Di chuyển file"]
        UC41["UC-41a-d: Tạo / Đổi tên / Di chuyển / Xoá thư mục<br/>(Tối đa 5 cấp, chỉ xoá rỗng)"]
    end

    SF[("StoredFile<br/>(SeaweedFS + Mã hoá AES-256-GCM)<br/>Không phiên bản, không nhân đôi byte")]

    subgraph M["Trụ cột 2: Tài liệu Cuộc họp (BF-05)"]
        UC36["UC-36a: Thêm từ kho hoặc tải từ máy<br/>UC-36b/d: Gắn / Gỡ Agenda Item<br/>UC-36c: Gỡ khỏi cuộc họp (soft-remove)"]
        UC35["UC-35a: Xem danh sách (theo Agenda / Vote / Chung)<br/>UC-35b: Xem online (Watermark) & Tải bản sao Watermark"]
    end

    subgraph I["Trụ cột 3: Tương tác trên Tài liệu Họp"]
        UC38["UC-38: Góp ý (kèm trang PDF, reply 1 cấp)<br/>Mở đến khi họp Ended"]
        UC42["UC-42: Xác nhận đọc trang cuối tài liệu Vote<br/>Điều kiện để bỏ phiếu ở UC-65"]
    end

    L <-->|"Tham chiếu"| SF
    SF <-->|"Tham chiếu"| M
    UC36 --> UC35
    UC35 -->|"«extend» commentOnDocument"| UC38
    UC35 -->|"Mở tài liệu Vote & cuộn trang cuối"| UC42
```

### 1.2. Sơ đồ Swimlane gốc — BF-05 (*Meeting Document Sharing & Review*)

![BF-05 Meeting Document Sharing and Review](../09-bussinessflow/BF-05_Meeting_Document_Sharing_Review.drawio.png)

### 1.3. Diễn giải từng bước đi trên BF-05 (khớp hệ thống đến 16/12/2026)

1. **Bước 1 — Chair / Secretary thêm tài liệu (`UC-36a`)**:
   - Chọn **Personal Library** (từ Kho cá nhân) → hệ thống chỉ tạo tham chiếu vào cuộc họp, không copy thêm file vật lý.
   - Chọn **Computer** (từ máy tính) → tối đa **10 tệp / 100 MB tổng / 10 MB mỗi tệp** → hệ thống kiểm tra định dạng thực chất (**magic bytes / OPC XML**), chỉ nhận **PDF, DOCX, XLSX**, chặn `.xls` cũ và file chứa macro (`.xlsm`, `.xlsb`, `.xltx`). Hợp lệ thì mã hoá **AES-256-GCM** lưu lên SeaweedFS, đồng thời **tự động lưu thêm 1 bản vào Kho cá nhân** của người tải lên (vào thư mục mang tên cuộc họp + ngày họp dự kiến).
2. **Bước 2 — Gắn liên kết (`UC-36b`, `UC-68`)** *(tuỳ chọn)*:
   - Gắn vào một hoặc nhiều **Agenda Item** của cùng cuộc họp, hoặc gắn vào **dự thảo Biểu quyết** (từ trạng thái `Approved`).
   - Tài liệu chỉ gắn vào **Vote Nháp** bị ẩn với Member/Guest, chỉ Chair và Secretary thấy.
3. **Bước 3 — Participant / Guest mở xem & tải (`UC-35a`, `UC-35b`)**:
   - Hệ thống kiểm tra quyền xem cuộc họp (không có quyền → trả `404`/`MSG156` để không lộ tài nguyên).
   - **Xem trực tuyến:** Mọi loại file (PDF, DOCX, XLSX) đều phủ lớp chữ chéo watermark **Tên · Email · Thời gian xem** ngay trên trình xem. Riêng cuộc họp **Mật (`Secret`)** chỉ xem online, cấm tải dưới mọi hình thức và **mọi lượt mở xem đều ghi Audit Log** (không ghi được log thì không hiển thị tài liệu).
   - **Tải về:** Máy chủ tạo **bản sao có đóng dấu watermark** lên từng trang (tệp gốc không đổi; lỗi đóng dấu trả `422/MSG487` chứ không trả bản sạch). Họp **Nội bộ (`Internal`)** cấm Guest tải và ghi Audit Log mọi lượt tải của user nội bộ.
4. **Bước 4 — Góp ý & Xác nhận đã đọc (`UC-38`, `UC-42`)** *(tuỳ chọn)*:
   - Góp ý (kèm số trang PDF, reply tối đa 1 cấp) thực hiện trước khi họp `Ended`/`Cancelled`; sau `Ended` toàn bộ tài liệu và góp ý thành chỉ đọc.
   - Với tài liệu gắn vào **Vote đang `Open`** trong cuộc họp **`InProgress`**, cử tri hợp lệ (kể cả Guest) cuộn đến trang cuối (với XLSX là cuối sheet đang xem) rồi bấm **Xác nhận đã đọc** (`UC-42`) để mở khoá bỏ phiếu (`UC-65`).

> **Lưu ý khi trình bày ảnh BF-05 trước Hội đồng:** Sơ đồ ảnh `BF-05.drawio.png` vẽ ngày 28/11/2026 giữ khung luồng chính (Thêm → Gắn → Xem → Góp ý/Xác nhận đọc); các chi tiết bổ sung sau 01/12/2026 (`.xlsx`, watermark xem vs tải, mã hoá lúc lưu, cơ chế họp Mật) đã được cập nhật đầy đủ trong `UC-35b`, `UC-36a`, `UC-39` và `04-luong-nghiep-vu-chinh.md`.

---

## 2. Ma trận Quyền × Độ mật × Trạng thái

Bảng này giúp bạn trả lời tức thì mọi câu hỏi kiểu *"Nếu Guest vào họp Nội bộ thì sao?"* hay *"Họp kết thúc rồi Thư ký có gỡ file được không?"*:

### 2.1. Quyền xem, tải & Audit Log theo Độ mật cuộc họp (`BR-010`, `BR-055`, `BR-081`, `BR-157`)

| Độ mật cuộc họp | User nội bộ (có quyền xem họp) | Guest (phiên hợp lệ khi `Published` / `InProgress`) | Ghi Audit Log |
|---|---|---|---|
| **Normal (Thường)** | Xem online (watermark) + Tải bản sao watermark | Xem online (watermark) + Tải bản sao watermark | Không bắt buộc |
| **Internal (Nội bộ)** | Xem online (watermark) + Tải bản sao watermark | Xem online (watermark) — **CẤM TẢI (`MSG485`)** | **Ghi `document.downloaded`** (kèm nội dung watermark) khi user nội bộ tải |
| **Secret (Mật)** | Xem online (watermark trên trình xem) — **CẤM TẢI (`MSG159`)** | Xem online (watermark trên trình xem) — **CẤM TẢI (`MSG159`)** | **Ghi `document.viewed`** cho mọi lượt mở xem (lỗi ghi log → chặn xem) |

### 2.2. Quyền thao tác theo Trạng thái cuộc họp (`BR-070`, `BR-071`, `BR-080`)

| Thao tác | `Draft` → `InProgress` | `Ended` | `Cancelled` |
|---|---|---|---|
| **Thêm / Gỡ / Gắn Agenda (`UC-36a–d`)** | Chỉ **Chair / Secretary** | **Khoá** (`MSG172`, `MSG247`, `MSG248`) | **Khoá** |
| **Xem tài liệu (`UC-35a/b`)** | Mọi người xem được họp (kể cả Guest từ `Published`) | User nội bộ đọc **chỉ đọc**; **Guest mất quyền** | User nội bộ có quyền đọc; Guest mất quyền |
| **Góp ý (`UC-38`)** | Mọi người xem được họp (kể cả Guest) | **Chỉ đọc** (`MSG251`); Guest bị `MSG156` | **Chỉ đọc** |
| **Xác nhận đọc Vote (`UC-42`)** | Chỉ khi họp **`InProgress`** + Vote **`Open`** + thuộc danh sách cử tri | **Khoá** (`MSG225`) | **Khoá** |

---

## 3. Business Rules cốt lõi & Lý do thiết kế

| Mã BR | Nội dung quy tắc | Lý do nghiệp vụ (Để trả lời Hội đồng) |
|---|---|---|
| `BR-068` | Tệp tải lên **bất biến, không có phiên bản**; muốn sửa thì upload file mới thay thế. | Giữ tính toàn vẹn chứng cứ hành chính: bản mọi người đã đọc/bình luận không âm thầm bị sửa ruột. |
| `BR-069` | Chỉ nhận **PDF, DOCX, XLSX** (kiểm magic bytes/OPC XML, chặn `.xls` & macro). | Đáp ứng góp ý Hội đồng 03/12 cần bảng dự toán/số liệu, nhưng chặn `.xls` cũ và macro để loại mã độc văn phòng (`ADR-0102`). |
| `BR-070`, `BR-071` | Chỉ **Chair hoặc Secretary** thêm/gỡ/gắn tài liệu, từ lúc xem được cuộc họp đến trước khi `Ended`. | Tập trung trách nhiệm chuẩn bị hồ sơ; khi họp đã kết thúc thì đóng băng hồ sơ làm bằng chứng. |
| `BR-072`, `BR-073` | Tài liệu họp lấy từ Kho cá nhân hoặc tải từ máy (tải từ máy tự lưu thêm vào Kho cá nhân); mỗi file có tối đa 1 bản gắn active trong 1 cuộc họp. | Tránh trùng lặp file trong danh sách họp; người tải có sẵn bản lưu để tái sử dụng cho cuộc họp sau. |
| `BR-074` → `BR-077` | **Tách biệt Kho cá nhân và Cuộc họp:** gỡ khỏi họp không xoá ở kho (giữ comment làm lịch sử, gắn lại không khôi phục comment cũ); xoá ở kho không gỡ khỏi họp; file không còn ai tham chiếu sẽ bị dọn định kỳ (`OrphanFilePurgeJob`). | Bảo vệ hồ sơ cuộc họp khỏi việc cá nhân dọn dẹp kho riêng, đồng thời vẫn dọn được dung lượng rác trên SeaweedFS. |
| `BR-078`, `BR-079` | Chỉ gắn vào Agenda của cùng cuộc họp; ai xem được họp thì đọc được tài liệu (không đẻ thêm tầng phân quyền tài liệu), trừ tài liệu chỉ gắn **Vote Nháp** (chỉ Chair/Secretary thấy). | Đơn giản hoá phân quyền tránh rối cho cơ quan hành chính, nhưng không để lộ tài liệu biểu quyết đang soạn thảo. |
| `BR-080`, `BR-081`, `BR-157` | Sau `Ended` tài liệu & góp ý thành chỉ đọc; mọi tài liệu họp có **watermark** (xem & tải); họp `Secret` cấm tải, Guest họp `Internal` cấm tải; không đóng dấu được thì từ chối tải (`MSG487`). | Cân bằng giữa bảo vệ bản gốc (không sửa tệp gốc) và truy xuất trách nhiệm khi rò rỉ thông tin. |
| `BR-083`, `BR-084`, `BR-085` | Kho cá nhân hoàn toàn riêng tư (người khác gọi trả `404`/`MSG175`); thư mục tối đa **5 cấp**, không chuyển vào chính nó/con, chỉ xoá rỗng; **Admin** chỉ đọc được kho của **tài khoản đã bị vô hiệu hoá**, phải ghi Audit Log và **ẩn toàn bộ tài liệu họp Mật**. | Giải bài toán thực tế khi nhân sự nghỉ việc cần thu hồi tài liệu công vụ, nhưng vẫn bảo vệ bí mật nhà nước/họp Mật và chống lạm quyền Admin. |
| `BR-094`, `BR-095` | Tài liệu Vote chỉ gắn lúc Vote `Draft` và chốt cứng khi mở; cử tri phải xác nhận đã đọc tất cả tài liệu Vote trước khi bỏ phiếu. | Đảm bảo người bỏ phiếu đã tiếp cận đủ hồ sơ trước khi quyết định, và nội dung hồ sơ không bị tráo giữa chừng. |

---

## 4. Giải thích chi tiết UC Spec (UC-35 → UC-42)

### Nhóm 1: Xem & Quản lý Tài liệu Cuộc họp (`UC-35a/b`, `UC-36a/b/c/d`)

#### 4.1. `UC-35a` — View Meeting Documents (Xem danh sách tài liệu họp)
- **Actors:** Mọi user nội bộ có quyền xem họp + Guest có lời mời xác minh còn hiệu lực (`Published`/`InProgress`).
- **Preconditions:** Đã đăng nhập (hoặc Guest phiên hợp lệ) và hiện tại vẫn có quyền xem cuộc họp.
- **Main Flow (4 bước):**
  1. Người dùng mở tab Tài liệu của cuộc họp.
  2. Hệ thống kiểm tra lại quyền xem cuộc họp hiện tại (bao gồm trạng thái thu hồi/hết hạn của Guest).
  3. Hiển thị tài liệu nhóm theo **Agenda Item** (đúng thứ tự nghị sự), kèm tên, loại file, người thêm, số comment. File gắn nhiều Agenda hiện ở từng mục; file không gắn Agenda/Vote hiện ở nhóm **Tài liệu chung**; file gắn Vote chỉ hiện ở nhóm **Biểu quyết**; file đã gỡ (`removed_at`) bị loại bỏ. Danh sách tự cập nhật realtime (SignalR `documentsChanged`) không cần F5.
  4. Người dùng xem, chuyển cách gom nhóm, hoặc bấm vào 1 tài liệu để mở `UC-35b`.
- **Alternative Flows:**
  - `AF-1`: Chuyển sang nhóm **Theo Biểu quyết** (Vote nháp chỉ hiện với Chair/Secretary; mỗi tài liệu Vote hiện trạng thái *Đã đọc / Chưa đọc* nếu là cử tri của Vote `Open` trong họp `InProgress`) hoặc nhóm **Tài liệu chung**.
  - `AF-2`: Không có tài liệu → hiển thị trạng thái rỗng (không báo lỗi).
  - `AF-3`: Mở tài liệu ngay trong **Phòng họp trực tuyến** (xếp mục Agenda đang chạy lên đầu; chỉ xem, không cho thêm/gỡ/gắn từ trong phòng; mở `UC-35b` dạng overlay không rời cuộc gọi).
- **Exception Flow:**
  - `EX-1`: Mất quyền xem họp / Guest bị thu hồi hoặc hết hạn → không lộ tên file, trả **`MSG156`** (*"Meeting documents are not accessible."*).

#### 4.2. `UC-35b` — Preview Meeting Document (Xem trực tuyến & Tải bản sao Watermark)
- **Actors:** Giống `UC-35a`. Được mở rộng bởi `UC-38` tại điểm `«commentOnDocument»`.
- **Main Flow (5 bước):**
  1. Người dùng chọn 1 tài liệu từ tab Tài liệu, Agenda hoặc Phòng họp.
  2. Hệ thống kiểm tra lại quyền xem họp và tài liệu vẫn đang gắn vào cuộc họp (chưa gỡ, không phải tài liệu Vote nháp đối với người không phải Chair/Secretary).
  3. Mở trình xem phủ lên trang hiện tại (giữ nguyên cuộc gọi nếu đang trong phòng họp), hiển thị tên, nội dung, độ mật và phủ **watermark Tên · Email · Thời gian mở**. Với họp **`Secret`**, ghi Audit Log (`document.viewed`) trước; nếu không ghi được log thì **không hiển thị tài liệu**.
  4. Người dùng đọc. Cuộn tới trang cuối tài liệu Vote → mở khoá `UC-42`. Nút Tải về chỉ hiện nếu họp không phải `Secret` và không phải Guest ở họp `Internal`.
  5. *(Extension)* Mở khung Góp ý → chạy `UC-38` ngay bên cạnh tài liệu đang mở.
- **Alternative Flow:**
  - `AF-1` (**Tải về**): Kiểm tra lại quyền + độ mật hiện tại → tạo bản sao đóng dấu watermark `Tên · Email · Giờ tải` lên từng trang (tệp gốc giữ nguyên) → nếu họp `Internal`, ghi Audit Log `document.downloaded` (kèm watermark) **trước khi** trả stream file.
- **Exception Flows (5 nhánh — RẤT HAY BỊ HỎI):**
  - `EX-1`: Mất quyền / file đã bị gỡ / tài liệu chỉ thuộc Vote nháp → **`MSG156`**.
  - `EX-2`: Yêu cầu tải tài liệu họp **`Secret`** (kể cả trường hợp độ mật vừa bị đổi sau khi mở trình xem) → **`MSG159`**.
  - `EX-3`: Bản ghi còn nhưng file vật lý mất trên SeaweedFS → **`MSG382`** (không cho retry, báo liên hệ Admin).
  - `EX-4`: **Guest** yêu cầu tải tài liệu họp **`Internal`** → **`MSG485`**.
  - `EX-5`: File hỏng / có mật khẩu / quá lớn không đóng dấu watermark được → chặn tải, trả **`MSG487`** (vẫn cho xem online, tuyệt đối không trả bản sạch).

#### 4.3. `UC-36a` — Add Document to Meeting (Thêm tài liệu vào cuộc họp)
- **Actors:** **Chair, Secretary**.
- **Preconditions:** Đang là Chair/Secretary hiện tại, xem được họp, họp chưa `Ended`.
- **Main Flow (Từ Kho cá nhân — 6 bước):**
  1. Chọn *Thêm tài liệu* → hệ thống cho chọn *Kho cá nhân* hoặc *Tải từ máy tính*.
  2. Chọn 1 hoặc nhiều tài liệu trong Kho cá nhân → xác nhận.
  3. Hệ thống kiểm tra quyền Chair/Secretary, trạng thái họp chưa `Ended`, mọi file đều thuộc sở hữu người dùng, còn tồn tại và chưa gắn vào cuộc họp này.
  4. Lưu toàn bộ vào cuộc họp (**all-or-nothing**: hoặc thêm hết, hoặc không thêm file nào) với tên tại thời điểm gắn, người thêm, thời gian thêm. Nếu là file từng bị gỡ rồi gắn lại thì không khôi phục comment cũ.
  5. Báo số lượng đã thêm + **`MSG161`**.
- **Alternative Flow (`AF-1` — Tải từ máy tính):**
  1. Chọn tối đa **10 tệp / 100 MB tổng**. Khác với Kho cá nhân, mỗi tệp tải từ máy được xử lý **độc lập từng tệp** (1 tệp lỗi không chặn các tệp hợp lệ khác).
  2. Kiểm tra quyền Chair/Secretary và trạng thái họp **trước khi đọc nội dung file** (hết quyền → `MSG162` ngay).
  3. Kiểm tra mỗi file `<= 10 MB`, đúng định dạng thực chất **PDF, DOCX, XLSX** (magic bytes/OPC XML), không vượt hạn mức hệ thống **250 GB**.
  4. Lưu vào Cuộc họp + tự lưu vào **Kho cá nhân** (vào thư mục đặt tên theo *Tiêu đề cuộc họp + Ngày bắt đầu dự kiến*; có sẵn thì dùng lại, bị xoá thì tạo lại), đếm số trang nếu là PDF.
- **Exception Flows:**
  - `EX-1`: Không còn là Chair/Secretary → **`MSG162`**.
  - `EX-2`: Danh sách rỗng/không khả dụng (**`MSG249`**), file đã có trong họp (**`MSG165`**), hoặc file máy tính sai định dạng/quá 10 MB (**`MSG164`**).
  - `EX-3`: Cuộc họp đã kết thúc (kể cả kết thúc ngay trong lúc đang upload) → **`MSG172`**.

#### 4.4. `UC-36b`, `UC-36c`, `UC-36d` — Gắn/Gỡ Agenda & Gỡ khỏi Cuộc họp
- **`UC-36b` (Gắn vào Agenda Item):** Chọn từ 3 nguồn (*Tài liệu họp*, *Tải từ máy* `AF-1`, *Kho cá nhân* `AF-2`) → kiểm quyền Chair/Secretary, họp chưa `Ended`, mục Agenda thuộc cùng cuộc họp (áp dụng cho cả mục `Pending`, `InProgress`, `Done`) → lưu liên kết (all-or-nothing cho Tài liệu họp/Kho cá nhân; độc lập từng file cho Tải từ máy) → **`MSG238`**.
  - *EX:* Hết quyền (`MSG240`), tài liệu không còn trong họp (`MSG170`), mục Agenda không còn (`MSG242`), đã gắn rồi (`MSG243`), họp đã kết thúc (`MSG247`).
- **`UC-36c` (Gỡ khỏi cuộc họp):** Chọn gỡ → hộp thoại xác nhận nêu rõ không ảnh hưởng Kho cá nhân và cuộc họp khác → kiểm quyền & họp chưa `Ended` (không bị chặn bởi Biên bản hay trạng thái Agenda) → soft-remove (`removed_at`), tự cắt mọi liên kết Agenda, giữ comment làm lịch sử → **`MSG167`**.
  - *EX:* Hết quyền (`MSG169`), đã bị gỡ trước đó (`MSG170`), họp đã kết thúc (`MSG248`).
- **`UC-36d` (Gỡ khỏi 1 mục Agenda):** Chọn gỡ liên kết → xác nhận → chỉ xoá dòng liên kết trong `MeetingDocumentAgendaItem` (tài liệu vẫn ở trong cuộc họp; nếu hết liên kết nào thì quay về *Tài liệu chung*) → **`MSG239`**.
  - *EX:* Hết quyền (`MSG241`), liên kết không còn (`MSG246`), họp đã kết thúc (`MSG247`).

---

### Nhóm 2: Tương tác trên Tài liệu Cuộc họp (`UC-38`, `UC-42`)

#### 4.5. `UC-38` — Comment on Meeting Document (Góp ý tài liệu họp)
- **Actors:** Mọi người xem được họp (kể cả Guest).
- **Main Flow (6 bước):**
  1. Mở tài liệu và khung Góp ý → hệ thống kiểm quyền xem và tải danh sách góp ý hiện có.
  2. Nhập nội dung góp ý → bấm Gửi.
  3. Hệ thống kiểm tra nội dung không rỗng/không quá dài, quyền xem hiện tại, và họp chưa `Ended`.
  4. Lưu góp ý kèm tác giả (`User` hoặc `MeetingGuestInvitation` kèm tên tự khai) và thời gian.
  5. Cập nhật danh sách, tăng bộ đếm góp ý và báo **`MSG199`**.
- **Alternative Flows:**
  - `AF-1`: Gắn số trang PDF đang xem (DOCX/XLSX không có số trang).
  - `AF-2`: Trả lời góp ý — **tối đa 1 cấp** (nếu bấm Reply vào một câu trả lời con, hệ thống vẫn gắn về câu góp ý gốc `top-level` của luồng đó).
- **Exception Flows:**
  - `EX-1`: Nội dung rỗng/toàn khoảng trắng → **`MSG200`**.
  - `EX-2`: Tài liệu bị gỡ hoặc mất quyền xem (kể cả Guest khi họp kết thúc) → **`MSG156`**.
  - `EX-3`: Cuộc họp đã kết thúc (user nội bộ) → **`MSG251`** (*"Comments are read-only after the Meeting has ended."*).

#### 4.6. `UC-42` — Confirm Document Read (Xác nhận đã đọc tài liệu Biểu quyết)
- **Actors:** Chair, Secretary, Participant, Guest (phải nằm trong **danh sách cử tri hợp lệ** của 1 Vote đang `Open`).
- **Main Flow (7 bước):**
  1. Mở tài liệu Vote qua `UC-35b`.
  2. Cuộn đọc tới **trang cuối** (với XLSX là cuộn tới cuối sheet đang xem, không bắt buộc mở hết các sheet khác).
  3. Đạt trang cuối → hệ thống bật nút *Xác nhận đã đọc*.
  4. Người dùng bấm xác nhận.
  5. Backend kiểm tra lại: quyền xem họp, tài liệu còn gắn với Vote, họp đang `InProgress`, người dùng là cử tri hợp lệ của ít nhất 1 Vote `Open` gắn tài liệu này, và cờ `lastPageReached = true`.
  6. Ghi `DocumentReadConfirmation` (áp dụng cho **mọi Vote** trong cùng cuộc họp dùng chung tài liệu đó, **không thể rút lại**, không liên kết với lựa chọn lá phiếu).
  7. Trả **`MSG253`**; khi xác nhận đủ mọi tài liệu của Vote thì mở khoá bỏ phiếu (`UC-65`).
- **Alternative Flow:** `AF-1` — Đã xác nhận trước đó → hiển thị trạng thái đã đọc kèm thời điểm cũ, không ghi trùng.
- **Exception Flows:**
  - `EX-1`: Chưa cuộn tới trang cuối (bắt cả ở FE lẫn BE) → **`MSG254`**.
  - `EX-2`: Mất quyền xem họp / tài liệu không còn gắn Vote → **`MSG156`**.
  - `EX-3`: Không thuộc danh sách cử tri (`MSG224`), hoặc không còn Vote `Open` / họp không còn `InProgress` (`MSG225`).

---

### Nhóm 3: Kho Tài liệu Cá nhân (`UC-37`, `UC-37a`, `UC-39`, `UC-40a–c`, `UC-41a–d`)

- **`UC-37` (Xem Kho cá nhân):** Chỉ user nội bộ (Guest không có kho cá nhân). Xem thư mục & file của riêng mình kèm nơi tài liệu đang dùng trong các cuộc họp mình được phép thấy. Hỗ trợ tìm kiếm không phân biệt hoa/thường và dấu tiếng Việt (`AF-1`). Thư mục không tồn tại / của người khác → **`MSG175`**.
- **`UC-37a` (Admin xem Kho của tài khoản bị vô hiệu hoá):**
  - Chỉ **System Admin** (có quyền quản lý user) mở được kho của tài khoản **`Deactivated`** (tài khoản đang active tuyệt đối không mở được).
  - **Thứ tự bắt buộc:** Kiểm quyền & trạng thái `Deactivated` → **Ghi Audit Log TRƯỚC** (ai đọc, kho của ai, thư mục/file nào, lúc nào) → mới hiển thị dạng **chỉ đọc** và **lọc bỏ toàn bộ file thuộc cuộc họp `Secret` cùng thư mục upload của họp Mật đó**.
  - Đọc/tải từng file (`AF-1`) lặp lại đúng quy trình: kiểm tra → ghi Audit Log ghi rõ tên file → trả file.
  - Tài khoản bị kích hoạt lại giữa chừng hoặc mục ẩn theo `BR-085` → **`MSG175`**.
- **`UC-39` (Upload vào Kho cá nhân):** Chọn thư mục đích → tối đa **10 tệp / 100 MB tổng**, mỗi tệp `<= 10 MB`, đúng **PDF/DOCX/XLSX** (PDF không mật khẩu, >= 1 trang), nằm trong hạn mức **250 GB** toàn hệ thống → tải độc lập từng tệp.
  - *EX:* File lỗi (`MSG164`), quá 10 file/100 MB chặn cả lô (`MSG288`), thư mục đích mất (`MSG179`), đầy 250 GB (`MSG346`).
- **`UC-40a / 40b / 40c` (Xoá / Đổi tên / Di chuyển file cá nhân):**
  - `UC-40a` (Xoá): Xác nhận → chỉ xoá khỏi Kho cá nhân, **không gỡ tài liệu đã đưa vào cuộc họp** (`MSG180`).
  - `UC-40b` (Đổi tên): Không đổi nội dung file và **không đổi tên đã copy vào các cuộc họp** (`MSG183`). Tên rỗng / quá 255 ký tự / đổi đuôi `.pdf/.docx/.xlsx` → **`MSG347`**.
  - `UC-40c` (Di chuyển): Chuyển sang thư mục khác hoặc thư mục gốc (`AF-1`) → **`MSG185`**. Đích không hợp lệ → `MSG179`.
- **`UC-41a / 41b / 41c / 41d` (Tạo / Đổi tên / Di chuyển / Xoá thư mục):**
  - Độ sâu tối đa **5 cấp** (vượt quá → **`MSG189`**); cho phép trùng tên thư mục.
  - Đổi tên (`UC-41b`, `MSG191`): Rỗng → `MSG188`, quá 400 ký tự → `MSG348`. Thư mục tự động của cuộc họp sau khi đổi tên/di chuyển vẫn được hệ thống tái sử dụng theo `meeting_id`.
  - Di chuyển (`UC-41c`, `MSG194`): Chặn chuyển vào chính nó hoặc thư mục con (`MSG193`) và chặn vượt 5 cấp (`MSG189`).
  - Xoá (`UC-41d`, `MSG197`): Chỉ xoá thư mục **rỗng** (có file hoặc thư mục con → **`MSG196`**).

---

## 5. Giải thích chi tiết Sequence Diagram

> Thư mục gốc chứa đủ **19 ảnh & 19 file nguồn** của FE-07: [docs/06-sequencediagram/document-management/](../06-sequencediagram/document-management/).
> Khi bảo vệ, Hội đồng thường không hỏi hết 19 sơ đồ mà xoáy vào **5 sơ đồ phức tạp nhất** dưới đây — vì chúng thể hiện rõ **thứ tự kiểm tra bảo mật, watermark, audit log và đồng bộ giao dịch**.

### 5.1. Sequence #1 — `UC-35b`: Xem & Tải tài liệu họp (Quan trọng nhất FE-07)

![Sequence UC-35b Preview Meeting Document](../06-sequencediagram/document-management/UC35b_PreviewMeetingDocument.png)

**Đọc nhanh chuỗi gọi theo 4 nhịp để dễ nhớ:**
1. **Nhịp 1 — Kiểm quyền & Lấy metadata:** `DocumentViewer` → `DocumentController` → `DocumentService` gọi `MeetingAccessPolicy` (kiểm quyền đọc họp / phiên Guest trong DB) và `MeetingDocumentRepository` (lấy `MeetingDocument` chưa gỡ + `StoredFile` + độ mật cuộc họp).
2. **Nhịp 2 — Chặn lỗi quyền & độ mật trước khi đọc file (Tiết kiệm I/O):**
   - Không có quyền / file bị gỡ → `EX-1` (`MSG156`).
   - Xin tải ở họp `Secret` → `EX-2` (`MSG159`).
   - Guest xin tải ở họp `Internal` → `EX-4` (`MSG485`).
3. **Nhịp 3 — Đọc file & Đóng dấu Watermark (nếu tải):**
   - `FileStorage` đọc file gốc (mất file → `EX-3`/`MSG382`).
   - Nếu là tải về (`AF-1`): lấy tên + email người đọc → `DocumentWatermarker` tạo **bản sao đóng dấu** (lỗi → `EX-5`/`MSG487`, chặn trả file sạch).
4. **Nhịp 4 — Ghi Audit Log TRƯỚC KHI trả nội dung:**
   - Nếu là họp `Secret` (xem) hoặc họp `Internal` (tải) → `AuditLogRepository` ghi log vào DB **trước khi** stream dữ liệu về `DocumentViewer`.

---

### 5.2. Sequence #2 — `UC-36a`: Thêm từ Kho cá nhân vs Tải từ máy tính

Điểm BA cực kỳ cần phân biệt: `UC-36a` có **2 sơ đồ Sequence tách biệt** vì hành vi giao dịch khác hẳn nhau:

#### a) Từ Kho cá nhân (`UC36a_AddDocumentsFromLibrary.png`) — Giao dịch gom cả lô (All-or-Nothing)
![Sequence UC-36a Add from Library](../06-sequencediagram/document-management/UC36a_AddDocumentsFromLibrary.png)

#### b) Tải từ máy tính (`UC36a_UploadDocumentsToMeeting.png`) — Xử lý độc lập từng file + lưu 2 nơi
![Sequence UC-36a Upload from Computer](../06-sequencediagram/document-management/UC36a_UploadDocumentsToMeeting.png)

**Luồng đi từng bước trên sơ đồ (theo `UC36a_AddDocumentsFromLibrary.txt` & `UC36a_UploadDocumentsToMeeting.txt`):**
1. **Bản từ Kho cá nhân (`UC36a_AddDocumentsFromLibrary.png`):**
   - `Chair or Secretary` → `Meeting Documents Tab` → `Meeting Document Controller` → `Meeting Document Service`: gửi danh sách `documentIds` đã chọn (`addFromLibrary`).
   - `Meeting Document Service` gọi `Meeting Access Policy` → `Database` kiểm tra quyền Chair/Secretary và trạng thái cuộc họp.
   - Rẽ nhánh `alt`: nếu hết quyền → trả `EX-1` (`MSG162`); nếu họp đã `Ended` → trả `EX-3` (`MSG172`).
   - Nếu hợp lệ, gọi `Meeting Document Repository` → `Database` kiểm tra tất cả file thuộc quyền sở hữu người dùng và chưa gắn vào cuộc họp này; nếu có file không hợp lệ hoặc trùng → trả `EX-2` (`MSG249` / `MSG165`) và huỷ cả lô.
   - Nếu toàn bộ hợp lệ: `Meeting Document Repository` → `Database` chèn toàn bộ `MeetingDocument` trong **1 transaction duy nhất (all-or-nothing)** → trả `MSG161`.
2. **Bản Tải từ máy tính (`UC36a_UploadDocumentsToMeeting.png`):**
   - `Chair or Secretary` → `Meeting Documents Tab` → `Meeting Document Controller` → `Meeting Document Service` (`uploadDocuments`).
   - **Trước khi chạm vào file**, `Meeting Document Service` gọi `Meeting Access Policy` → `Database` kiểm tra quyền Chair/Secretary và trạng thái cuộc họp (`EX-1`/`MSG162`, `EX-3`/`MSG172`).
   - Kiểm tra từng file về định dạng thực chất (PDF/DOCX/XLSX) và dung lượng `<= 10 MB`; file lỗi trả `EX-2` (`MSG164`).
   - Với mỗi file hợp lệ: `Meeting Document Service` gọi `File Storage` (SeaweedFS) lưu byte file mã hoá → gọi `Meeting Document Repository` → `Database` lưu đồng thời bản ghi vào **Cuộc họp** và **Kho cá nhân** của người tải → trả `MSG161`.

**Giải thích nghiệp vụ:** Quyền và trạng thái họp luôn được kiểm tra trước khi đọc/ghi file để tránh người hết quyền đẩy rác lên SeaweedFS. Thêm từ Kho cá nhân dùng giao dịch all-or-nothing vì dữ liệu đã có sẵn trong DB; còn tải từ máy tính xử lý độc lập từng file để 1 file hỏng không làm mất công upload của các file hợp lệ khác.

---

### 5.3. Sequence #3 — `UC-38`: Góp ý tài liệu cuộc họp

![Sequence UC-38 Comment on Meeting Document](../06-sequencediagram/document-management/UC38_CommentOnMeetingDocument.png)

**Luồng đi từng bước trên sơ đồ (theo `UC38_CommentOnMeetingDocument.txt`):**
1. `Authorized User` nhập nội dung (kèm `pageNumber` hoặc `parentCommentId`) trên `Document Viewer` → gửi qua `Document Comment Controller` → gọi `Document Comment Service.addComment(...)`.
2. Ngay đầu `Document Comment Service`, kiểm tra nhánh `alt`: nếu nội dung rỗng hoặc vượt độ dài → trả thẳng `EX-1` (`MSG200`) về UI mà chưa cần truy vấn DB.
3. Nếu nội dung hợp lệ: gọi `Meeting Access Policy` → `Database` kiểm tra quyền xem cuộc họp (kể cả phiên Guest).
4. Gọi `Meeting Document Repository` → `Database` lấy thông tin tài liệu và trạng thái cuộc họp.
5. Rẽ nhánh `alt`:
   - Tài liệu bị gỡ / mất quyền / Guest hết hạn → `EX-2` (`MSG156`).
   - Cuộc họp đã `Ended` → `EX-3` (`MSG251`).
6. Nếu được phép góp ý:
   - Nhánh `opt` (`AF-2` — Reply): gọi `Document Comment Repository` → `Database` truy tìm **bình luận gốc (`top-level`)** của chuỗi bình luận để gắn trả lời đúng 1 cấp.
   - Gọi `Document Comment Repository` → `Database` chèn bản ghi góp ý mới → trả `MSG199` về `Document Viewer`.

**Giải thích nghiệp vụ:** Kiểm tra tính hợp lệ của chuỗi ký tự ở Service trước khi gọi DB giúp giảm tải truy vấn thừa. Việc truy tìm `top-level` ở `AF-2` bảo đảm cấu trúc thảo luận phẳng (tối đa 1 cấp trả lời), giúp người đọc trong cuộc họp theo dõi ý kiến dễ dàng thay vì bị lồng nhánh vô hạn.

---

### 5.4. Sequence #4 — `UC-42`: Xác nhận đã đọc tài liệu Biểu quyết

![Sequence UC-42 Confirm Document Read](../06-sequencediagram/document-management/UC42_ConfirmDocumentRead.png)

**Luồng đi từng bước trên sơ đồ (theo `UC42_ConfirmDocumentRead.txt`):**
1. `Chair / Secretary / Participant / Guest` bấm *Xác nhận đã đọc* trên `Document Viewer`.
2. Ngay tại `Document Viewer` (FE) kiểm tra nhánh `alt`: nếu chưa cuộn tới trang cuối → chặn ngay tại UI và báo `EX-1` (`MSG254`).
3. Nếu đã tới trang cuối: `Document Viewer` → `Document Controller` → `Document Read Service.confirmDocumentRead(..., lastPageReached)`.
4. `Document Read Service` lần lượt gọi:
   - `Meeting Access Policy` → `Database`: kiểm tra quyền xem cuộc họp hiện tại.
   - `Meeting Document Repository` → `Database`: kiểm tra tài liệu còn gắn vào cuộc họp và có liên kết với Biểu quyết (nếu không → `EX-2`/`MSG156`).
   - `Document Read Confirmation Repository` → `Database`: kiểm tra người dùng có nằm trong danh sách cử tri cố định của một Vote đang `Open` và cuộc họp đang `InProgress` không.
5. Rẽ nhánh `alt`:
   - Không thuộc danh sách cử tri → `EX-3` (`MSG224`).
   - Không còn Vote `Open` hoặc họp không còn `InProgress` → `EX-3` (`MSG225`).
   - Xác nhận lần đầu mà thiếu/sai cờ `lastPageReached` → `EX-1` (`MSG254`).
6. Nếu hợp lệ: `Document Read Confirmation Repository` → `Database` lưu xác nhận đọc (nếu đã xác nhận trước đó ở `AF-1` thì giữ nguyên mốc thời gian cũ) → trả `MSG253`.

**Giải thích nghiệp vụ:** Kiểm tra `lastPageReached` ở cả FE lẫn BE chống trường hợp người dùng gọi thẳng API để bỏ qua bước đọc tài liệu. Thứ tự kiểm tra quyền xem họp → tài liệu Vote → tư cách cử tri bảo đảm chỉ người thực sự có quyền bỏ phiếu mới ghi nhận xác nhận đọc.

---

### 5.5. Sequence #5 — `UC-37a`: System Admin xem Kho tài khoản bị khoá

![Sequence UC-37a View Locked Account Library](../06-sequencediagram/document-management/UC37a_ViewLockedAccountLibrary.png)

**Luồng đi từng bước trên sơ đồ (theo `UC37a_ViewLockedAccountLibrary.txt`):**
1. `System Admin` chọn xem Kho cá nhân của một tài khoản (hoặc mở 1 thư mục bên trong) từ `User Detail Screen` → gửi qua `Document Controller` → gọi `Document Service.viewDeactivatedLibrary(...)`.
2. `Document Service` gọi `User Repository` → `Database` lấy thông tin tài khoản và trạng thái `IsActive`.
3. Rẽ nhánh `alt`: nếu tài khoản không tồn tại hoặc **đang hoạt động** (`IsActive = true`) → trả `EX-1` (`MSG175`) và dừng ngay.
4. Nếu tài khoản đúng là **`Deactivated`**:
   - `Document Service` gọi `Audit Log` → `Database` ghi nhận sự kiện đọc (**ai đọc, kho của ai, thư mục nào, thời điểm nào**) **trước khi truy xuất dữ liệu**.
   - Sau khi `Audit Log` xác nhận đã ghi (`Recorded`), `Document Service` mới gọi `Document Repository` → `Database` lấy danh sách thư mục và tệp (lọc bỏ toàn bộ tệp của cuộc họp `Secret` và thư mục upload của họp Mật đó).
   - Trả danh sách về `User Detail Screen` ở chế độ **chỉ đọc** (không có nút upload, đổi tên, di chuyển, xoá).
   - *(Ghi chú `AF-1`):* Khi Admin mở xem/tải 1 file cụ thể, hệ thống lặp lại bước kiểm tra `Deactivated`, ghi thêm 1 dòng `Audit Log` nêu rõ tên file rồi mới trả file.

**Giải thích nghiệp vụ:** Việc bắt buộc ghi `Audit Log` thành công trước khi đọc `Document Repository` bảo đảm nguyên tắc giải trình tuyệt đối (không thể có chuyện Admin xem trộm kho của người đã nghỉ việc mà không để lại dấu vết), đồng thời lọc bỏ họp `Secret` để bảo vệ bí mật cuộc họp cấp cao.

---

### 5.6. Mục lục nhanh toàn bộ 19 Sequence Diagram của FE-07

| UC | File ảnh PNG | File nguồn `.txt` |
|---|---|---|
| `UC-35a` | [UC35a_ViewMeetingDocuments.png](../06-sequencediagram/document-management/UC35a_ViewMeetingDocuments.png) | [UC35a_ViewMeetingDocuments.txt](../06-sequencediagram/document-management/UC35a_ViewMeetingDocuments.txt) |
| `UC-35b` | [UC35b_PreviewMeetingDocument.png](../06-sequencediagram/document-management/UC35b_PreviewMeetingDocument.png) | [UC35b_PreviewMeetingDocument.txt](../06-sequencediagram/document-management/UC35b_PreviewMeetingDocument.txt) |
| `UC-36a` (Kho) | [UC36a_AddDocumentsFromLibrary.png](../06-sequencediagram/document-management/UC36a_AddDocumentsFromLibrary.png) | [UC36a_AddDocumentsFromLibrary.txt](../06-sequencediagram/document-management/UC36a_AddDocumentsFromLibrary.txt) |
| `UC-36a` (Máy) | [UC36a_UploadDocumentsToMeeting.png](../06-sequencediagram/document-management/UC36a_UploadDocumentsToMeeting.png) | [UC36a_UploadDocumentsToMeeting.txt](../06-sequencediagram/document-management/UC36a_UploadDocumentsToMeeting.txt) |
| `UC-36b` | [UC36b_AttachDocumentsToAgendaItem.png](../06-sequencediagram/document-management/UC36b_AttachDocumentsToAgendaItem.png) | [UC36b_AttachDocumentsToAgendaItem.txt](../06-sequencediagram/document-management/UC36b_AttachDocumentsToAgendaItem.txt) |
| `UC-36c` | [UC36c_RemoveDocumentFromMeeting.png](../06-sequencediagram/document-management/UC36c_RemoveDocumentFromMeeting.png) | [UC36c_RemoveDocumentFromMeeting.txt](../06-sequencediagram/document-management/UC36c_RemoveDocumentFromMeeting.txt) |
| `UC-36d` | [UC36d_DetachDocumentFromAgendaItem.png](../06-sequencediagram/document-management/UC36d_DetachDocumentFromAgendaItem.png) | [UC36d_DetachDocumentFromAgendaItem.txt](../06-sequencediagram/document-management/UC36d_DetachDocumentFromAgendaItem.txt) |
| `UC-37` | [UC37_ViewPersonalLibrary.png](../06-sequencediagram/document-management/UC37_ViewPersonalLibrary.png) | [UC37_ViewPersonalLibrary.txt](../06-sequencediagram/document-management/UC37_ViewPersonalLibrary.txt) |
| `UC-37a` | [UC37a_ViewLockedAccountLibrary.png](../06-sequencediagram/document-management/UC37a_ViewLockedAccountLibrary.png) | [UC37a_ViewLockedAccountLibrary.txt](../06-sequencediagram/document-management/UC37a_ViewLockedAccountLibrary.txt) |
| `UC-38` | [UC38_CommentOnMeetingDocument.png](../06-sequencediagram/document-management/UC38_CommentOnMeetingDocument.png) | [UC38_CommentOnMeetingDocument.txt](../06-sequencediagram/document-management/UC38_CommentOnMeetingDocument.txt) |
| `UC-39` | [UC39_UploadToPersonalLibrary.png](../06-sequencediagram/document-management/UC39_UploadToPersonalLibrary.png) | [UC39_UploadToPersonalLibrary.txt](../06-sequencediagram/document-management/UC39_UploadToPersonalLibrary.txt) |
| `UC-40a` | [UC40a_DeleteLibraryDocument.png](../06-sequencediagram/document-management/UC40a_DeleteLibraryDocument.png) | [UC40a_DeleteLibraryDocument.txt](../06-sequencediagram/document-management/UC40a_DeleteLibraryDocument.txt) |
| `UC-40b` | [UC40b_RenameLibraryDocument.png](../06-sequencediagram/document-management/UC40b_RenameLibraryDocument.png) | [UC40b_RenameLibraryDocument.txt](../06-sequencediagram/document-management/UC40b_RenameLibraryDocument.txt) |
| `UC-40c` | [UC40c_MoveLibraryDocument.png](../06-sequencediagram/document-management/UC40c_MoveLibraryDocument.png) | [UC40c_MoveLibraryDocument.txt](../06-sequencediagram/document-management/UC40c_MoveLibraryDocument.txt) |
| `UC-41a` | [UC41a_CreateFolder.png](../06-sequencediagram/document-management/UC41a_CreateFolder.png) | [UC41a_CreateFolder.txt](../06-sequencediagram/document-management/UC41a_CreateFolder.txt) |
| `UC-41b` | [UC41b_RenameFolder.png](../06-sequencediagram/document-management/UC41b_RenameFolder.png) | [UC41b_RenameFolder.txt](../06-sequencediagram/document-management/UC41b_RenameFolder.txt) |
| `UC-41c` | [UC41c_MoveFolder.png](../06-sequencediagram/document-management/UC41c_MoveFolder.png) | [UC41c_MoveFolder.txt](../06-sequencediagram/document-management/UC41c_MoveFolder.txt) |
| `UC-41d` | [UC41d_DeleteFolder.png](../06-sequencediagram/document-management/UC41d_DeleteFolder.png) | [UC41d_DeleteFolder.txt](../06-sequencediagram/document-management/UC41d_DeleteFolder.txt) |
| `UC-42` | [UC42_ConfirmDocumentRead.png](../06-sequencediagram/document-management/UC42_ConfirmDocumentRead.png) | [UC42_ConfirmDocumentRead.txt](../06-sequencediagram/document-management/UC42_ConfirmDocumentRead.txt) |

---

## 6. Giải thích chi tiết Class Diagram FE-07

### 6.1. Ảnh Class Diagram gốc

![Class Diagram FE-07 Meeting Document Management](../07-classdiagram/feature-07-document-management-class-diagram.drawio.png)

### 6.2. Sơ đồ rút gọn quan hệ Entity (dễ nhớ trong 30 giây)

```mermaid
classDiagram
    class StoredFile {
        +Guid id
        +string storageKey
        +int pageCount
        +DateTimeOffset? purgedAt
    }
    class Folder {
        +Guid id
        +Guid ownerId
        +Guid? parentId
        +Guid? meetingId
        +string name
    }
    class Document {
        +Guid id
        +Guid ownerId
        +Guid? folderId
        +Guid storedFileId
        +string fileName
    }
    class MeetingDocument {
        +Guid id
        +Guid meetingId
        +Guid storedFileId
        +Guid? documentId
        +DateTimeOffset? removedAt
    }
    class MeetingDocumentAgendaItem {
        +Guid meetingDocumentId
        +Guid agendaItemId
    }
    class VoteDocument {
        +Guid votingSessionId
        +Guid meetingDocumentId
    }
    class DocumentComment {
        +Guid id
        +Guid meetingDocumentId
        +Guid? parentCommentId
        +Guid? authorId
        +Guid? guestInvitationId
        +int? pageNumber
    }
    class DocumentReadConfirmation {
        +Guid id
        +Guid meetingDocumentId
        +Guid? userId
        +Guid? guestInvitationId
    }

    StoredFile "1" <-- "0..*" Document : tham chiếu
    StoredFile "1" <-- "0..*" MeetingDocument : tham chiếu
    Folder "0..1" <-- "0..*" Folder : cha-con (tối đa 5 cấp)
    Folder "0..1" <-- "0..*" Document : chứa
    Document "0..1" <-- "0..*" MeetingDocument : nguồn tuỳ chọn
    MeetingDocument "1" <-- "0..*" MeetingDocumentAgendaItem : gắn Agenda
    MeetingDocument "1" <-- "0..*" VoteDocument : gắn Vote
    MeetingDocument "1" <-- "0..*" DocumentComment : góp ý
    DocumentComment "0..1" <-- "0..*" DocumentComment : trả lời 1 cấp
    MeetingDocument "1" <-- "0..*" DocumentReadConfirmation : xác nhận đọc
```

### 6.3. Giải mã 4 tầng lớp trên Class Diagram (khớp Clean Architecture `ADR-0064`)

| Tầng | Các lớp tiêu biểu trên sơ đồ | Vai trò nghiệp vụ |
|---|---|---|
| **1. Boundary (UI)** | `RoomDocumentsPanel`, màn Kho tài liệu & Trình xem | Hiển thị danh sách tài liệu, phủ watermark khi xem online, theo dõi cuộn tới trang cuối. |
| **2. Control (Web API)** | `DocumentController` (và các endpoint group `PersonalLibraryEndpoints`, `MeetingDocumentEndpoints`, `DocumentCommentEndpoints`, `VoteEndpoints`) | Chỉ nhận HTTP request, uỷ quyền xuống tầng Service, chuyển kết quả thành mã HTTP + `MSGnn`. |
| **3. Policy, Service & Ports (Application)** | `MeetingAccessPolicy` (`canRead`), `StoredFileWriter`, `IMeetingDocumentAttacher`, `OrphanFilePurgeJob`, `IFileStorage` (`read/write/delete`), `IDocumentWatermarker` (`stampAsync`), `IMeetingDocumentRepository`, `IMeetingRepository`, `IGuestSessionRepository` | Toàn bộ luật nghiệp vụ, kiểm tra quyền, điều phối ghi SeaweedFS, đóng dấu watermark, dọn file mồ côi. **Không phụ thuộc trực tiếp vào EF Core hay SeaweedFS** (nhờ các `«interface»` port). |
| **4. Entities (Domain)** | `StoredFile`, `Folder`, `Document`, `MeetingDocument`, `MeetingDocumentAgendaItem`, `VoteDocument`, `DocumentComment`, `DocumentReadConfirmation`, `Meeting`, `AgendaItem`, `User`, `MeetingGuestInvitation` | Mô hình dữ liệu cốt lõi phản ánh đúng bài toán thực tế. |

### 6.4. Bốn quyết định thiết kế dữ liệu "ăn điểm" trên Class Diagram
1. **Tách `StoredFile` khỏi `Document` và `MeetingDocument`:** File vật lý lưu duy nhất 1 lần trên SeaweedFS; Kho cá nhân và Cuộc họp chỉ trỏ `storedFileId`. Nhờ đó xoá ở kho cá nhân không làm hỏng tài liệu họp (`BR-076`), đổi tên ở kho cá nhân không đổi tên trong họp (`UC-40b`), và không tốn dung lượng gấp đôi.
2. **Soft-remove `MeetingDocument.removedAt`:** Khi gỡ tài liệu khỏi cuộc họp, hệ thống chỉ gán `removedAt` thay vì `DELETE` cứng → giữ nguyên bảng `DocumentComment` làm lịch sử kiểm toán (`BR-075`).
3. **Ràng buộc tác giả XOR (`User` vs `MeetingGuestInvitation`):** Cả `DocumentComment` và `DocumentReadConfirmation` đều có 2 khoá ngoại tuỳ chọn `userId`/`authorId` và `guestInvitationId` kèm ràng buộc DB chỉ đúng 1 trong 2 khác `NULL` → hỗ trợ Guest góp ý & xác nhận đọc y hệt thành viên nội bộ mà không cần tạo tài khoản nội bộ giả cho Guest.
4. **Dọn rác bằng `OrphanFilePurgeJob` (`BR-077`):** Khi một `StoredFile` không còn được bất kỳ `Document` hay `MeetingDocument` nào tham chiếu, job chạy nền mới xoá byte trên SeaweedFS và ghi `purgedAt`, trong khi lịch sử & comment vẫn còn nguyên.

---

## 7. 10 câu hỏi phản biện Hội đồng về FE-07

1. **Hội đồng:** *Tại sao các em không dùng chung 1 bảng `Document` mà tách ra `StoredFile`, `Document` và `MeetingDocument`?*
   - **Trả lời:** Để tách **tệp vật lý** khỏi **ngữ cảnh sử dụng**. Một tệp từ Kho cá nhân gắn vào 3 cuộc họp chỉ lưu 1 bản byte trên SeaweedFS; người dùng xoá hoặc đổi tên trong Kho cá nhân không làm mất hay sai lệch hồ sơ cuộc họp đã chốt (`BR-074`, `BR-076`), và khi không còn chỗ nào dùng thì `OrphanFilePurgeJob` tự dọn (`BR-077`).

2. **Hội đồng:** *Tại sao cuộc họp Mật (`Secret`) lại không đóng dấu watermark từ máy chủ mà chỉ phủ watermark trên trình xem?*
   - **Trả lời:** Vì cuộc họp Mật vốn **cấm tải về dưới mọi hình thức (`MSG159`)**. Khi xem trực tuyến, máy chủ trả tệp đã giải mã và trình xem phủ lớp chữ chéo gồm tên, email, thời gian lên mọi loại tệp (PDF/DOCX/XLSX) để mở nhanh, ổn định, không tốn CPU máy chủ đóng dấu lại mỗi lần lật trang; đồng thời **mọi lượt mở xem đều ghi Audit Log** trước khi hiển thị (`ADR-0111`).

3. **Hội đồng:** *Nếu người dùng tải tài liệu họp Thường/Nội bộ mà máy chủ bị lỗi không đóng dấu watermark được thì sao? Có cho tải bản gốc không?*
   - **Trả lời:** **Tuyệt đối không.** Hệ thống từ chối tải và báo `422/MSG487` (*không thể đóng dấu watermark nên không cho tải, vẫn xem trực tuyến được*) để không bao giờ lọt bản sạch ra ngoài (`BR-157`).

4. **Hội đồng:** *Tại sao hỗ trợ `.xlsx` mà lại chặn `.xls` và `.xlsm`?*
   - **Trả lời:** Tiếp thu góp ý Hội đồng 03/12, cơ quan cần bảng dự toán/số liệu nên nhóm mở thêm `.xlsx`. Tuy nhiên hệ thống kiểm tra **cấu trúc thực chất (magic bytes / OPC XML)** chứ không tin đuôi file, và chặn `.xls` cũ cùng mọi file chứa macro (`.xlsm`, `.xlsb`, `.xltx`) để loại nguy cơ mã độc văn phòng và tránh phụ thuộc bộ chuyển đổi định dạng cũ khi xem trên trình duyệt (`ADR-0102`).

5. **Hội đồng:** *Nếu nhân sự nghỉ việc và bị khoá tài khoản, làm sao cơ quan lấy lại tài liệu trong Kho cá nhân của họ mà vẫn đảm bảo bảo mật?*
   - **Trả lời:** Có riêng `UC-37a`: **System Admin** chỉ được xem ở chế độ **chỉ đọc** kho của tài khoản **đã bị vô hiệu hoá** (tài khoản đang hoạt động thì Admin cũng không xem được). Mọi lượt mở thư mục/file đều **ghi Audit Log trước khi trả dữ liệu**, và hệ thống tự động **ẩn toàn bộ file & thư mục thuộc cuộc họp Mật** (`BR-085`).

6. **Hội đồng:** *Tại sao khi user không có quyền xem tài liệu cuộc họp (hoặc Kho cá nhân người khác) hệ thống lại trả `404` (`MSG156` / `MSG175`) thay vì `403`?*
   - **Trả lời:** Để **giấu sự tồn tại của tài nguyên cụ thể**. Nếu trả `403`, kẻ tấn công biết chắc `documentId` hoặc `meetingId` đó có tồn tại trong hệ thống. Nhóm chỉ trả `403` cho endpoint cố định thiếu capability, còn tài nguyên cụ thể luôn trả `404`.

7. **Hội đồng:** *Tại sao `UC-36a` thêm từ Kho cá nhân lại là all-or-nothing, còn upload từ máy tính lại xử lý độc lập từng file?*
   - **Trả lời:** Với Kho cá nhân, dữ liệu đã có sẵn trong DB nên 1 transaction kiểm tra toàn bộ là rất nhanh và tránh trạng thái gắn dở dang. Với upload từ máy tính, mỗi file có dung lượng và định dạng riêng (tối đa 10 file/100 MB); xử lý độc lập từng file giúp nếu 1 file bị hỏng hoặc quá 10 MB thì 9 file hợp lệ còn lại vẫn lên được bình thường, người dùng chỉ cần sửa đúng file lỗi.

8. **Hội đồng:** *Nếu một tài liệu gắn vào 2 Biểu quyết khác nhau trong cùng cuộc họp, cử tri có phải mở đọc và xác nhận 2 lần không?*
   - **Trả lời:** **Không.** Bản ghi `DocumentReadConfirmation` gắn theo cặp `(actor, meetingDocumentId)`, nên xác nhận 1 lần có hiệu lực cho **mọi Vote** trong cùng cuộc họp dùng chung tài liệu đó (`UC-42 POST-2`, `AF-1`), và không thể rút lại.

9. **Hội đồng:** *Nếu người dùng gọi thẳng API `UC-42` để xác nhận đã đọc mà không cuộn xuống trang cuối thì hệ thống có chặn được không?*
   - **Trả lời:** Có 2 lớp chặn: FE chỉ mở nút xác nhận khi đã cuộn tới trang cuối (với XLSX là cuối sheet đang xem), và **BE vẫn kiểm tra lại cờ `lastPageReached`** (thiếu hoặc `false` trả `MSG254`), đồng thời kiểm tra lại toàn bộ điều kiện quyền xem họp, trạng thái `InProgress`, Vote `Open` và danh sách cử tri cố định.

10. **Hội đồng:** *Gỡ tài liệu khỏi cuộc họp (`UC-36c`) rồi thêm lại đúng file đó thì các góp ý cũ có hiện lại không?*
    - **Trả lời:** **Không (`BR-075`).** Lần gỡ chỉ đánh dấu `removed_at` để giữ góp ý cũ làm lịch sử; lần thêm lại tạo một `MeetingDocument` mới hoàn toàn nên luồng góp ý bắt đầu lại từ đầu, tránh lẫn lộn góp ý của bối cảnh cũ vào lần đính kèm mới.

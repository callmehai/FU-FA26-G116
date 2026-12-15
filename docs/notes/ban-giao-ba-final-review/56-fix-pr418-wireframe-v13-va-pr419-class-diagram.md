# Fix PR #418 (wireframe v13) và PR #419 (class diagram) theo review CHANGES REQUESTED

**Ngày:** 20/11/2026 · **Người ghi:** agent (theo review của Hải `callmehai` trên #418, #419).
**Phạm vi:** chỉ là note việc cần làm — **chưa sửa** lên hai nhánh PR. Sửa trực tiếp trên:
- `docs/wireframe-v13-note54` (PR #418 → `main`), và
- `docs/report3-uc51-bo-uc82-fe05-class` (PR #419 → `main`, đang xếp trên PR #417).

> File này đang nằm uncommitted trên nhánh `docs/unit-test` (nhánh của PR #413). **Đừng commit nó vào #413.**
> Khi làm: chép file sang nhánh tương ứng (nội dung §A sang nhánh #418, §B sang nhánh #419),
> hoặc tách thành hai note nếu muốn mỗi PR một note.

Cả hai PR đều CI xanh nhưng còn chặn merge. Số dòng/chuỗi trích dưới đây đọc trên tip hai nhánh ngày 20/11/2026
(`8fc48412` cho #418, `3312e635` cho #419).

## A. PR #418 — `[Wireframe] v13` (`docs/wireframe-v13-note54`)

Chuẩn sửa: UC-64 (chỉ Chủ tọa duyệt), PO bỏ ký số biên bản 14/11/2026 (note 47), PO bỏ Tổng quan cá nhân UC-69
15/11/2026 (note 50/51). Code chuẩn: `frontend/src/features/minutes` (không có panel "Người duyệt" hai người).

### A1. Chặn — màn 12.1 vẫn để Thư ký cùng duyệt (sai UC-64)
- Vị trí: `docs/wireframe/TrustCabinet-wireframe-v13.html`, khối
  `{ no: '12.1', name: 'Soạn biên bản & gửi ký', ucs: 'UC-77 · UC-78 · UC-79 · UC-80' }`.
  Panel "Người duyệt" vẽ cả hai dòng `Trần Quốc Bảo — Chủ tọa` và `Đỗ Hải Yến — Thư ký`, mỗi dòng chip
  `Bắt buộc` (`.map(([n, r]) => ... C('Bắt buộc', 'brand'))`), và panel "Điều kiện gửi duyệt" có dòng
  `Có Chủ tọa và Thư ký là người duyệt`.
- Cách sửa (sửa HTML bằng tay — file HTML là bản gốc theo `docs/wireframe/README.md`):
  1. Panel "Người duyệt": chỉ giữ Chủ tọa, bỏ dòng Thư ký; nhãn "Bắt buộc" giữ cho Chủ tọa hoặc bỏ cả panel
     nếu `MinutesPanel.tsx` không có panel này (review: code không có panel) — đối chiếu code trước khi xóa hẳn.
  2. "Điều kiện gửi duyệt": sửa thành `Có Chủ tọa là người duyệt` (giữ hai điều kiện còn lại: tóm tắt đã công bố,
     mọi biểu quyết đã đóng và có kết luận).
  3. Đổi tên màn `Soạn biên bản & gửi ký` → `Soạn biên bản & gửi duyệt` (cả `name:` và tiêu đề vẽ).
  4. Rà `ucs:` của 12.x: 12.3 đang ghi `UC-82 · UC-83 · UC-93` — UC-93 là ký số đã bỏ, sửa lại theo UC còn hiệu lực.
- Kiểm tra sau sửa: `Select-String "gửi ký|Thư ký.*người duyệt|UC-93" TrustCabinet-wireframe-v13.html` phải trống
  (trừ lịch sử thay đổi có chủ ý).

### A2. Chặn — còn sót luồng ký và niêm phong (PO đã bỏ 14/11)
- Vị trí 1: khối `{ id: 'S17', ... name: 'Biên bản và ký', step: 'Generate Draft Minutes → Submit for Signing →
  Acceptable? → Sign / Revise → All Signed? → Seal', actor: 'Secretary, Chair / người ký', ucs: 'UC-77 → 83 · UC-93' }`,
  kèm notes `Người ký chọn Ký hoặc Yêu cầu sửa. Thư ký sửa thì mọi chữ ký đã có bị huỷ và gửi ký lại từ đầu.`,
  `Đủ chữ ký thì Thư ký Niêm phong; biên bản bị khoá và là hồ sơ chính thức.`
- Vị trí 2 (flowchart): dòng `summary --> minutes[Biên bản] --> sign[Ký / Yêu cầu sửa] --> seal[Niêm phong]`.
- Vị trí 3 (rác miền ký còn lại trong HTML): chuỗi `Quy trình ký và niêm phong biên bản` xuất hiện ở S03/5.1/7.x
  (ví dụ mục nghị sự mẫu `['3', 'Quy trình ký và niêm phong biên bản', ...]`), câu `Tóm tắt đã công bố`/`Nghị quyết`
  đã sửa đúng chỗ nhưng tên mục mẫu vẫn giữ — đổi tên mục mẫu thành việc khác (ví dụ `Quy trình duyệt và ban hành
  biên bản`) để không ai tưởng còn luồng ký.
- Cách sửa: viết lại S17 thành `Generate Draft Minutes → Submit for Approval → Approved? → Issue → Corrective
  (UC-83)`: Thư ký soạn → gửi duyệt → Chủ tọa Duyệt và ban hành / Trả lại (có lý do) → muốn sửa sau ban hành thì
  tạo bản đính chính. Actor: `Secretary, Chair`; ucs bỏ `UC-93`, giữ `UC-77 → UC-83` (trừ UC đã bỏ). Flowchart sửa
  thành `summary --> minutes[Biên bản] --> approve[Duyệt / Trả lại] --> issue[Ban hành] --> corr[Đính chính]`.
- Kiểm tra sau sửa: toàn file không còn các chuỗi `ký số`, `Submit for Signing`, `Seal`, `Niêm phong`,
  `người ký`, `Biên bản chờ tôi ký`, `Ký biên bản` (trừ note lịch sử ghi rõ "đã bỏ").

### A3. Chặn — nhóm FE-14 "Tổng quan cá nhân" đã bỏ (UC-69 bỏ 15/11) vẫn còn
- Vị trí: khối `{ code: 'FE-14', name: 'Tổng quan cá nhân', desc: 'Màn mở đầu sau đăng nhập...' }` với
  `{ no: '14.1', name: 'Tổng quan', ucs: 'UC-84' }` (4 ô đếm, trong đó có `Biên bản chờ tôi ký`) và
  `{ no: '14.2', name: 'Không gian cuộc họp', ucs: 'UC-84' }` (việc chờ có `Ký biên bản`), cộng câu mở đầu
  `Phác thảo lo-fi cho toàn bộ 16 nhóm chức năng (FE-01 → FE-16 ...)`.
- Cách sửa: xóa cả nhóm FE-14 khỏi v13 (v13 là bản đối chiếu web đang chạy — web không còn màn này), hoặc nếu muốn
  giữ tham khảo thì ghi rõ `ngoài phạm vi — UC-69 đã bỏ 15/11/2026, không dựng`. Sửa câu "toàn bộ 16 nhóm" thành
  số nhóm còn hiệu lực và liệt kê nhóm bỏ (FE-14). Đồng thời rà các màn còn nhắc Tổng quan (v13 notes có nhắc
  `14.2` ở changelog v5: `Đổi 8.5, 11.1–11.4, 14.2` — đó là lịch sử bản cũ, giữ nguyên).
- Kiểm tra: `Select-String "14\.1|14\.2|FE-14|UC-69|16 nhóm" TrustCabinet-wireframe-v13.html` chỉ còn dòng lịch sử
  có chủ ý.

### A4. Không chặn — 41 PNG chụp lại từ colormap 8-bit thành RGB, nặng gấp ~4 (+5.3 MB)
- Cách sửa: sau khi sửa HTML và sinh lại ảnh từ script trong `docs/wireframe/_tools/` (không sửa ảnh bằng tay),
  chạy `python scripts/compress_png.py docs/wireframe/screens/*.png` rồi commit ảnh đã nén.
- Kiểm tra: `git ls-tree -r -l` tổng dung lượng `docs/wireframe/screens/` phải giảm tương ứng; ảnh mới vẫn đọc được.

### A5. Không chặn — `docs/wireframe/figma-v13/` thiếu README
- Mọi thư mục dưới `docs/` phải có README (quy tắc repo). Thêm `docs/wireframe/figma-v13/README.md` ngắn:
  plugin của v13 sinh từ HTML nào, dựng lại bằng gì (soi `figma-v12/README.md` nếu có, nếu chưa có thì ghi tối thiểu).

### A6. Không chặn — `docs/wireframe/README.md:25` vẫn ghi "PNG từng màn của v12"
- Bảng "Bản hiện có — v12" và dòng `Ảnh | [screens/] | PNG từng màn của v12` chưa đổi sang v13 sau khi thêm v13.
  Sửa thành v13 (giữ hàng v12 như bản cũ).

### A7. Không chặn — màn 2.1/2.2: note phân trang + tag UC-09 đã bỏ
- `{ no: '2.1', name: 'Người dùng', ucs: 'UC-04 · UC-07 · UC-09' }` và `2.2 ... ucs: 'UC-05 · UC-06 · UC-09'`:
  UC-09 (khóa tài khoản sau nhập sai mật khẩu) đã bỏ 15/11 (note 50) — gỡ `UC-09` khỏi cả hai tag.
- Note 2.1 ghi `Phân trang 20/50/100 phía client` nhưng màn không vẽ thanh phân trang — hoặc vẽ thêm thanh phân trang
  cho khớp note, hoặc sửa note theo UI thật (`MeetingStats.tsx`/danh sách người dùng hiện tại). Đối chiếu code rồi chọn.

## B. PR #419 — `[Docs] Normalise class diagrams FE-04–16` (`docs/report3-uc51-bo-uc82-fe05-class`, xếp trên #417)

Chuẩn sửa: không sửa tay snapshot sinh ra (`Report-3_*.md`, `05-use-case-specifications.md`,
`06-business-rules.md`, `docs/uc-map.html`) — sửa DOCX trong `docs/08-reports/source/` rồi chạy
`python scripts/sync_reports.py --source <docx> --report 3`. Không đẩy Drive khi chưa được yêu cầu.

### B1. Chặn — PNG xuất RGB không nén, +10.4 MB (4.1 → 14.5 MB)
- Bằng chứng (byte, `git ls-tree -r -l` trên nhánh #419): `feature-07-…drawio.png` 2.096.807 (~2,1 MB),
  FE-04 1.013.333, FE-09 1.038.434, FE-10 1.138.430 (~1 MB mỗi cái); 7 file `14-uc-diagram/uc-*.png` lớn gấp 2–3
  (ví dụ `uc-secretary.png` 767.783). Tiêu đề PR là FE-04–16 nhưng FE-01/02/03 cũng bị xuất lại.
- Cách sửa: chạy `python scripts/compress_png.py` (palette) cho toàn bộ PNG của PR, và chỉ giữ PNG của diagram
  thật sự đổi — revert các PNG FE-01/02/03 (và mọi PNG không đổi nội dung) về bản `main`.
- Kiểm tra: tổng tăng thêm < ~1 MB sau nén; `git diff --stat` không còn file `.drawio.png` của FE-01/02/03.

### B2. Chặn — UC-51 "retired" tự mâu thuẫn
- Bằng chứng: `05-use-case-specifications.md:1582` tiêu đề `UC-51 – Publish Meeting Summary (retired)` nhưng thân vẫn
  `Placeholder only – detailed Use Case Specification will be added later.`; bảng UC Report 3 dòng 789 vẫn
  `will be elaborated…`.
- Cách sửa: sửa trong DOCX (ghi bỏ/retired, tạm giữ số, ghi rõ "sau đánh số lại", lý do: UC-50 duyệt xong là mọi người
  đọc được rồi — khớp Q1 note 55), rồi `sync_reports.py --report 3`, rà `git diff` cả spec + inventory + Report 3.
- Note 55 bổ sung (review yêu cầu): ghi thêm **ai chốt bỏ UC-51** (ngày PO duyệt hoặc ticket Jira — hiện note chỉ ghi
  "đã chốt với nhau"). Không có thì hỏi Hải/PO trước khi merge.

### B3. Chặn — số BR ghi chú cuộc họp lệch giữa Report 3 và contract
- Gốc lệch: DOCX Report 3 đã lấy số BR chính thức (BR-397–403, BR-459, BR-461), còn
  `docs/03-api/19-ghi-chu-cuoc-hop.md` và catalogue vẫn giữ số tạm BR-395–403 với nghĩa khác.
- Đối chiếu nghĩa (Report 3 `06-business-rules.md` trên nhánh #419 là chuẩn):
  | Contract đang ghi | Nghĩa đang dùng trong contract | Số chính thức (Report 3) |
  |---|---|---|
  | BR-396 "Ghi chú được ghi khi InProgress/Ended…" (dòng ~20) | mốc khóa ghi chú | **BR-398** |
  | BR-397 "`currentAgendaItemId` mục Chủ tọa đang InProgress" (dòng ~38) | ghi chú bám theo mục | **BR-399** |
  | BR-398 "mỗi Thư ký tối đa một ghi chú mỗi mục + một chung" (dòng ~48) | 1 note/mục | **BR-400** |
  | BR-399 "hai nơi cùng mở không ghi đè" (dòng ~55) | chống ghi đè bản cũ | **BR-401** |
  | BR-400 "tối đa 20.000 ký tự" (dòng ~56) | độ dài | **BR-403** |
  | BR-401 "dấu đầu dòng Ý kiến/Kết luận/Nhiệm vụ" (dòng ~57) | đánh dấu dòng | **BR-459** |
  | BR-402 "ghi chú vào bản nháp biên bản" (§ Ghi chú vào bản nháp) | gộp vào biên bản | **BR-402** (trùng số — giữ nguyên) |
  | BR-403 "nháp trên máy localStorage/sessionStorage" (dòng ~40, ~124) | nháp offline | **BR-461** |
  | Catalogue `MSG417` trích "(EX-2, BR-396)" với nghĩa "chỉ ghi khi … chưa tạo nháp" | mốc khóa ghi chú | **BR-398** |
  | Catalogue `MSG418` trích "(EX-3, BR-399)" | bản cũ | **BR-401** |
  | Catalogue `MSG419` trích "(EX-4, BR-400)" | độ dài | **BR-403** |
  | Contract `MSG423`/AF-3 trích "(BR-403)" | mất mạng | **BR-461** |
- Cách sửa (chọn một, làm thống nhất cả contract + catalogue + note 55):
  1. Đánh lại toàn bộ tham chiếu trong `19-ghi-chu-cuoc-hop.md` (các dòng 20, 38, 40, 48, 55, 56, 57, 124 theo review)
     và catalogue `MSG417/418/419/423` sang số chính thức; **hoặc**
  2. Giữ số tạm trong contract nhưng thêm bảng đối chiếu tạm→chính thức vào note 55 (review gợi ý).
  Khuyến nghị cách 1 — contract là tài liệu ký với FE/tester, để hai hệ số song song dễ sai tiếp.
- Kiểm tra: `Select-String "BR-39[567]|BR-40[01]|BR-403" docs/03-api/19-ghi-chu-cuoc-hop.md` trống;
  catalogue không còn BR-396 với nghĩa ghi chú; `MessageCodeCatalogueTests` xanh (đã xanh, giữ xanh).

### B4. Không chặn — class FE-16 sai entity thật
- `CalendarShare` trong diagram ghi `requesterId`/`ownerId`; entity thật là `OwnerId`, `ViewerId`, `InitiatedBy`,
  `Level`, `StartDate`/`EndDate` (+ yêu cầu đổi đang chờ). README diagram ghi "UC-84, UC-85" nhưng chưa có gì cho
  UC-85a–c.
- Cách sửa: sửa `.drawio` theo entity thật (giữ ID cell, chỉ sửa thuộc tính — tuân thủ DRAWIO_EDITING_RULES),
  bổ sung UC-85a–c hoặc sửa README thành "UC-84" nếu chưa vẽ.

### B5. Không chặn — class FE-12 thiếu `revisionNumber`, `supersedesId`
- Luồng đính chính UC-83 cần hai trường này trên `MeetingMinutes`. Thêm vào diagram cho khớp entity/code.

### B6. Không chặn — FE-05 vẽ `MeetingRepository` và `MinutesRepository` mỗi cái hai lần
- Gộp mỗi repository còn một box, gom edge.

### B7. Không chặn — `docs/07-classdiagram/README.md:31` vẫn ghi "FE-08, FE-12, FE-14 và FE-15 chưa có class diagram"
- PR này đã vẽ FE-08, FE-12, FE-15 (FE-14 bỏ theo UC-69). Cập nhật dòng này + bảng UC (xem B4).

### B8. Không chặn — note 55: thiếu trong README + dòng trạng thái mâu thuẫn
- `docs/notes/ban-giao-ba-final-review/README.md` chưa có hàng note 55 — thêm hàng theo mẫu:
  `| 55 | [Bỏ UC-51, UC-82 vào FE-05, class](55-report3-uc51-bo-uc82-fe05-class-ba-final-review.md) | SCRUM-30, SCRUM-37 (PR #419, xếp trên #417) | … |`.
- Cuối note 55: dòng trạng thái ghi "chưa sửa DOCX/diagram … uncommitted" trong khi mọi checkbox §3 đã tích —
  sửa cho khớp thực tế (nếu đã sửa xong thì ghi đã xong + SHA kiểm chứng; nếu chưa thì bỏ tích).
- Khi tạo note này (56): thêm luôn hàng note 56 vào README trên nhánh làm việc, ví dụ:
  `| 56 | [Fix #418 v13 + #419 class theo review](56-fix-pr418-wireframe-v13-va-pr419-class-diagram.md) | PR #418, #419 | 3 chặn + 4 phụ (#418), 3 chặn + 6 phụ (#419) — note việc, chưa sửa |`.

### B9. Không chặn — `scripts/export_class_diagram_png.sh` mặc định đường dẫn draw.io của Windows, gọi `python` + PIL
- Thêm vào `README.md` của class diagram (hoặc đầu script): yêu cầu môi trường (draw.io CLI path, Python + Pillow),
  ví dụ lệnh đã dùng trong PR (`--disable-gpu --disable-software-rasterizer`, scale 1.2 vì scale 2 bị cắt).

## Thứ tự làm đề xuất
1. #419 trước phần DOCX (B2: UC-51) vì `sync_reports.py` đụng nhiều file nhất — xong thì `git diff` gọn mới làm tiếp.
2. B3 (BR ghi chú) ngay sau, vì đụng contract + catalogue mà tester đang đọc.
3. B1 (nén + revert PNG thừa) cuối cùng, để diff ảnh không lẫn với diff chữ.
4. #418 (A1–A3) làm trên nhánh #418 độc lập — sửa HTML xong mới sinh plugin/ảnh rồi nén (A4).
5. Nhờ Hải re-review cả hai PR; review đang `CHANGES_REQUESTED` nên merge bị chặn tới khi Hải duyệt lại.
6. Jira: hai PR docs này không gắn ticket SCRUM riêng trong mô tả — khi PR lên `main`, comment kết quả vào các ticket
   liên quan (biên bản: SCRUM-32/33; UC-69/UC-09: SCRUM-207; ghi chú: SCRUM-30; ký số đã bỏ: SCRUM-37) và hỏi Hải nếu thiếu.

## Lệnh kiểm tra nhanh trước khi đẩy (chạy trên từng nhánh)
```powershell
# #418: không còn sót ký/niêm phong/FE-14
Select-String -Path docs/wireframe/TrustCabinet-wireframe-v13.html -Pattern "gửi ký|Niêm phong|người ký|Submit for Signing|UC-93|Biên bản chờ tôi ký|FE-14|UC-69" | Select-Object LineNumber,Line
python scripts/compress_png.py docs/wireframe/screens/*.png
# #419: BR tạm không còn trong contract; PNG đã nén
Select-String -Path docs/03-api/19-ghi-chu-cuoc-hop.md -Pattern "BR-39[567]|BR-40[01]|BR-403[^0-9]"
dotnet test TrustCabinet.sln   # catalogue + kiến trúc (giữ xanh như hiện tại)
```

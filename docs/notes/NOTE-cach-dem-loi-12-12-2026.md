# Cách đếm lỗi trong Report 2 và Report 7 (chốt 12/12/2026)

Số lỗi ở Report 2 §I.5, Report 7 Chương 2 §1 và Chương 5 §1.2, §1.3 lấy từ bảng dưới. Muốn cập nhật thì sửa
bảng này trước, rồi sửa các chỗ đó cùng lúc.

## Quy tắc

- Mỗi lỗi đếm **một lần**, ở mức phát hiện ra nó. Nhiều case Failed vì cùng một nguyên nhân là một lỗi.
- **Review**: ý người review yêu cầu sửa ngay trong PR, ở review `CHANGES_REQUESTED` (tính cả một review sau đó bị
  dismiss), cộng lỗi trên Jira tìm ra khi đọc code. Không đếm: góp ý không chặn, rebase và conflict, phạm vi hay
  mô tả PR, ý cũ được nhắc lại ở lần review sau.
- **System test** gồm cả lỗi nhóm gặp khi dùng thử hệ thống đang chạy.
- Không đếm: ticket gom (SCRUM-223, 224), tính năng và cải tiến, tài liệu chờ BA Final Review (SCRUM-207), góp ý của
  thầy và hội đồng, SCRUM-293 (test so xuống dòng trên Windows) và SCRUM-294 đến 298 (QA giả lập lỗi, test vẫn đạt
  trên bản gốc).

## Kết quả

| Mức | Số lỗi | Gồm |
|---|---|---|
| Review | 167 | 158 ý trong review PR (bảng cuối) và 9 ticket: SCRUM-61, 130, 131, 132, 133, 134, 210, 211, 212 |
| Unit test | 2 | SCRUM-213, 284 |
| Integration test | 11 | SCRUM-65, 66, 67, 105, 147, 148, 149, 150, 151, 281; case `REC_FT02` |
| System test | 49 | SCRUM-215 (`TC-SEC-009`), 283, và 225 đến 271 (47 lỗi báo ở kênh note-báo-lỗi) |
| Acceptance test | 1 | Toast mic phòng hiện lúc mới vào trang, sửa trong ngày 09/12 |
| **Tổng** | **230** | Không còn lỗi mở (SCRUM-215 đóng ngày 14/12). `REC_FT02` đạt lại ở Round 3 ngày 11/12 |

| Sản phẩm | Review | UT | IT | ST | AT | Tổng |
|---|---|---|---|---|---|---|
| Phần mềm | 30 | 2 | 11 | 49 | 1 | 93 |
| Report 1 | 1 | | | | | 1 |
| Report 2 | 1 | | | | | 1 |
| SRS (UC, BR, wireframe, sơ đồ use case) | 80 | | | | | 80 |
| SDS (ERD, class, sequence, API) | 11 | | | | | 11 |
| Tài liệu test | 37 | | | | | 37 |
| Report 7 | 7 | | | | | 7 |

Trong 9 ticket review, SCRUM-130 (dữ liệu cá nhân trong Report 1) thuộc Report 1, 8 ticket còn lại thuộc phần mềm.

Code của SCRUM-281 và SCRUM-284 đã sửa và đã vào `app`, nhưng ticket chưa chuyển Done.

## Số cũ

Report 2 trước đây ghi Review 142, UT 1, IT 9, ST 1 (tính đến 24/11/2026); Chương 5 ghi 6, 0, 7, 4, 1. Hai bảng đếm từ cùng
các ticket nhưng xếp mức khác nhau, và đều thiếu SCRUM-225 đến 271. Con số 137 ý review trong 142 không có danh sách
kèm theo nên không dựng lại được; bảng dưới thay cho nó.

## Ý review theo từng lần

| Ngày (UTC) | PR | Số ý phải sửa |
|---|---|---|
| 21/10 | #92 | Phần mềm 2 |
| 29/10 | #190 | Phần mềm 2 |
| 29/10 | #146 | Phần mềm 1, SDS 3 |
| 01/11 | #211 | Tài liệu test 3 |
| 02/11 | #221 | SRS 2, SDS 1 |
| 03/11 | #237 | SRS 4, SDS 3 |
| 03/11 | #238 | SRS 1, Phần mềm 1 |
| 03/11 | #254 | SRS 1, SDS 1 |
| 04/11 | #259 | SRS 1 |
| 07/11 | #268 | Report 2 1 |
| 07/11 | #271 | SRS 1 |
| 07/11 | #267 | Phần mềm 1 |
| 07/11 | #275 | SRS 3 |
| 07/11 | #271 | SRS 1 |
| 07/11 | #281 | Phần mềm 4 |
| 08/11 | #279 | SRS 7 |
| 08/11 | #282 | SRS 5 |
| 09/11 | #295 | SDS 1 |
| 09/11 | #291 | SDS 1 |
| 09/11 | #297 | 0 (chỉ rebase, phạm vi PR, hoặc nhắc lại ý cũ) |
| 09/11 | #295 | SRS 1 |
| 10/11 | #310 | SRS 1, Phần mềm 1 |
| 10/11 | #315 | Phần mềm 1 |
| 10/11 | #308 | 0 (chỉ rebase, phạm vi PR, hoặc nhắc lại ý cũ) |
| 10/11 | #302 | Phần mềm 1 |
| 11/11 | #319 | Phần mềm 2 |
| 11/11 | #321 | SRS 2 |
| 11/11 | #322 | SRS 3 |
| 15/11 | #367 | SRS 2 |
| 19/11 | #418 | SRS 3 |
| 19/11 | #419 | SRS 2, SDS 1 |
| 19/11 | #404 | Tài liệu test 2 |
| 19/11 | #413 | Tài liệu test 3 |
| 20/11 | #418 | SRS 1 |
| 20/11 | #413 | Tài liệu test 1 |
| 22/11 | #478 | SRS 1 |
| 23/11 | #490 | SRS 5 |
| 23/11 | #500 | SRS 4 |
| 23/11 | #490 | SRS 2 |
| 23/11 | #507 | Tài liệu test 3 |
| 23/11 | #477 | Tài liệu test 5 |
| 23/11 | #509 | SRS 2 |
| 24/11 | #477 | Tài liệu test 3 |
| 24/11 | #524 | SRS 4 |
| 24/11 | #524 | SRS 6 |
| 24/11 | #477 | Tài liệu test 6 |
| 24/11 | #524 | SRS 3 |
| 24/11 | #507 | Tài liệu test 5 |
| 24/11 | #477 | Tài liệu test 2 |
| 24/11 | #524 | Phần mềm 2 |
| 24/11 | #531 | SRS 3 |
| 24/11 | #535 | 0 (chỉ rebase, phạm vi PR, hoặc nhắc lại ý cũ) |
| 24/11 | #477 | Tài liệu test 1 |
| 24/11 | #537 | SRS 1 |
| 25/11 | #507 | 0 (chỉ rebase, phạm vi PR, hoặc nhắc lại ý cũ) |
| 25/11 | #544 | SRS 6 |
| 25/11 | #507 | 0 (chỉ rebase, phạm vi PR, hoặc nhắc lại ý cũ) |
| 25/11 | #544 | SRS 1 |
| 25/11 | #507 | 0 (chỉ rebase, phạm vi PR, hoặc nhắc lại ý cũ) |
| 25/11 | #547 | SRS 1 |
| 07/12 | #617 | Tài liệu test 3 |
| 09/12 | #626 | Report 7 7 |
| 12/12 | #631 | Phần mềm 4 |

# Sequence Authentication — UC-04

UC-04 có một sequence đầu-cuối: [source](UC04_AccessMeetingViaGuestInvitation.txt) / [PNG](UC04_AccessMeetingViaGuestInvitation.png). Luồng gồm kiểm tra lời mời, cấp mã tới email được mời, xác minh/tiêu thụ mã, nhập thông tin hiển thị tự khai và vào đúng Meeting; ALT-1 mở lại session đã xác minh mà không cần mã mới.

Đây là ngoại lệ có chủ đích cho convention một Actor → Boundary request: UC-04 mô tả trọn use case qua nhiều tương tác Guest trong cùng luồng. UC-31 chỉ xử lý phản hồi lời mời sau UC-04. Quyền Guest theo [ADR-0016](../../05-decisions/0016-khach-tham-gia-nhu-thanh-vien.md).

Xuất ảnh: `node scripts/export-diagrams.js UC04_` từ repository root. As-built theo SCRUM-116 (cập nhật 13/11/2026 sau E2E Khách): phiên Khách được lập ở bước xác minh mã cùng dòng audit `guest.verified`, lưu hồ sơ chỉ ghi tên tự khai lên lời mời, và AF-3 Thoát kết thúc đúng phiên đang dùng. Lifeline Repository giữ theo convention của thư mục; code dùng thẳng `TrustCabinetDbContext`.

**09/12/2026 — UC-03 Sign Out** ([source](UC03_SignOut.txt) / [PNG](UC03_SignOut.png)): đăng xuất gọi server — `:Auth Controller` → `:Authentication Service` → `:Refresh Token Store` thu hồi refresh token rồi mới về trang đăng nhập; không gọi được server thì báo `MSG06` (EX-1) và giữ phiên. Trước đó sequence chỉ có trang tự chuyển hướng.

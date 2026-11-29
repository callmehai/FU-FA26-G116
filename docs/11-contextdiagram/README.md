# Context Diagram

Thư mục chứa context diagram của TrustCabinet ở dạng draw.io có thể chỉnh sửa và PNG để xem nhanh.

- [trustcabinet-context.drawio](trustcabinet-context.drawio) — source editable.
- [trustcabinet-context.drawio.png](trustcabinet-context.drawio.png) — ảnh xuất từ source.

Ngày 25/11/2026 bỏ ô *File Storage* (trước là Cloudflare R2) và hai luồng tệp: kho SeaweedFS chạy trên chính server
`app` (ADR-0084) nên nằm trong ranh giới hệ thống; nó được vẽ ở [sơ đồ kiến trúc](../16-architecture-diagram/README.md).

Cũng ngày 25/11/2026, luồng dữ liệu bám theo quyền của vai trò hệ thống (`ReferenceData.cs`): Approver và System Admin đều giữ quyền tạo cuộc họp nên có thêm *Meeting setup & approval data* (vào) và *Meeting status & approval results* (ra); System Admin thu giọng mẫu hộ nên có *Voice samples & consent data* / *Voice sample status*; bỏ *Meeting documents* khỏi Member vì chỉ Chủ trì và Thư ký tải tài liệu cuộc họp. Nhãn luồng luôn là danh từ chỉ dữ liệu, không phải động từ.

Ngày 26/11/2026 bỏ ô *AI drafting service* và hai luồng của nó (review Report 3 của KhanhPG): dự thảo AI viết bằng mô hình ngôn ngữ của nhóm, trong ranh giới hệ thống; chỉ còn hai dịch vụ ngoài là OAuth Provider và Resend Email. Cùng ngày dàn lại actor cho đều hai bên: Secretary sang cột phải dưới Resend Email, Guest xuống đáy cạnh Participant, Chair hạ thấp cách Approver; luồng và nhãn không đổi.

Ngày 27/11/2026 dàn lại đường kẻ, actor và luồng giữ nguyên: actor bao quanh hình tròn (Member trên, Secretary
dưới, Chair trái, OAuth Provider và Resend Email phải, Approver, System Admin, Participant, Guest ở bốn góc). Mỗi actor
đúng một luồng ra, một luồng vào, vẽ thành một cặp đường song song cách nhau 80 px; các đường cắm vào hình tròn cũng
cách đều 80 px, không đường nào cắt nhau. Guest chuyển từ cạnh Participant sang góc dưới phải.

Ngày 29/11/2026 bổ sung luồng biên bản. TrustCabinet gửi yêu cầu duyệt và bản dự thảo cho Chair. Chair gửi lại
quyết định duyệt hoặc lý do trả lại. Participant nhận biên bản đã ban hành. Hình 1 trong Report 3 và slide 27
của bộ trình bày dùng cùng bản xuất PNG.

Khi chỉnh sửa, giữ ranh giới hệ thống và các hệ thống/actor bên ngoài đúng theo tài liệu kiến trúc;
cập nhật PNG sau khi sửa source. Dùng [quy tắc chỉnh draw.io](../../DRAWIO_EDITING_RULES.md) và
[drawio-skill](../../.agents/skills/drawio-skill/SKILL.md) của repository.

# System prompt (lời dặn AI) — ADR-0115

**Trạng thái:** BE và FE đã triển khai 21/12/2026 · Quyết định: [ADR-0115](../05-decisions/0115-quan-tri-sua-loi-dan-ai.md).

Quản trị xem bốn lời dặn mà dự thảo biên bản AI gửi cho model và sửa câu chữ. Dự thảo tạo sau khi lưu dùng lời dặn mới;
dự thảo đang viết giữ lời dặn lúc bắt đầu. Từ điển tên riêng, nhãn người nói chưa biết tên và quy tắc viết một đoạn văn
do code tự thêm, không sửa ở đây.

## Quyền

Cả ba endpoint nằm sau `RequireAdminUsers()`:

| Trường hợp | Kết quả |
|---|---|
| Chưa đăng nhập | `401` |
| Vai trò không có `AdminUsers` | `403`, không mã |
| Route giao diện `/mgmt/admin/ai-prompts` thiếu quyền | FE hiện `404` như mọi route bị hạn chế |

## Khoá

| `key` | Tên trên màn hình | Gửi khi |
|---|---|---|
| `rules` | Quy tắc chung | Mọi lần gọi AI, làm lời dặn hệ thống |
| `part` | Tóm tắt từng nội dung | Viết mục II cho từng nội dung chương trình |
| `merge` | Gộp các đoạn | Gộp các đoạn tóm tắt của một nội dung dài |
| `overview` | Mục tiêu, kết luận, nhiệm vụ | Viết mục I và III; phải giữ ba nhãn `MỤC TIÊU:`, `KẾT LUẬN:`, `NHIỆM VỤ:` |

Khoá khác trả `404`.

## `GET /api/ai-prompts`

`200`:

```json
{
  "items": [
    {
      "key": "rules",
      "title": "Quy tắc chung",
      "description": "Gửi kèm mọi lần gọi AI. …",
      "text": "Bạn là thư ký …",
      "defaultText": "Bạn là thư ký …",
      "isCustom": false,
      "updatedAt": null,
      "updatedBy": null
    }
  ]
}
```

Luôn đủ bốn mục, theo thứ tự trong bảng khoá. `isCustom` là `true` khi quản trị đã sửa; khi đó `updatedAt` và
`updatedBy` (họ tên người lưu cuối, `null` nếu tài khoản đã bị xoá) có giá trị.

## `PUT /api/ai-prompts/{key}`

Body `{ "text": "…" }`. Khoảng trắng hai đầu bị bỏ. Lưu đúng câu chữ đang dùng thì không đổi gì, không ghi nhật ký.

| Kết quả | Mã | Body |
|---|---|---|
| `200` | `MSG492` | `{ code, message, prompt }`, `prompt` cùng dạng một mục của danh sách |
| `400` | `MSG493` | `{ code, message, errors: { text } }`: để trống, dài quá 8000 ký tự, hoặc `overview` thiếu nhãn |
| `404` | — | Khoá không có |
| `500` | `MSG494` | Không lưu được |

Ghi nhật ký `ai_prompt.updated`, đối tượng `AiPrompt`, chi tiết gồm `key`, `title`, `before`, `after`.

## `DELETE /api/ai-prompts/{key}`

Đưa lời dặn về bản mặc định của hệ thống (xoá dòng đã sửa). Lời dặn đang là mặc định thì không đổi gì.

| Kết quả | Mã | Body |
|---|---|---|
| `200` | `MSG495` | `{ code, message, prompt }` |
| `404` | — | Khoá không có |
| `500` | `MSG494` | Không lưu được |

Ghi nhật ký `ai_prompt.reset`, chi tiết như trên (`after` là bản mặc định).

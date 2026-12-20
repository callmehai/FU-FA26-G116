# ADR-0114: Sửa tên riêng nghe sai trước khi AI viết dự thảo; thêm từ khoá ưu tiên cho tên công nghệ

- **Trạng thái:** Đề xuất — Hải 20/12/2026
- **Ngày:** 2026-12-20
- **Người quyết định:** Hải
- **Thêm vào:** [ADR-0054](0054-ai-du-thao-bien-ban-chay-tai-cho.md) (dự thảo AI) và danh sách từ khoá ưu tiên của speech worker
  ([README worker, "Từ khoá ưu tiên"](../../workers/speech/README.md#từ-khoá-ưu-tiên-hotwords)).

## Bối cảnh

Buổi tập thuyết trình 20/12/2026 (37 phút, mic phòng) ra dự thảo có "ChatKinet", "công ty Chất Shop", "EKBS", "BK",
"FPCO web", "GET 19", "Gra" thay cho TrustCabinet, TrustSoft, eCabinet, BKAV, ASP.NET Core, React 19, Jira. Lỗi nằm ở bước
nhận dạng giọng nói: Gipformer nghe các tên này thành âm tiết tiếng Việt ("chất", "trước shop", "ghét mười chín"), rồi AI
viết dự thảo chép theo.

Đo lại trên chính bản ghi đó (bốn đoạn, 17 phút), thêm các tên này vào danh sách từ khoá ưu tiên:

| Từ | Danh sách cũ | Danh sách mới, mức 1.0 | Tên riêng cộng mức 4 |
|---|---|---|---|
| Giá "12 triệu 480 nghìn" | "mười hai triệu bốn bốn trăm tám mươi nghìn" | đúng | đúng |
| unit, GitHub Actions, Redis | "uni", "ít … acion", "revie tán" | "unit", "gith action", "redis" | như mức 1.0 |
| TrustCabinet, TrustSoft, React 19 | sai | không đổi | chỉ ra chữ cụt ("TRUST"), "REACT" chen vào chỗ không ai nói |
| BKAV eCabinet | "BK" | không đổi | "BKAV EPINET", "BK VIỆN ECONF" |

Model không có token cho các từ tiếng Anh này, phải ghép từng chữ cái; âm tiết Việt nghe ra quá rõ nên cộng điểm không kéo
được, cộng mạnh thì hỏng chỗ khác.

## Quyết định

1. **Từ điển tên riêng trong lời dặn AI.** Mọi lượt gọi AI viết dự thảo mang thêm một quy tắc: danh sách tên riêng của cơ
   quan và các cách máy nghe sai ("TrustCabinet: nghe sai thành Chất Kinet, Chất Camb, Trớt Ebinet…"), kèm lệnh chỉ sửa khi
   lời thoại có cách viết giống, không thêm tên nào lời thoại không nhắc tới. Danh sách nằm trong code
   (`SummaryWriter.Glossary`), như danh sách từ khoá của speech worker; trang "Hồ sơ đầu vào AI" hiện nó cùng các quy tắc khác.
2. **Thay thẳng những cách nghe sai không trùng từ thường**, trong bản lời thoại đưa cho AI (`MisheardNames`, chạy sau khi
   đổi số đọc thành chữ số): "Chất Kinet", "Trớt Ebinet" → TrustCabinet; "trước shop", "chất shop" → TrustSoft; "EKBS" →
   eCabinet; "FPCO" → ASP.NET Core; "GET 19" → React 19; "POS rebit", "Progest" → PostgreSQL… Chỉ thay cả cụm, nguyên
   từ ("Revie" không đụng "review", "chất" và "trước" đứng một mình không đụng). Cách nghe sai cũng là từ hay chữ viết tắt
   thường ("BK", "VS", "Postit") để lại cho từ điển ở mục 1.
3. **Câu chuyển lời giữa hai người trình bày không phải câu giao việc.** "Phần tiếp theo là phần thiết kế hệ thống của bạn
   Huy phụ trách." có chữ "phụ trách" nên cả 7B lẫn 35B đều ghi thành việc "Thiết kế hệ thống — Nguyễn Quang Huy". Câu có
   "phần tiếp theo", "tiếp theo là phần", "sau đây là phần", "chuyển sang phần", "xin mời", "nhường lời"… không còn được
   coi là giao việc, trừ khi câu đó nói cả hạn ("trước thứ Sáu", "chậm nhất"…).
4. **Câu trả lời bị cắt vì hết token không còn được nhận như câu trả lời đủ.** Ở bước gộp các đoạn tóm tắt của một
   phần dài, 35B viết khoảng 1.700 chữ dù được dặn tối đa 350, chạm giới hạn 2048 token và bị cắt; code trước đây chỉ báo
   lỗi khi câu trả lời rỗng nên dự thảo cuộc 29/11 15:00 dừng sau luồng đầu tiên mà không ai biết. Nay máy AI trả
   `finish_reason: "length"` thì: bước gộp dùng lại các đoạn tóm tắt nguyên vẹn, nối theo thứ tự (không chương trình thì
   đánh số lại các vấn đề); bước khác giữ đến câu trọn vẹn cuối cùng. Trang "Hồ sơ đầu vào AI" ghi bước đó "câu trả lời
   quá dài, bị cắt". Không nâng giới hạn 2048: con 7B chạy Ollama trên laptop, lời thoại đưa vào cộng câu trả lời dài hơn
   có thể vượt cửa sổ ngữ cảnh của nó.
5. **Thêm từ khoá ưu tiên** cho tên công nghệ và hai mức giá đã đo ở trên, giữ mức cộng 1.0. Lời thoại lưu trong hệ thống
   vẫn giữ chữ máy nghe; chỉ dự thảo được sửa tên.

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Vì sao không chọn |
|---|---|---|---|
| Chỉ dùng từ khoá ưu tiên | Lời thoại cũng đúng | Đo ra không sửa được tên riêng | Không giải quyết lỗi chính |
| Chỉ dùng từ điển trong lời dặn | Không thay nhầm câu nào | Con 7B server đang chạy chép nguyên "Trớt Ebinet", "Trước shop", "EKBS", "GET 19" vào dự thảo | Không đủ với 7B; giữ làm lớp thứ hai |
| Thay chữ thẳng trong lời thoại đã lưu | Màn hình lời thoại cũng đúng | "chất", "trước" là từ thường; sửa dữ liệu gốc thì không còn biết máy nghe gì | Chỉ thay trong bản đưa cho AI, và chỉ cả cụm |
| Cho Thư ký tự nhập từ điển trên màn hình | Cơ quan khác tự thêm tên | Thêm bảng, màn hình, quyền | Một tổ chức (ADR-0004); để sau nếu cần |

## Hệ quả

- Thử trên cả buổi 20/12 với qwen4-35b-a3b: có từ điển, phần tóm tắt viết đúng TrustCabinet, TrustSoft, SEP490-G116, BKAV
  eCabinet, ASP.NET Core, React 19, TypeScript, LiveKit, AWS; không có từ điển, nó viết "ChatKinet", "ChatShop", "eKBS" và
  tự thêm "Golang, Vue.js".
- Cùng buổi đó với qwen2.5:7b-instruct (con server đang chạy): chỉ có từ điển, dự thảo vẫn chép nguyên "Trớt Ebinet",
  "Trước shop", "EKBS", "GET 19"; thêm bước thay thẳng ở mục 2, dự thảo viết đúng TrustCabinet, TrustSoft, BKAV eCabinet,
  ASP.NET Core, React 19, PostgreSQL 17, Redis, GitHub Actions.
- Danh sách từ khoá mới không làm hỏng lời nói thường: trên VIVOS (760 câu) WER 4,7%, CER 2,8%, như danh sách cũ.
- Lời dặn dài thêm khoảng 20 dòng ở mọi lượt gọi.
- Đổi tên sản phẩm hoặc thêm tên mới thì sửa hai danh sách trong code (`SummaryWriter.Glossary`, `MisheardNames`).

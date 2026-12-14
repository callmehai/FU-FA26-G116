# 17 · Quy trình sử dụng AI trong phát triển phần mềm

Tài liệu hóa cách nhóm **SEP490-G116** đưa AI coding assistant (Claude Code, Codex) vào vòng đời phát triển **TrustCabinet** một cách có kiểm soát: phân vai rõ giữa con người và AI, chuẩn đầu vào requirement, bộ skill/subagent/prompt mẫu, và hệ thống bằng chứng kiểm chứng (*verification*) thật trên Jira, GitHub PR, CI và QA.

Tài liệu được lập theo nhận xét của Hội đồng Review cấp Khoa/Bộ môn (`XuanDT10`, `2026-12-03`, Edunext — `SCRUM-288`), đồng bộ với [Report 2 – Project Management Plan](../08-reports/Report-2_Project_Management_Plan.md) (`SCRUM-289`), và dùng làm phụ lục cho Report cũng như slide bảo vệ (`SCRUM-216`).

## Mục lục

| Tệp | Nội dung |
|---|---|
| [AI_Development_Workflow.docx](AI_Development_Workflow.docx) | Bản DOCX tiếng Anh cho hội đồng, cùng mẫu bìa, footer và mục lục với Report 2: tự chứa (không trỏ sang tài liệu khác), số liệu đo tại commit `65a059e6`, link thẳng tới PR, ticket Jira và CI làm bằng chứng. Bản PDF: [AI_Development_Workflow.pdf](../08-reports/pdf/AI_Development_Workflow.pdf), xuất lại mỗi khi sửa DOCX. Sửa trực tiếp trong Word; nội dung bám theo `01-quy-trinh-su-dung-ai.md`. Bản phát hành trên Drive (thư mục SEP490-G116 › Docs): [AI_Development_Workflow.docx](https://drive.google.com/file/d/1SMP6Brd5UbL4j7IqHD3QL457NWB_Jee5/view) — repo là nguồn, sửa ở đây rồi đẩy bằng `python scripts/push_reports.py ai-workflow --confirm` (giữ nguyên file ID; `--check` để so) |
| [01-quy-trinh-su-dung-ai.md](01-quy-trinh-su-dung-ai.md) | Quy trình 8 bước bám theo [DEVELOPMENT_WORKFLOW.md](../DEVELOPMENT_WORKFLOW.md), bảng phân vai Người–AI, bộ tài liệu requirement đầu vào, 12 skills, 4 subagents, 4 prompt mẫu và 3 case study bằng chứng thật |
| [ai-workflow.drawio](ai-workflow.drawio) | Sơ đồ quy trình 4 swimlane (nguồn draw.io có thể chỉnh sửa) |
| [ai-workflow.png](ai-workflow.png) | Ảnh xuất độ nét cao của sơ đồ quy trình (dùng cho tài liệu và slide bảo vệ `SCRUM-216`) |

## Xuất lại sơ đồ

Mở `ai-workflow.drawio` bằng draw.io hoặc xuất lại ảnh chuẩn 2× trên Windows:

```powershell
& "C:\Program Files\draw.io\draw.io.exe" -x -f png -s 2 --border 20 -o docs/17-ai-workflow/ai-workflow.png docs/17-ai-workflow/ai-workflow.drawio
```

Quy tắc chỉnh sửa sơ đồ tuân theo [DRAWIO_EDITING_RULES.md](../../DRAWIO_EDITING_RULES.md).

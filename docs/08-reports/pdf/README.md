# Bản PDF của report

Bản PDF xuất từ DOCX để nộp và để đọc. **Không sửa ở đây**: sửa DOCX trong [`../source/`](../source/README.md)
(Report 5.0 trong [`../test-reports/`](../test-reports/README.md)), rồi xuất đè lại file cùng tên.

- `Report_*.pdf`, `Report5_0_*.pdf`: Report 1–4, 6, 7 và Report 5.0. Report 5.1–5.5 là workbook Excel nên không có PDF.
- `AI_Development_Workflow.pdf`: quy trình dùng AI, xuất từ [DOCX](../../17-ai-workflow/AI_Development_Workflow.docx) trong `docs/17-ai-workflow/`.
- [`Meeting_Minutes/`](Meeting_Minutes/README.md): biên bản họp, mỗi buổi một file.

Trước khi xuất, chạy `python scripts/docx_pagination.py <file.docx>` để tiêu đề bảng và nhãn không nằm một mình
cuối trang, ảnh đi cùng chú thích và chữ không dính vào bảng. Xuất bằng Word (Save As → PDF, *Create bookmarks using Headings*),
rồi lướt qua mọi trang để tìm trang trống.

# Nguồn report

**Đây là chỗ sửa nội dung Report 1–7.** Các file `.docx` trong thư mục này là nguồn local chuẩn.
Các `../Report-*.md` chỉ là snapshot — không sửa chúng; sau khi sửa DOCX, chạy
`python scripts/sync_reports.py` (xem [README của 08-reports](../README.md)).

Thư mục `Meeting_Minutes/` giữ biên bản họp từng buổi, mỗi buổi một DOCX. Đẩy cả thư mục lên Drive
bằng `python scripts/push_reports.py minutes` — script tạo file còn thiếu, thay file đã lệch, không xóa
file chỉ có trên Drive. Workbook kiểm thử Report 5.x nằm ở [../test-reports/](../test-reports/README.md).

Quy tắc sửa DOCX, đồng bộ Markdown và thay file Google Drive nằm ở
[README của 08-reports](../README.md). Đọc file đó trước khi sửa nguồn trong thư mục này.

`Report-7_Final Project Document.docx` là mẫu của trường, chỉ tổng hợp lại từ Report 1–6. **Với Report 7, nguồn là các filler
Python trong `scripts/report7_sections/`, không phải DOCX:** `python scripts/fill_report7.py --write` dựng lại toàn bộ chữ, bảng và ảnh
của từng mục, nên sửa tay trong DOCX sẽ mất ở lần chạy sau. Muốn đổi nội dung thì sửa filler rồi chạy lại. Mục lục cập nhật sau lần
`--write` cuối, bằng `python scripts/check_report7.py --update-toc` (cần Word) hoặc Update Table trong Word.

PPTX là file nguồn trình bày, không phải snapshot Markdown.

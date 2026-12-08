# ADR-0102: Tài liệu cuộc họp nhận thêm XLSX, xem ngay trong trình duyệt; không nhận XLS

- **Trạng thái:** Đề xuất — Lộc 07/12/2026, theo góp ý của Hội đồng Review (XuanDT10, 03/12/2026)
- **Ngày:** 2026-12-07
- **Người quyết định:** chờ PO duyệt
- **Ticket:** SCRUM-285

## Bối cảnh

Hội đồng góp ý: "Nhóm bổ sung thêm các định dạng khác khi up các tài liệu cho buổi họp." Kho tài liệu cá nhân và tài
liệu cuộc họp chỉ nhận PDF và DOCX (`DocumentFileRules`). Cuộc họp thường có bảng số liệu (dự toán, kết quả, danh
sách), nên nhóm chọn thêm Excel trước. Hai dạng Excel khác nhau hẳn:

- **XLSX** là gói OPC giống DOCX: kiểm được bằng đúng bộ luật đã có (`_rels/.rels` → main part → kiểu khai trong
  `[Content_Types].xml`), và kiểu khai đó phân biệt được bản có macro (XLSM, XLSB) hay mẫu (XLTX).
- **XLS** (Excel 97–2003) là tệp nhị phân OLE2. Muốn biết nó có macro VBA hay macro XLM (Excel 4.0) phải đọc cấu trúc
  OLE2 và các bản ghi BIFF. Trình duyệt cũng không có thư viện nào trong dự án đọc được XLS, nên tệp chỉ tải về được.
  Riêng cuộc họp Mật và Khách mời của cuộc họp Nội bộ thì không tải về được (BR-081, ADR-0089), nên những người này
  không đọc được tệp.

## Quyết định

1. Nhận `.xlsx`, kiểm theo nội dung như DOCX: main part khai `…spreadsheetml.sheet.main+xml`, lưu `contentType`
   `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`. Đuôi phải khớp nội dung và đổi tên phải giữ
   `.xlsx`, như PDF và DOCX. Thông báo `MSG164`, `MSG347` đổi câu để nêu XLSX, vẫn là tình huống cũ nên không cấp mã mới.
2. Không nhận `.xls`, `.xlsm`, `.xlsb`, `.xltx`.
3. FE xem XLSX ngay trong trình duyệt, không chuyển sang PDF trên server: `jszip` (đã có trong `node_modules` vì
   `docx-preview` dùng nó, nay khai thẳng trong `package.json`) mở gói, `DOMParser` đọc XML, mỗi sheet hiện thành một
   bảng như Excel. Chỉ hiện giá trị Excel đã lưu, dưới dạng chữ: không chạy công thức, không có màu, viền, ô gộp. Ô là
   text React tự escape, nên tệp không chèn được HTML.
4. Sheet, dòng và cột bị ẩn trong Excel cũng không hiện: ở cuộc họp Mật trình xem là cách duy nhất để đọc tệp, nên nó
   không được lộ phần người soạn đã ẩn (review PR #614).
5. Giới hạn để một tệp 10 MB nén cao không làm treo tab: một part XML nở ra quá 32 MB, hoặc cả workbook quá 48 MB, thì
   không vẽ (`MSG383`), và tổng được kiểm trước khi đọc sheet nào. Byte được đếm thật trong lúc giải nén, nên tệp zip
   khai sai cỡ cũng dừng ở giới hạn. Mỗi sheet hiện tối đa 1.000 dòng × 52 cột.

## Hệ quả

- Thư viện cá nhân, tải lên cuộc họp, tài liệu của mục chương trình và biểu quyết đều nhận XLSX, vì cùng đi qua
  `DocumentFileRules`. Bộ lọc loại tệp ở Kho tài liệu có thêm XLSX. Biểu tượng tệp XLSX màu xanh lá của Excel
  (`--file-xlsx`).
- XLSX không có số trang (`pageCount` là `null`). Góp ý trên XLSX giống DOCX, không gắn trang. Xác nhận đã đọc
  (UC-42) tính khi cuộn tới cuối sheet đang xem, không bắt xem hết mọi sheet (PO chốt 07/12/2026).
- Ô công thức mà tệp không lưu sẵn kết quả (tệp do một số chương trình xuất ra, không phải Excel hay LibreOffice) hiện
  trống, vì trình xem không tính công thức.
- Bảng tính có định dạng phức tạp (biểu đồ, ô gộp, định dạng có điều kiện) sẽ trông khác Excel. Người được tải về thì
  mở bằng Excel để xem đủ.
- Nếu sau này cần nhận XLS, PPTX hay ảnh, mỗi loại cần một ADR riêng, vì mỗi loại cần cách kiểm nội dung và cách xem
  riêng.

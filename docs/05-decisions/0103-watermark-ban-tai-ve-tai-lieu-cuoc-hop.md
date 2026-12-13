# ADR-0103: Tài liệu cuộc họp có watermark tên người đọc khi xem và khi tải về

- **Trạng thái:** Đề xuất — Lộc 07/12/2026, theo góp ý của Hội đồng Review (XuanDT10, 03/12/2026)
- **Ngày:** 2026-12-07
- **Người quyết định:** chờ PO duyệt
- **Ticket:** SCRUM-286
- **Thay một phần bởi:** [ADR-0111](0111-xem-tai-lieu-mat-chi-phu-watermark-tren-trinh-xem.md) — lần xem tài liệu cuộc họp Mật
  trả tệp gốc, trình xem phủ lớp chữ lên mọi loại tệp, `MSG488` ngừng dùng (PO 13/12/2026)
- **Liên quan:** [ADR-0018](0018-tai-lieu-khong-phien-ban-chi-giu-tham-chieu.md) (giữ tệp gốc, trình duyệt tự dựng bản xem),
  [ADR-0089](0089-quy-tac-muc-noi-bo-chan-khach-tai-va-ghi-nhat-ky.md) (mức Nội bộ, nhật ký tải về),
  [ADR-0102](0102-nhan-tai-lieu-xlsx-khong-nhan-xls.md) (nhận XLSX)

## Bối cảnh

Hội đồng góp ý: "Bổ sung thêm việc khi gửi tài liệu cần chèn watermark để đảm bảo quyền hạn." Trước đây server trả
đúng byte gốc cho cả lần xem và lần tải về (BR-068). Một bản tải về hay một ảnh chụp màn hình lọt ra ngoài thì không
biết lấy từ tài khoản nào. Nhật ký kiểm toán chỉ ghi lần tải tài liệu Nội bộ và lần xem tài liệu Mật (ADR-0089), và
nhật ký nằm trên server, không đi theo tệp.

## Quyết định

1. **Mọi tài liệu cuộc họp, ở cả ba mức mật**, đều có watermark. Mức Mật vốn không tải về được, nên chỉ có watermark
   trên trình xem. Tài liệu trong kho cá nhân là tài liệu của chính người đó nên không có watermark.
2. **Dòng watermark** là `{họ tên} · {email} · {HH:mm dd/MM/yyyy}`, theo giờ Việt Nam. Người dùng nội bộ lấy tên và
   email của tài khoản. Khách lấy tên và email trên lời mời, không lấy tên Khách tự khai.
3. **Khi xem:** FE phủ một lớp chữ chéo, mờ, lên vùng tài liệu, ghi người đang xem và giờ mở. Lớp này không nhận chuột
   và trình đọc màn hình bỏ qua nó. Nút (i) trên thanh trình xem giải thích vì sao có tên. Với cuộc họp Thường và Nội
   bộ, server vẫn trả byte gốc như cũ (ADR-0018). **Với cuộc họp Mật, lần xem trả bản sao có watermark** như lần tải
   về (review tuần 03–10/12/2026): người đọc chỉ được xem, nên trước đây ai mở DevTools hay gọi thẳng API không kèm
   `download` vẫn lấy được tệp gốc sạch. Tệp có watermark vẫn là PDF, DOCX, XLSX hợp lệ nên trình duyệt dựng như cũ.
   PDF của cuộc họp Mật đã có watermark trên trang nên FE không phủ lớp chữ nữa; `docx-preview` và bộ đọc XLSX không
   vẽ watermark trong tệp nên DOCX, XLSX vẫn có lớp phủ.
4. **Khi tải về:** server gắn watermark vào **một bản sao**. Tệp gốc trong kho không đổi. Chỉ dùng thư viện đã có,
   không thêm gói:
   - PDF: QuestPDF vẽ một trang lớp cho mỗi khổ trang có trong tệp, đúng khổ và hướng khi hiển thị (trang ngang,
     trang xoay; khổ làm tròn 10pt, tối đa 32 khổ, khổ thứ 33 trở đi dùng lớp gần tỷ lệ nhất). Khổ trang đọc từ từ
     điển trang (CropBox, MediaBox, Rotate), không phân tích nội dung trang trong tiến trình server (ADR-0044).
     Trên lớp là các hàng chữ xám mờ xoay 35°, cách nhau 150pt, mỗi hàng lặp dòng watermark tràn qua hai mép nên phủ
     kín trang; hàng giữa có trọn một bản ở tâm trang. Cỡ chữ 28pt, nhỏ lại khi dòng (tên, email của Khách) dài tới
     mức bản ở hàng giữa không còn nằm trọn trong trang, nhưng không dưới 10pt; dòng dài hơn nữa thì bản ở hàng giữa
     bị mép trang cắt, đọc nối được qua các hàng bên cạnh. Sau đó `DocumentOperation` của QuestPDF (dùng qpdf đi kèm
     gói) chồng mỗi trang lớp lên các trang có khổ đó. Bản đầu dùng một trang vuông bảy dòng cho mọi trang; qpdf thu
     trang vuông cho vừa nên trang dọc và ngang đều hở hai dải, chữ bị cắt giữa trang (người dùng báo 10/12/2026).
   - DOCX: chèn watermark kiểu của Word (Design → Watermark) vào mọi header tệp đang dùng: một hình chữ VML màu bạc,
     mờ 50%, chéo 45°, nằm sau chữ. Khác Word (chỉ một dòng), ở đây là nhiều hàng song song cao 28pt (thấp hơn khi
     dòng quá dài, như PDF), mỗi bản chữ là một hình riêng vì Word bỏ qua không vẽ hình chữ dài quá khoảng 300 lần
     chiều cao, cách nhau 150pt, mỗi hàng lặp dòng watermark, đặt theo trang và tính theo khổ giấy của
     section đầu, để giống bản PDF. Nếu
     section đầu thiếu header loại nào cần dùng thì thêm cho nó một header chỉ có watermark. Không chuyển DOCX sang
     PDF, vì server không có bộ chuyển.
   - XLSX: Excel không có tính năng watermark, nên dùng hai cách thay thế. (a) **Khi in và ở Page Layout:** phần
     giữa header trang của mọi worksheet là một **ảnh** (`&G`, `legacyDrawingHF`), cách Microsoft hướng dẫn làm
     watermark cho Excel. Ảnh là các hàng chữ chéo như PDF, cỡ bằng vùng in (khổ giấy, hướng giấy trong `pageSetup`
     trừ lề trái, phải, lề header và lề dưới), Excel in nó sau các ô nên phủ cả trang. Bản đầu chỉ đặt dòng chữ vào
     header: nó chỉ là một dòng trên đầu trang, và đè lên tiêu đề khi lề header bằng lề trên (người dùng báo
     10/12/2026). (b) **Khi xem ở Normal:** mọi worksheet có ảnh nền (`<picture>`, như Page Layout → Background), một
     ảnh PNG cỡ khoảng một màn hình, các hàng chữ chéo mờ như PDF nhưng to gấp bốn để đọc được ở zoom 100%, Excel
     lát kín vùng ô, không in. Hàng chữ chạy theo đường chéo của ảnh và lặp đúng số lần trên đường chéo, nên các ảnh
     ghép liền không đứt chữ; ô có tô nền, kể cả tô trắng, vẫn che ảnh nền vì Excel vẽ màu ô đè lên. Chartsheet và worksheet đã có ảnh trong header giữ cách cũ:
     dòng chữ ở giữa header. Phần trái và phải của header cũ (số trang, tên đơn vị) được giữ, trừ khi chúng dài tới
     mức dòng watermark không còn chỗ trong 255 ký tự Excel cho phép.
5. Không gắn được watermark (PDF hỏng hay có mật khẩu mở, một part XML giải nén vượt 64 MB) thì **không trả bản chưa
   gắn**. Server trả mã mới `422/MSG487`. Người dùng vẫn xem trực tuyến được, trừ cuộc họp Mật: bản xem cũng phải có
   watermark nên lần xem trả `422/MSG488`.
6. Nhật ký tải về của cuộc họp Nội bộ (ADR-0089), và nhật ký xem của cuộc họp Mật, ghi thêm `watermark`, là dòng đã
   gắn vào bản sao. Nhờ đó đối chiếu được một bản bị lộ với đúng dòng nhật ký. Lần tải tài liệu Thường vẫn không ghi
   nhật ký. Watermark trên tệp đã cho biết người tải.
7. **Gắn watermark chạy trong tiến trình con** của chính ứng dụng (`--stamp-document`), như bộ đếm trang PDF của
   [ADR-0044](0044-server-kiem-cau-truc-va-dem-trang-pdf.md). qpdf là mã native; một tệp qua được kiểm tra lúc tải lên
   nhưng làm qpdf crash sẽ làm sập cả server mỗi lần có người mở, và .NET không bắt được lỗi đó (review tuần
   03–10/12/2026). Trong tiến trình con, crash, vượt 512 MB heap hay quá 30 giây đều chỉ là "không gắn được". Tối đa 2
   lượt gắn cùng lúc; không có lượt trống sau 30 giây thì trả "thử lại" (`MSG158`/`MSG160`).

## Phương án đã cân nhắc

| Phương án | Ưu | Nhược | Kết luận |
|---|---|---|---|
| Chỉ gắn cho mức Nội bộ và Mật | Ít việc hơn | Tài liệu Thường lọt ra cũng không truy được nguồn; hội đồng không giới hạn theo mức | Bỏ |
| Server chuyển mọi tệp thành PDF có watermark rồi mới cho xem | Cả bản xem lẫn tệp lưu từ trình duyệt đều có watermark | Cần bộ chuyển DOCX/XLSX sang PDF (LibreOffice trong image) và mất bản xem hiện có; PO đã từ chối chuyển tệp trên server ngày 25/10/2026 | Bỏ |
| Thư viện PDF mới (iText, PDFsharp) | API đóng dấu trực tiếp | iText là AGPL; còn QuestPDF và qpdf đã có sẵn trong dự án | Bỏ |
| Lớp phủ trên trình xem và bản sao có watermark khi tải về | Thấy được ở cả hai đường, không đổi tệp gốc, không thêm gói | Blob mà trình duyệt nhận ở lần xem vẫn là tệp gốc; XLSX dựa vào ảnh nền (màn hình) và ảnh header (khi in), ứng dụng khác Excel có thể không hiện | **Chọn** |

## Hệ quả

- `GET …/documents/{id}/content?download=true` trả bản sao có watermark. `Content-Length` là độ dài của bản sao. Mã
  mới `MSG487` (422).
- Bản tải về khác byte gốc, còn tệp gốc trong kho (BR-068) không đổi. UC-35b (AF-1, EX-5) và BR-157 trong Report 3
  đã ghi điều này.
- **Giới hạn đã biết:** lần xem tài liệu cuộc họp Thường hay Nội bộ trả tệp gốc (ADR-0018), nên ai xem được cũng lấy
  được tệp không có watermark: gọi thẳng `GET …/content` không kèm `download=true`. Người đó vốn tải được bản có
  watermark, nên nhóm chấp nhận. Tài liệu cuộc họp Mật thì không còn lấy được tệp gốc theo cách này. Watermark trong
  tệp xoá được bằng công cụ sửa PDF, sửa Word hay nhờ AI, nên **watermark chỉ để răn đe** và giúp truy nguồn khi tài
  liệu bị lộ vô ý, không chặn được người cố tình (Lộc 11/12/2026). Dấu vết đáng tin là dòng nhật ký kiểm toán server
  ghi cho mỗi lần tải tài liệu Nội bộ và mỗi lần xem tài liệu Mật.
- **Chi phí:** mỗi lần tải về, và mỗi lần xem tài liệu cuộc họp Mật, chép tệp ra tệp tạm rồi khởi động một tiến trình
  con chạy QuestPDF và qpdf, hoặc ghi lại gói zip. Đo trên máy dev: PDF 12 MB 300 trang mất 2,0 giây, XLSX 0,5 MB
  0,85 giây, DOCX 0,6 MB 0,21 giây, kể cả khởi động tiến trình con. Tối đa 2 lượt cùng lúc (quyết định 7). qpdf của QuestPDF chỉ cần zlib, libstdc++,
  libgcc và glibc ≥ 2.14, đều có sẵn trong image `aspnet:10.0` (Debian) mà server chạy
  (`ldd` trong image đó không thiếu thư viện nào; test gắn watermark PDF/DOCX/XLSX chạy qua trong `sdk:10.0` Debian).
- Watermark DOCX tính theo khổ giấy của section đầu. Một section khác khổ (trang ngang giữa tệp dọc) dùng chung
  header nên vẫn có các hàng đó, nhưng có thể hở góc. Ảnh nền XLSX xoá được bằng Page Layout → Delete Background, ảnh header thì xoá trong Header & Footer.
- Biên bản tải về (UC-69, UC-71) không có watermark trong ticket này. Nếu cần thì làm theo cùng cách, vì PDF và DOCX
  của biên bản đều do server dựng.

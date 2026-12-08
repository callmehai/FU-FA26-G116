# ADR-0096: Dùng pyannote segmentation khi xét lại người nói theo từng từ

- **Trạng thái:** Đề xuất — PO (Hải) 30/11/2026 ("làm pyannote luôn đi")
- **Ngày:** 2026-11-30
- **Người quyết định:** chờ PO duyệt
- **Bổ sung:** [ADR-0095](0095-tach-nguoi-noi-theo-tung-tu.md) (giữ nguyên bước xét lại theo từng từ, đổi cách chấm
  giọng cho từng từ), [ADR-0026](0026-tu-chay-nhan-dang-giong-noi.md) (vẫn không dùng bộ tách người nói pyannote
  dựng sẵn của sherpa-onnx cho cả buổi)

## Bối cảnh

ADR-0095 xét lại từng từ bằng khung 1,5 giây. Trên bản ghi 24/11, bước đó tách được các đoạn 21:51 và 21:52 nhưng
không tách được đoạn "pyraminx" 21:33: câu đáp của người thứ hai chỉ dài khoảng 1–1,5 giây, nên không có khung
1,5 giây nào chứa riêng câu đó.

pyannote segmentation-3.0 là một model nhỏ (1,5M tham số, 6 MB, MIT). Mỗi 17 ms trong một đoạn 10 giây, model cho
biết ai trong tối đa ba người "cục bộ" đang nói, và đánh dấu được hai người nói cùng lúc. Model không biết người
cục bộ đó là ai trong cuộc họp. Nó chỉ cho biết các khung nào cùng một giọng.

## Quyết định

Trong bước xét lại của ADR-0095 (`Engine._refine_speakers`), mỗi lượt cần xét được chấm giọng theo từng từ như sau
(các hằng `REFINE_SEGMENTS`, `REFINE_MIN_GROUP_S`, `REFINE_SEGMENT_FALLBACK`, `SEGMENT_*` trong
`speech/pipeline.py`):

1. Cắt lượt thành các đoạn 10 giây và chạy pyannote trên onnxruntime cho cả lô.
2. Mỗi từ thuộc về người cục bộ được nghe **một mình** nhiều nhất, tính từ lúc từ đó bắt đầu tới từ kế tiếp (tối đa
   1 giây). Khung im lặng và khung có hai người cùng nói không được tính.
3. Các từ cùng một người cục bộ trong cùng một đoạn được chấm **chung**. Toàn bộ âm thanh người đó nói một mình được
   ghép lại, ví dụ hai nửa câu của người nói chính ở hai bên câu chen. Phần âm thanh ghép đó được đem so với cùng
   các giọng như ADR-0095 (giọng của lượt và tối đa 3 giọng nói gần đó), với cùng ngưỡng 0,08.
4. Từ nào model không chấm được thì lấy kết quả của khung 1,5 giây như ADR-0095. Đó là từ chỉ nghe thấy im lặng
   hoặc hai người cùng nói, hoặc từ có người cục bộ nói một mình chưa tới 0,5 giây.
5. Các bước sau giữ nguyên: đoạn dưới 2 từ hoặc 0,8 giây trả về giọng bên cạnh, cắt lượt ở chỗ đổi giọng.

Model được ghim mã băm trong `models.manifest` như các model khác. Docker build tải model đó, nên server không cần
internet khi chạy. `REFINE_SEGMENTS=0` quay về cách của ADR-0095. `REFINE_SEGMENT_FALLBACK=0` giữ giọng của lượt
cho các từ model không chấm được.

## Đo đạc

Đo trên cùng các cuộc họp mic xa tổng hợp có đáp án như ADR-0095 (`eval/meeting_bench.py`, MacBook M1, 4 luồng,
chạy cả chuyển chữ). Cột chính là tỉ lệ thời gian gán nhầm người. WER không đổi ở mọi cách (11,0% và 10,5%).

| Cách | far-test: DER / gán nhầm | far-hard: DER / gán nhầm |
|---|--:|--:|
| Không xét lại | 20,2% / 7,2% | 18,6% / 8,0% |
| Khung 1,5 giây (ADR-0095) | 19,5% / 6,6% | 17,7% / 7,0% |
| Chỉ pyannote | 19,2% / 6,2% | 17,1% / 6,5% |
| **pyannote, từ không chấm được lấy khung 1,5 giây** | **19,0% / 6,0%** | **17,0% / 6,3%** |

Hạ ngưỡng xuống 0,05 không đổi kết quả.

Trên bản ghi mic phòng thật ngày 24/11, kết quả ra 718 dòng khi không xét lại, 757 dòng với khung 1,5 giây và 733 dòng
với cách này, cả ba đều 5 giọng. Bản ghi thật không có đáp án nên không tính được tỉ lệ đúng sai. Cách này được chọn
theo bộ có đáp án ở trên.

## Hệ quả

- Câu chen ngắn tới khoảng 0,5 giây lời nói riêng được chấm trên chính âm thanh của nó, không còn phải nằm gọn trong
  một khung 1,5 giây.
- **Hai người nói cùng lúc vẫn chưa tách được.** pyannote nhận ra chỗ đó, nhưng máy chuyển chữ chỉ ra một chuỗi từ.
  Đoạn "pyraminx" 21:33 rơi vào trường hợp này: pyannote đánh dấu khoảng 1 giây hai người cùng nói ở chỗ câu đáp.
  Muốn tách được cần một model tách nguồn âm trước khi chuyển chữ. Việc đó lớn hơn nhiều và chưa làm.
- Worker có thêm một model 6 MB. Mỗi lượt cần xét chạy thêm một lần pyannote, nhưng số lần tính vector giọng giảm
  (mỗi người cục bộ một lần, thay cho mỗi khung một lần). Khung 1,5 giây chỉ còn chạy cho lượt có từ model không chấm
  được.
- Bản ghi cũ chỉ đổi khi được chuyển chữ lại. Chữ Thư ký đã sửa và tên đã gán vẫn được giữ (`TranscriptCarry`).

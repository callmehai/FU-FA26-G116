# ADR-0095: Tách người nói theo từng từ sau khi chuyển chữ

- **Trạng thái:** Đề xuất — PO (Hải) 30/11/2026 ("làm 7": lỗi người nói đan nhau báo ngày 25/11)
- **Ngày:** 2026-11-30
- **Người quyết định:** chờ PO duyệt
- **Bổ sung:** [ADR-0026](0026-tu-chay-nhan-dang-giong-noi.md) (vẫn tự tách người nói bằng khung 3 giây, không
  dùng pyannote), [ADR-0086](0086-tach-nguoi-noi-va-chuyen-chu-mic-phong-dai.md) (giữ nguyên gom nhóm, gộp lần hai
  và gộp giọng nhỏ)

## Bối cảnh

Ngày 25/11/2026, Lộc gửi bốn đoạn của bản ghi mic phòng ngày 24/11. Trong các đoạn này, người nói đổi nhau chỉ trong
vài giây nhưng bản gỡ băng ghi cả đoạn cho một người. Ví dụ: Khánh nói "Tao định mua con pyraminx", Hải đáp "Pyraminx
siêu dễ luôn ấy", Khánh hỏi tiếp "Có nên không nhỉ?". Cả ba câu thành một dòng của một người.

Nguyên nhân: worker so giọng theo khung 3 giây, dịch 1,5 giây mỗi lần
([README, bước 4](../../workers/speech/README.md#cách-chạy-bên-trong)). Một câu chen vào dài 1–2 giây chỉ nằm trong
tối đa hai khung, và mỗi khung lẫn giọng của người kia. Sau đó, bước "khung lẻ lấy theo hai khung bên cạnh" xoá luôn
khung lệch đó. Muốn giữ được lượt riêng, một người phải nói liền khoảng 3 giây trở lên. Dò lại bản ghi 24/11 theo hai
cách, có và không có bước gộp giọng nhỏ (ADR-0086), thì cả năm đoạn đều ra như nhau. Chỉnh ngưỡng cũng không hết.

Khung ngắn hơn thì không gom nhóm được. Với khung 1,5 giây, hai khung của cùng một người hầu như không gần nhau hơn
hai khung của hai người khác nhau: một cuộc họp 4 người ra 22 giọng (ghi chú ở `WINDOW_S`).

## Quyết định

Giữ nguyên cách gom nhóm khung 3 giây cùng các ngưỡng đã chỉnh trên phòng thật (0,72; 0,8; 2%). Sau khi chuyển chữ,
mỗi lượt đã có mốc bắt đầu của từng từ. Lúc này, thêm một bước xét lại xem mỗi từ do ai nói
(`Engine._refine_speakers`, các hằng `REFINE_*` trong `speech/pipeline.py`):

1. Chỉ xét lượt dài từ 1,5 giây, có giờ từng từ, có đủ từ cho hai đoạn, và có giọng khác nói trong vòng 5 giây trước
   hoặc sau.
2. Trượt khung 1,5 giây, mỗi lần dịch 0,5 giây, dọc theo lượt. Mỗi khung chỉ được **so** với giọng tổng thể đã có
   (tối đa 30 giây lời của mỗi giọng), không đem gom nhóm. Giọng được so gồm giọng của chính lượt và tối đa 3 giọng nói
   gần đó, giọng gần trước. Khung ngắn quá nhiễu để gom nhóm, nhưng so với một giọng dài 30 giây thì đủ tin.
3. Mỗi từ lấy điểm trung bình của các khung phủ lên lúc từ đó bắt đầu. Từ chỉ chuyển sang giọng khác khi giọng đó gần
   hơn giọng của lượt ít nhất 0,08.
4. Đoạn nào dưới 2 từ hoặc dưới 0,8 giây không đủ thành một lượt, nên trả về giọng của đoạn dài hơn bên cạnh, xét đoạn
   ngắn nhất trước. Một từ bị chấm lệch thường do khung bị nhiễu hơn là do người khác nói thật.
5. Cắt lượt ở chỗ giọng đổi. Chữ, mốc giờ từng từ và độ chắc từng từ được cắt theo cùng chỗ đó. Vector giọng gửi cho
   Voice ID và mức âm lượng của từng đoạn được tính lại theo các đoạn mới.

Bước chấm câu chạy sau bước này, nên mỗi đoạn mới được đọc thành câu theo đúng người nói. Đoạn không có giờ từng từ thì
giữ nguyên. `REFINE_WORDS=0` tắt bước này (dùng cho `eval/meeting_bench.py`).

## Đo đạc

Đo trên các cuộc họp mic xa tổng hợp có đáp án chính xác, dựng từ VIVOS bằng `eval/far_meeting.py` (cách dựng ở
[README của eval](../../workers/speech/eval/README.md#6-cuộc-họp-dài-mic-xa-tách-người-nói-và-chuyển-chữ-cả-buổi)).
Trong các cuộc họp này, một phần ba số lượt là câu chen ngắn, và 15–25% lượt bắt đầu khi người trước chưa nói xong.
Chạy cả chuyển chữ, trên MacBook M1, 4 luồng.

| Bộ | DER trước → sau | Gán nhầm người | Độ thuần | WER | Số giọng / người |
|---|--:|--:|--:|--:|---|
| far-test (3 cuộc, 8–9 phút, 6 người, VIVOS test) | 20,2% → **19,5%** | 7,2% → **6,6%** | 92,4% → 92,9% | 11,0% → 11,0% | 18 → 18 / 18 |
| far-hard (2 cuộc, 13 phút, 6 người, 25% nói chồng, ồn 10 dB, −42 dBFS) | 18,6% → **17,7%** | 8,0% → **7,0%** | 89,4% → 90,4% | 10,5% → 10,5% | 10 → 10 / 12 |

Ngưỡng 0,12 thay cho 0,08 cho 19,6% và 18,0%, kém hơn một chút.

Bước này chạy thêm khoảng 3–6% thời gian (RTF 0,078 → 0,080 và 0,080 → 0,085, đo trong cùng một lần chạy). Phần thời
gian còn lại của DER chủ yếu là báo thừa: khoảng lặng ở hai đầu câu mà VAD tính là lời. Bước này không đụng tới phần
đó.

## Hệ quả

- Câu chen ngắn ("có", "ừ", một câu hỏi lại) dài từ khoảng 0,8 giây và hai từ trở lên thành dòng riêng, đúng người nói,
  thay vì bị nhập vào lượt của người đang nói.
- Hai người nói **cùng lúc** vẫn chỉ ra một giọng cho mỗi từ (giọng át hơn), vì máy chuyển chữ chỉ ra một chuỗi từ.
  Muốn tách được phần nói chồng thì cần một model chia đoạn theo khung ngắn (pyannote segmentation). Model đó chưa được
  đưa vào, vì cần thêm một model ghim mã băm và phải đo lại toàn bộ ngưỡng.
- Mỗi bản ghi có thêm một số dòng. Chữ Thư ký đã sửa và tên đã gán vẫn được giữ khi chuyển chữ lại, vì backend ghép
  theo khoảng thời gian (`TranscriptCarry`).
- Bản ghi cũ chỉ đổi khi được chuyển chữ lại.

# ADR-0108: Gộp lần hai 0,9, giọng gần trùng chỉ nhận tên người nó khớp nhất, "Người nói N" chỉ đếm giọng lạ

- **Trạng thái:** Chấp nhận — Hải 12/12/2026
- **Ngày:** 2026-12-12
- **Người quyết định:** Hải (SCRUM-35)
- **Thay:** gộp lần hai 0,8 của [ADR-0074](0074-nguong-tach-nguoi-noi-va-voice-id-sau-buoi-thu-21-11.md). Thêm một điều kiện
  vào luật giọng gần trùng của [ADR-0050](0050-giong-gan-trung-nhan-cung-ten.md). Giữ ngưỡng 2% của
  [ADR-0086](0086-tach-nguoi-noi-va-chuyen-chu-mic-phong-dai.md) và các ngưỡng `VoiceId:*` của ADR-0074.

## Bối cảnh

Buổi bảo vệ lần 1 ngày 03/12/2026 (mic phòng, 7 người) ra sai người nói mà lúc đó không ai thấy:

- không có dòng nào của Hải;
- thầy Đông không có tài khoản, đáng lẽ ra "Người nói 1", nhưng lời thầy mang tên thầy Lâm;
- đoạn 17:17:59–17:19:24 (đa phần Hải và thầy Đông) mang tên Phan Trường Lâm, Gia Khánh và Hoàng Đức Lộc.

Chạy lại chính code worker trên bản ghi: bước gom nhóm ra 7 giọng, mỗi giọng một người. Lỗi nằm ở **gộp lần hai**
(`MERGE_THRESHOLD` 0,8). Bước này gộp Hải với Khánh (cosine 0,84) và thầy Đông với thầy Lâm (0,81). Voice ID sau đó đặt
cho mỗi giọng gộp tên của một trong hai người (Khánh 0,761, Lâm 0,746). Điểm tính lại khớp đúng điểm trên server.

Không gộp thì giọng thầy Đông vẫn nhận tên thầy Lâm, qua luật giọng gần trùng (ADR-0050). Giọng thầy giống giọng thầy
Lâm 0,81, trên ngưỡng `VoiceId:InheritVoiceThreshold` 0,8. Trong khi đó giọng mẫu khớp thầy nhất là Khánh (0,675), thầy
Lâm không lọt top 3. Ở mic phòng, hai người có thể giống nhau như hai nửa của một người, và chỉ giọng mẫu tách được họ.

Câu một dòng của Nguyễn Quang Huy (17:04:59) vẫn nằm dưới giọng thầy Lâm. Huy cả buổi chỉ nói 1–2 câu, ít hơn 2% lời của
bản ghi, nên bị nhập vào giọng gần nhất. Hải giữ luật 2%.

## Đo

Đo trên 16 bản ghi mic phòng trên server, từ 20/11 đến 03/12/2026:

- gom nhóm một lần, rồi chạy lại bước gộp và bước nhập giọng nhỏ ở từng ngưỡng;
- "người thật" của một nhóm trước khi gộp là người khớp nhất, khi người đó đạt từ 0,6 và hơn người thứ hai 0,05.

Kết quả chi tiết ở [workers/speech/README.md, "Gộp lần hai trên 16 bản ghi phòng thật"](../../workers/speech/README.md#gộp-lần-hai-trên-16-bản-ghi-phòng-thật-12122026).

| Gộp lần hai | Số giọng | Giây đặt đúng tên | Giây đặt sai tên |
|---|--:|--:|--:|
| 0,8 (cũ) | 90 | 18 855 | 562 |
| 0,86 | 120 | 18 330 | 72 |
| **0,9** | **137** | **17 948** | **72** |
| không gộp | 139 | 18 728 | 72 |

72 giây sai còn lại không liên quan đến bước gộp: chúng sai ở mọi ngưỡng. Ở 0,8, có 3 trong 16 bản ghi bị gộp nhầm người:

- buổi bảo vệ;
- 23/11: Khánh, Trường Huy và Hải thành một giọng;
- 24/11: Hải vào giọng của Lộc.

Mức giống nhau giữa các nhóm:

- hai người khác nhau: tới **0,844**;
- hai nửa của cùng một người: 0,80–0,93.

## Quyết định

1. **Gộp lần hai từ 0,9** (`MERGE_THRESHOLD`, worker). 0,9 cao hơn mức 0,844 của hai người khác nhau 0,056, mà vẫn gộp
   hai nửa gần như chắc chắn của một người. Hai nửa giống nhau ít hơn thì để riêng: người có giọng mẫu được Voice ID
   đặt tên cho cả hai. Mức 0,86 cũng hết gộp nhầm, nhưng chỉ cao hơn 0,844 có 0,016.
2. **Giọng gần trùng chỉ nhận tên khi người đó cũng là người nó khớp nhất** (`SpeakerMatcher`, thêm vào ADR-0050). Một
   giọng chưa có tên chỉ nhận tên của giọng đầu, kèm điểm của giọng đầu, khi đủ hai điều kiện:
   - giống giọng đầu từ 0,8 trở lên;
   - người đứng đầu theo giọng mẫu của chính nó là người đó.

   Nếu không, giọng giữ nguyên phần gợi ý của nó. Ví dụ ở buổi bảo vệ: giọng thầy Đông không nhận tên thầy Lâm, và
   không có tên tự điền vì người nó khớp nhất (Khánh) đã có giọng.
3. **"Người nói N" chỉ đếm giọng máy không đặt được tên** (`ShortLineRules.Renumber`). Lúc lưu bản gỡ băng:
   - các giọng máy không tự đặt tên được đánh số trước, theo thứ tự xuất hiện;
   - các giọng máy đã đặt tên xếp sau.

   Ví dụ: buổi bảo vệ chỉ thầy Đông là giọng lạ, nên thầy là "Người nói 1". Số đã đặt thì giữ nguyên: Thư ký gán tên
   tay sau đó không làm đổi số của giọng khác.

## Hệ quả

- Ở 0,9, số giọng nhiều hơn 0,8 (90 → 137 trên 16 bản ghi). Phần lớn là hai nửa của cùng một người, cùng mang một tên.
  Số "Người nói N" mỗi bản ghi thay đổi từ bớt 1 đến thêm 6. Nhiều nhất là buổi thử 24/11, nơi đa số lời không khớp
  giọng mẫu nào. Một người không có giọng mẫu, nếu bị tách đôi dưới 0,9, sẽ hiện hai "Người nói N"; Thư ký gán cùng một
  tên là gộp lại.
- Luật bỏ câu ngắn (từ buổi thử 21/11/2026) giữ nguyên: câu ngắn của giọng không khớp giọng mẫu ai vẫn bị bỏ.
  - Buổi bảo vệ còn 181 câu, trước là 184. Bốn câu "Đây." của một giọng thì thầm bị bỏ, nên giọng đó biến mất.
  - Ba câu ngắn của thầy Đông cũng bị bỏ: "Được không?", "Tải nó như nào?", "Rồi OK.". Trước đây ba câu này còn
    chỉ vì máy gán nhầm lời thầy sang tên thầy Lâm.
  - Lộc đã chọn giữ luật này (12/12/2026). Lựa chọn còn lại là giữ câu ngắn của giọng lạ từ 2% lời của bản ghi trở lên;
    cách đó cũng giữ lại các câu "Đây." thì thầm dưới một "Người nói" riêng.
- Bản gỡ băng đã lưu không tự đổi. Cuộc họp nào muốn có kết quả mới thì Thư ký chạy chuyển chữ lại.
- Đo lại khi có thêm buổi họp thật, nhất là khi có người không có giọng mẫu.

## Dữ liệu cá nhân

Bản ghi là dữ liệu cá nhân, còn vector giọng là dữ liệu sinh trắc học nhạy cảm (Luật 91/2025/QH15).

- 16 bản ghi được chép về máy dev vào thư mục tạm, chỉ để đo, không vào repo, và bị xoá sau khi đo.
- Giọng mẫu chỉ được giải mã **trong container app trên server**, bằng khoá đang chạy ở đó, theo đồng ý của Hải ngày
  12/12/2026. Khoá không rời container. Ra ngoài chỉ có điểm cosine của từng nhóm, và tệp tạm trong container cũng bị xoá.

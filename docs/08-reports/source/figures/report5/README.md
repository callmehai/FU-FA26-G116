# Bảng thống kê Report 5 cho Report 7

Sáu ảnh này là sheet thống kê của từng workbook Report 5.x (bản mới nhất trong
[../../../test-reports/](../../../test-reports/)), nhúng vào Chapter 5 §1.1 của Report 7
(`scripts/report7_sections/s50_ch5_ch6.py`). Ảnh do `python scripts/render_report5_figures.py` sinh ra (Excel trên Windows):
sửa workbook xong thì chạy lại script đó rồi `python scripts/fill_report7.py --write`, không sửa tay ảnh.

| File | Workbook / sheet | Số trên ảnh |
|---|---|---|
| `fig5_1.png` | Report 5.1 v2.5 / Statistics | Round 3: 684/686 Passed, 2 chưa chạy |
| `fig5_2.png` | Report 5.2 v2.6 / Test Statistics | Round 3: 586/588 Passed, 2 Pending |
| `fig5_2_2.png` | Report 5.2.2 v2.8 / Test Statistics | Round 3: 872/874 Passed, 2 Pending |
| `fig5_3.png` | Report 5.3 v1.6 / Test Statistics | Round 3: 68/69 Passed, 1 Pending |
| `fig5_3_2.png` | Report 5.4 v1.3 / Test Statistics | 38 Pass, 1 Fail, 4 Blocked, 4 Skip, 1 Not Run (không chia vòng) |
| `fig5_4.png` | Report 5.5 v1.3 / Statistics | UAT-01..UAT-08 Passed, Accepted 09/12/2026 |

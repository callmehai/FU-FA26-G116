# Bảng thống kê Report 5 cho Report 7

Sáu ảnh này là sheet thống kê của từng workbook Report 5.x (bản mới nhất trong
[../../../test-reports/](../../../test-reports/)), nhúng vào Chapter 5 §1.1 của Report 7
(`scripts/report7_sections/s50_ch5_ch6.py`). Ảnh do `python scripts/render_report5_figures.py` sinh ra (Excel trên Windows):
sửa workbook xong thì chạy lại script đó rồi `python scripts/fill_report7.py --write`, không sửa tay ảnh.

| File | Workbook / sheet | Số trên ảnh |
|---|---|---|
| `fig5_1.png` | Report 5.1 v2.3 / Statistics | Round 2: 626/626 Passed |
| `fig5_2.png` | Report 5.2 v2.4 / Test Statistics | Round 2: 560 Passed, 1 Failed |
| `fig5_2_2.png` | Report 5.2.2 v2.6 / Test Statistics | Round 2: 831/831 Passed |
| `fig5_3.png` | Report 5.3 v1.3 / Test Statistics | Round 2: 57/57 Passed |
| `fig5_3_2.png` | Report 5.4 v1.1 / Test Statistics | Round 1: 32 Pass, 1 Fail, 4 Blocked, 4 Skip |
| `fig5_4.png` | Report 5.5 v1.3 / Statistics | UAT-01..UAT-08 Passed, Accepted 09/12/2026 |

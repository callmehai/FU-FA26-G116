"""Render the statistics sheet of each Report 5.x workbook to a PNG for Report 7, Chapter 5 section 1.1.

Excel (COM, Windows) opens each workbook read-only, recalculates and exports the statistics area to PDF;
PyMuPDF turns the PDF into a PNG and Pillow trims the white margin. Re-run after any workbook changes, then
`python scripts/fill_report7.py --write`.

Usage:
    python scripts/render_report5_figures.py
"""

from __future__ import annotations

import subprocess
import tempfile
from pathlib import Path

import fitz  # PyMuPDF
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
WORKBOOKS = ROOT / "docs" / "08-reports" / "test-reports"
OUT = ROOT / "docs" / "08-reports" / "source" / "figures" / "report5"

# workbook, sheet, print area, "functions" = hide the per-function rows of 5.1, output name
JOBS = [
    ("Report5.1_Unit_Test.xlsx", "Statistics", "A1:L186", "functions", "fig5_1"),
    ("Report5.2_Integration_Test.xlsx", "Test Statistics", "B1:H29", "", "fig5_2"),
    ("Report5.2.2_Integration_Test_API_Test.xlsx", "Test Statistics", "B1:H29", "", "fig5_2_2"),
    ("Report5.3_System_Test_FRs.xlsx", "Test Statistics", "B1:H24", "", "fig5_3"),
    ("Report5.4_System_Test_NFRs.xlsx", "Test Statistics", "B1:I19", "", "fig5_3_2"),
    ("Report5.5_Acceptance_Test.xlsx", "Statistics", "A1:E24", "", "fig5_4"),
]

PS = r"""
param([string]$Book,[string]$Sheet,[string]$Area,[string]$Hide,[string]$Pdf)
$ErrorActionPreference='Stop'
$x=New-Object -ComObject Excel.Application
$x.Visible=$false;$x.DisplayAlerts=$false;$x.AutomationSecurity=3
try {
  $b=$x.Workbooks.Open($Book,0,$true)
  try {
    $x.CalculateFull()
    $s=$b.Worksheets.Item($Sheet)
    # 5.1: one row per function sheet (all sheets but Cover, MethodList, Statistics) from row 12
    if($Hide){ $s.Range('12:'+(11+$b.Worksheets.Count-3)).EntireRow.Hidden=$true }
    $p=$s.PageSetup
    $p.PrintArea=$Area;$p.Zoom=$false;$p.FitToPagesWide=1;$p.FitToPagesTall=1;$p.Orientation=2
    $p.LeftMargin=0;$p.RightMargin=0;$p.TopMargin=0;$p.BottomMargin=0;$p.HeaderMargin=0;$p.FooterMargin=0
    $p.CenterHeader='';$p.CenterFooter='';$p.LeftFooter='';$p.RightFooter=''
    $s.ExportAsFixedFormat(0,$Pdf)
  } finally { $b.Close($false) }
} finally { $x.Quit() }
"""


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        ps = Path(tmp) / "render.ps1"
        ps.write_text(PS, encoding="utf-8-sig")
        for book, sheet, area, hide, name in JOBS:
            pdf = Path(tmp) / f"{name}.pdf"
            subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(ps),
                            "-Book", str(WORKBOOKS / book), "-Sheet", sheet, "-Area", area, "-Hide", hide,
                            "-Pdf", str(pdf)], check=True, timeout=300)
            png = OUT / f"{name}.png"
            with fitz.open(pdf) as doc:
                zoom = 2600 / doc[0].rect.width
                doc[0].get_pixmap(matrix=fitz.Matrix(zoom, zoom)).save(png)
            im = Image.open(png).convert("RGB")
            box = im.convert("L").point(lambda v: 255 if v < 200 else 0).getbbox()
            im.crop((max(box[0] - 6, 0), max(box[1] - 6, 0),
                     min(box[2] + 6, im.width), min(box[3] + 6, im.height))).save(png, optimize=True)
            print(f"{png.name}: {book} / {sheet}")


if __name__ == "__main__":
    main()

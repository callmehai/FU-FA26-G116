"""Store the results of every formula in a generated workbook, by opening it in Excel and saving it.

openpyxl and our own XML writer save formulas without their results (`<v></v>`). Excel recalculates
on open (`fullCalcOnLoad`), so a workbook looks right in Excel, but any reader that does not run
formulas — the TrustCabinet document viewer, previews, Drive — shows the cells empty. Run this
after every save of a Report 5 workbook.

Usage as a script: python scripts/test_reports/excel_recalc.py <file.xlsx> [...]
"""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

POWERSHELL = 'C:/Windows/System32/WindowsPowerShell/v1.0/powershell.exe'

# Excel opens the workbook read-write, recalculates everything and saves it in place.
# AutomationSecurity=3 keeps macros off; DisplayAlerts off keeps the save from prompting.
SCRIPT = r'''
param([string[]]$Paths)
$ErrorActionPreference = 'Stop'
$excel = New-Object -ComObject Excel.Application
try {
    $excel.Visible = $false; $excel.DisplayAlerts = $false; $excel.AutomationSecurity = 3
    foreach ($path in $Paths) {
        $book = $excel.Workbooks.Open($path, 0, $false)
        try { $excel.CalculateFull(); $book.Save() } finally { $book.Close($false) }
    }
} finally {
    $excel.Quit()
    [void][Runtime.InteropServices.Marshal]::ReleaseComObject($excel)
}
'''


def recalc(*paths: Path | str) -> bool:
    """Recalculate and save each workbook in Excel. Returns False, with a warning, when Excel is unavailable."""
    files = [str(Path(p).resolve()) for p in paths]
    if not files:
        return True
    if sys.platform != 'win32' or not Path(POWERSHELL).is_file():
        print('WARNING: Excel is not available; formulas in ' + ', '.join(Path(f).name for f in files)
              + ' have no stored results and show empty outside Excel. Open and save them in Excel.',
              file=sys.stderr)
        return False
    result = subprocess.run(
        [POWERSHELL, '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command',
         f'& {{{SCRIPT}}} -Paths ' + ','.join("'" + f.replace("'", "''") + "'" for f in files)],
        capture_output=True, text=True)
    if result.returncode != 0:
        print('WARNING: Excel could not recalculate ' + ', '.join(Path(f).name for f in files)
              + ': ' + (result.stderr.strip() or result.stdout.strip()), file=sys.stderr)
        return False
    return True


if __name__ == '__main__':
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    sys.exit(0 if recalc(*sys.argv[1:]) else 1)

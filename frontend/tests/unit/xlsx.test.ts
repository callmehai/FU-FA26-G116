// SCRUM-285: the XLSX viewer shows Excel's saved values the way Excel formats them. Run with `npm test`.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import JSZip from 'jszip'
import {
  BUILT_IN_FORMATS,
  columnIndex,
  columnName,
  findHiddenContent,
  formatNumber,
  inflateText,
  unescapeText,
} from '../../src/features/documents/xlsx.ts'

test('column letters and indexes round-trip', () => {
  assert.equal(columnIndex('A1'), 0)
  assert.equal(columnIndex('z9'), 25)
  assert.equal(columnIndex('AB12'), 27)
  for (const i of [0, 25, 26, 51, 701, 702]) assert.equal(columnIndex(columnName(i)), i)
  assert.equal(columnName(701), 'ZZ')
})

test('dates and times come out as Vietnamese readers write them', () => {
  assert.equal(formatNumber(46000, 'dd/mm/yyyy'), '09/12/2025')
  assert.equal(formatNumber(46000, 'm/d/yy'), '09/12/2025')
  assert.equal(formatNumber(46000.5, 'dd/mm/yyyy h:mm'), '09/12/2025 12:00')
  assert.equal(formatNumber(0.75, 'h:mm:ss'), '18:00:00')
  // Lotus's 29/02/1900 is day 60, so day 61 is 01/03/1900.
  assert.equal(formatNumber(61, 'dd/mm/yyyy'), '01/03/1900')
  assert.equal(formatNumber(1, 'dd/mm/yyyy'), '01/01/1900')
  assert.equal(formatNumber(0, 'dd/mm/yyyy', true), '01/01/1904')
  // Quoted text and a locale tag are not date parts.
  assert.equal(formatNumber(5, '[$-42A]0 "ngày"'), '5')
})

test('numbers keep their decimals, grouping and percent sign', () => {
  assert.equal(formatNumber(1234567.5, undefined), '1234567,5')
  assert.equal(formatNumber(1234567.5, 'General'), '1234567,5')
  assert.equal(formatNumber(1234567, '#,##0'), '1.234.567')
  assert.equal(formatNumber(2.5, '0.00'), '2,50')
  assert.equal(formatNumber(0.125, '0.0%'), '12,5%')
  assert.equal(formatNumber(-3, '#,##0;[Red]-#,##0'), '-3')
})

test('a format without a decimal point rounds to whole numbers', () => {
  assert.equal(formatNumber(3750000.5, '#,##0'), '3.750.001')
  assert.equal(formatNumber(0.5, '0'), '1')
})

test('General with a suffix is still General, and Excel escapes come back as characters', () => {
  assert.equal(formatNumber(2.5, 'General "kg"'), '2,5')
  assert.equal(unescapeText('Dòng_x000D_\nhai'), 'Dòng\r\nhai')
})

test("Excel's Comma Style and currency formats, which styles.xml never spells out, group thousands", () => {
  // A budget in Comma Style points at numFmtId 43 and nothing else.
  assert.equal(formatNumber(12500000, BUILT_IN_FORMATS[43]), '12.500.000,00')
  assert.equal(formatNumber(12500000, BUILT_IN_FORMATS[41]), '12.500.000')
  assert.equal(formatNumber(1234.5, BUILT_IN_FORMATS[7]), '1.234,50')
  for (const id of [5, 6, 7, 8, 37, 38, 39, 40, 41, 42, 43, 44]) assert.ok(BUILT_IN_FORMATS[id], `numFmtId ${id}`)
})

/** A zip whose part claims, in both its headers, to unpack to 100 bytes. */
async function lyingZip(bytes: number) {
  const zip = new JSZip().file('xl/big.xml', '<a>' + ' '.repeat(bytes) + '</a>')
  const data = await zip.generateAsync({ type: 'uint8array', compression: 'DEFLATE' })
  const view = new DataView(data.buffer)
  for (let i = 0; i + 4 <= data.length; i++) {
    const signature = view.getUint32(i, true)
    if (signature === 0x04034b50) view.setUint32(i + 22, 100, true)
    if (signature === 0x02014b50) view.setUint32(i + 24, 100, true)
  }
  return JSZip.loadAsync(data)
}

test('a part is refused once it inflates past the limit, whatever size the zip claims', async () => {
  const zip = await lyingZip(4 * 1024 * 1024)
  await assert.rejects(inflateText(zip.file('xl/big.xml')!, 1024 * 1024), /too large/)
})

test('a part within the limit comes back whole, with its byte count', async () => {
  const zip = new JSZip().file('a.xml', '<a>Tổng</a>')
  const loaded = await JSZip.loadAsync(await zip.generateAsync({ type: 'uint8array', compression: 'DEFLATE' }))
  assert.deepEqual(await inflateText(loaded.file('a.xml')!, 1024), { text: '<a>Tổng</a>', bytes: 13 })
})

test('hidden sheets, rows and columns are found for the uploader, and a plain workbook has none', async () => {
  async function workbook(sheets: string, sheet: string) {
    const zip = new JSZip()
    zip.file('xl/workbook.xml', `<workbook><sheets>${sheets}</sheets></workbook>`)
    zip.file('xl/worksheets/sheet1.xml', `<worksheet><cols>${sheet}</cols><sheetData/></worksheet>`)
    return new Blob([await zip.generateAsync({ type: 'uint8array' })])
  }
  assert.deepEqual(
    await findHiddenContent(
      await workbook('<sheet name="A" sheetId="1"/><sheet name="B" state="hidden"/><sheet name="C" state="veryHidden"/>', ''),
    ),
    { sheets: 2, rowsOrColumns: false },
  )
  assert.deepEqual(await findHiddenContent(await workbook('<sheet name="A"/>', '<col min="2" max="2" hidden="1"/>')), {
    sheets: 0,
    rowsOrColumns: true,
  })
  assert.deepEqual(await findHiddenContent(await workbook('<sheet name="A"/>', '<col min="1" max="1" width="9"/>')), {
    sheets: 0,
    rowsOrColumns: false,
  })
  assert.equal(await findHiddenContent(new Blob(['not a zip'])), null)
})

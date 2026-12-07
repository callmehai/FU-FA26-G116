// SCRUM-285: the XLSX viewer shows Excel's saved values the way Excel formats them. Run with `npm test`.
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { columnIndex, columnName, formatNumber, unescapeText } from '../../src/features/documents/xlsx.ts'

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

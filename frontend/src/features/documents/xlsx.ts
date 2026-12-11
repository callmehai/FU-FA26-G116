/**
 * An XLSX read in the browser into plain text cells (SCRUM-285): the cached values Excel saved, no formulas run, no
 * styles beyond what a number or a date needs to read right. Every cell becomes text that React escapes, so nothing in
 * the file can reach the page as markup.
 */

import type JSZip from 'jszip'

export interface Cell {
  text: string
  /** A number or a date: right-aligned, as Excel shows it. */
  numeric: boolean
}

export interface Sheet {
  name: string
  /** Rectangular: every row as wide as the widest, empty cells null. Hidden rows and columns are left out. */
  rows: (Cell | null)[][]
  /** Excel's number of each row drawn (1-based), and the zero-based column of each column drawn. */
  rowNumbers: number[]
  columns: number[]
  /** Rows or columns past the limits were left out. */
  truncated: boolean
}

/** What one sheet draws at most: a table this size is already far past a meeting paper. */
export const MAX_ROWS = 1000
export const MAX_COLUMNS = 52
/**
 * The most XML inflated, per part and for the whole workbook. A 10 MB upload can inflate to gigabytes, and parsing
 * 30 MB holds the tab for seconds; past these the file is not drawn (MSG383) rather than freezing every reader's tab.
 */
const MAX_PART_BYTES = 32 * 1024 * 1024
const MAX_WORKBOOK_BYTES = 48 * 1024 * 1024

/** Excel's built-in number formats that matter for reading (ECMA-376 §18.8.30); the rest show as General. */
export const BUILT_IN_FORMATS: Record<number, string> = {
  1: '0',
  2: '0.00',
  3: '#,##0',
  4: '#,##0.00',
  // Currency (5–8) and accounting, Excel's Comma Style (37–44): the symbol depends on the reader's locale and is
  // left out like any literal text, but the grouping and decimals are what the reader expects.
  5: '#,##0',
  6: '#,##0',
  7: '#,##0.00',
  8: '#,##0.00',
  9: '0%',
  10: '0.00%',
  14: 'dd/mm/yyyy',
  15: 'd-mmm-yy',
  16: 'd-mmm',
  17: 'mmm-yy',
  18: 'h:mm',
  19: 'h:mm:ss',
  20: 'h:mm',
  21: 'h:mm:ss',
  22: 'dd/mm/yyyy h:mm',
  37: '#,##0',
  38: '#,##0',
  39: '#,##0.00',
  40: '#,##0.00',
  41: '#,##0',
  42: '#,##0',
  43: '#,##0.00',
  44: '#,##0.00',
  45: 'mm:ss',
  46: 'h:mm:ss',
  47: 'mm:ss',
}

/** "AB12" → 27: the zero-based column of a cell reference. */
export function columnIndex(ref: string) {
  let n = 0
  for (const ch of ref.toUpperCase()) {
    const code = ch.charCodeAt(0)
    if (code < 65 || code > 90) break
    n = n * 26 + code - 64
  }
  return n - 1
}

/** 27 → "AB": the header Excel shows over a column. */
export function columnName(index: number) {
  let name = ''
  for (let n = index + 1; n > 0; n = Math.floor((n - 1) / 26)) name = String.fromCharCode(65 + ((n - 1) % 26)) + name
  return name
}

const pad = (n: number) => String(n).padStart(2, '0')

/**
 * A number as its format shows it: a date or a time, a percentage, grouped thousands, fixed decimals — in Vietnamese
 * notation (1.234,5). Literal text in the format (a currency word, a colour) is left out.
 */
export function formatNumber(value: number, formatCode: string | undefined, date1904 = false) {
  // The positive section, without "quoted text", [colours and locales] and \escaped characters.
  const code = (formatCode ?? '')
    .replace(/"[^"]*"|\[[^\]]*\]|\\./g, '')
    .split(';')[0]
    .trim()
  const general = !code || /general/i.test(code)
  if (!general && /[dmyhs]/i.test(code)) {
    const date = /[dy]/i.test(code) || !/[hs]/i.test(code)
    const time = /[hs]/i.test(code)
    const text = serialDate(value, date1904, date, time, /s/i.test(code))
    if (text) return text
  }
  const percent = code.includes('%')
  // General shows what the number holds; a format shows exactly its decimals, none when it has no point.
  const decimals = general ? undefined : (/\.([0#?]+)/.exec(code)?.[1].length ?? 0)
  const text = (percent ? value * 100 : value).toLocaleString('vi-VN', {
    useGrouping: /[#0],[#0]/.test(code),
    minimumFractionDigits: decimals ?? 0,
    maximumFractionDigits: decimals ?? 10,
  })
  return percent ? `${text}%` : text
}

/** Excel's day count as dd/mm/yyyy and/or HH:mm(:ss); null for a number no date can be. */
function serialDate(value: number, date1904: boolean, date: boolean, time: boolean, seconds: boolean) {
  if (!Number.isFinite(value) || value < 0 || value > 2958465) return null
  const days = Math.floor(value)
  // 1900 dates count the 29/02/1900 Lotus thought existed: day 60 is that, day 61 is 01/03/1900.
  const epoch = date1904 ? Date.UTC(1904, 0, 1) : Date.UTC(1899, 11, days < 61 ? 31 : 30)
  const d = new Date(epoch + days * 86_400_000 + Math.round((value - days) * 86_400) * 1000)
  const parts = []
  if (date) parts.push(`${pad(d.getUTCDate())}/${pad(d.getUTCMonth() + 1)}/${d.getUTCFullYear()}`)
  if (time)
    parts.push(`${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}${seconds ? `:${pad(d.getUTCSeconds())}` : ''}`)
  return parts.join(' ')
}

/** Elements by local name, whatever prefix the writer used (`<sheet>`, `<x:sheet>`, Strict's namespace). */
const all = (root: Document | Element, name: string) => Array.from(root.getElementsByTagNameNS('*', name))
const first = (root: Document | Element, name: string) =>
  root.getElementsByTagNameNS('*', name)[0] as Element | undefined
/** Direct children by local name: a sheet has tens of thousands of cells, and a live collection per cell is slow. */
const children = (el: Element, name: string) => Array.from(el.children).filter((c) => c.localName === name)
/** The relationship id of `<sheet r:id>`, in the Transitional or the Strict relationships namespace. */
const relationshipId = (el: Element) =>
  Array.from(el.attributes).find((a) => a.localName === 'id' && a.namespaceURI)?.value

/** A relationship target against the folder of the part that names it; a leading "/" is from the package root. */
function resolve(folder: string, target: string) {
  const parts = target.startsWith('/') ? [] : folder.split('/').filter(Boolean)
  for (const part of target.split('/')) {
    if (part === '..') parts.pop()
    else if (part && part !== '.') parts.push(part)
  }
  return parts.join('/')
}

/** Excel writes characters XML cannot hold as `_xHHHH_` (a carriage return is `_x000D_`). */
export const unescapeText = (text: string) =>
  text.replace(/_x([0-9a-f]{4})_/gi, (_, hex: string) => String.fromCharCode(parseInt(hex, 16)))

const folderOf = (path: string) => path.slice(0, path.lastIndexOf('/') + 1)
const relsOf = (path: string) => `${folderOf(path)}_rels/${path.slice(path.lastIndexOf('/') + 1)}.rels`

/**
 * A part's text, counting its bytes as they inflate and stopping past `limit`: a zip may claim any size, and JSZip checks
 * its claim only once the whole part is inflated.
 */
export function inflateText(file: JSZip.JSZipObject, limit: number): Promise<{ text: string; bytes: number }> {
  return new Promise((resolve, reject) => {
    const chunks: Uint8Array[] = []
    let bytes = 0
    // ZipObject#internalStream is in JSZip's API docs (async is built on it) but missing from its typings.
    const stream = (
      file as JSZip.JSZipObject & { internalStream(type: 'uint8array'): JSZip.JSZipStreamHelper<Uint8Array> }
    ).internalStream('uint8array')
    stream
      .on('data', (chunk) => {
        bytes += chunk.length
        if (bytes > limit) {
          stream.pause()
          reject(new Error(`${file.name} is too large to draw`))
          return
        }
        chunks.push(chunk)
      })
      .on('error', reject)
      .on('end', () => {
        const all = new Uint8Array(bytes)
        let offset = 0
        for (const chunk of chunks) {
          all.set(chunk, offset)
          offset += chunk.length
        }
        resolve({ text: new TextDecoder().decode(all), bytes })
      })
      .resume()
  })
}

/** What a workbook hides from the viewer but still carries: anyone who downloads it sees it (review 03–10/12/2026). */
export interface HiddenContent {
  /** Hidden and very hidden sheets. */
  sheets: number
  /** Whether any sheet hides rows or columns. */
  rowsOrColumns: boolean
}

const HIDDEN_SHEET = /<(?:\w+:)?sheet\s[^>]*\bstate="(?:hidden|veryHidden)"/g
const HIDDEN_ROW_OR_COLUMN = /<(?:\w+:)?(?:row|col)\s[^>]*\bhidden="(?:1|true)"/

/**
 * Hidden sheets, rows and columns in an XLSX, for warning whoever uploads it. Read from the raw XML of every part, so a
 * look at a tag rather than a full parse: a `sheet` tag is only in the workbook part, `row` and `col` only in sheets.
 * Null when the file is not a zip or too large to read whole, which the upload itself reports.
 */
export async function findHiddenContent(blob: Blob): Promise<HiddenContent | null> {
  try {
    const { default: JSZip } = await import('jszip')
    const zip = await JSZip.loadAsync(blob)
    let budget = MAX_WORKBOOK_BYTES
    const found: HiddenContent = { sheets: 0, rowsOrColumns: false }
    for (const file of Object.values(zip.files)) {
      if (file.dir || !file.name.endsWith('.xml')) continue
      const { text, bytes } = await inflateText(file, Math.min(MAX_PART_BYTES, budget))
      budget -= bytes
      found.sheets += text.match(HIDDEN_SHEET)?.length ?? 0
      found.rowsOrColumns ||= HIDDEN_ROW_OR_COLUMN.test(text)
    }
    return found
  } catch {
    return null
  }
}

/** The visible sheets of a workbook. Throws when the file is not one this reader can draw (MSG383). */
export async function readWorkbook(blob: Blob): Promise<Sheet[]> {
  const { default: JSZip } = await import('jszip')
  const zip = await JSZip.loadAsync(blob)

  // The size the zip claims, for refusing a big workbook before parsing it. JSZip keeps it here, not as public API, so a
  // missing one reads as 0; the limit itself is kept by inflateText, which counts the bytes it actually inflates.
  const sizeOf = (path: string) =>
    (zip.file(path) as unknown as { _data?: { uncompressedSize?: number } } | null)?._data?.uncompressedSize ?? 0
  let inflated = 0

  async function xml(path: string) {
    const file = zip.file(path)
    if (!file) return null
    const text = await inflateText(file, Math.min(MAX_PART_BYTES, MAX_WORKBOOK_BYTES - inflated))
    inflated += text.bytes
    const doc = new DOMParser().parseFromString(text.text, 'application/xml')
    if (doc.getElementsByTagName('parsererror').length) throw new Error(`${path} is not XML`)
    return doc
  }

  /** Relationship id → part path, and the first part of a type, for the part at `path`. */
  async function relationships(path: string) {
    const rels = await xml(relsOf(path))
    const byId = new Map<string, string>()
    const byType = new Map<string, string>()
    for (const rel of rels ? all(rels, 'Relationship') : []) {
      if (rel.getAttribute('TargetMode') === 'External') continue
      const target = resolve(folderOf(path), rel.getAttribute('Target') ?? '')
      byId.set(rel.getAttribute('Id') ?? '', target)
      const type = (rel.getAttribute('Type') ?? '').split('/').pop() ?? ''
      if (!byType.has(type)) byType.set(type, target)
    }
    return { byId, byType }
  }

  // The workbook is whichever part the package relationship names, as the server checked (DocumentFileRules).
  const workbookPath = (await relationships('')).byType.get('officeDocument')
  const workbook = workbookPath ? await xml(workbookPath) : null
  if (!workbookPath || !workbook) throw new Error('No workbook part')
  const parts = await relationships(workbookPath)
  const date1904 = ['1', 'true'].includes(first(workbook, 'workbookPr')?.getAttribute('date1904') ?? '')

  const stringsPart = parts.byType.get('sharedStrings')
  const stringsXml = stringsPart ? await xml(stringsPart) : null
  // A rich-text string is several runs; its phonetic guide (rPh) is not part of the text.
  const strings = stringsXml
    ? all(stringsXml, 'si').map((si) =>
        all(si, 't')
          .filter((t) => t.parentElement?.localName !== 'rPh')
          .map((t) => unescapeText(t.textContent ?? ''))
          .join(''),
      )
    : []

  const stylesPart = parts.byType.get('styles')
  const styles = stylesPart ? await xml(stylesPart) : null
  const customFormats = new Map(
    (styles ? all(styles, 'numFmt') : []).map((f) => [
      Number(f.getAttribute('numFmtId')),
      f.getAttribute('formatCode') ?? '',
    ]),
  )
  const cellFormats = (styles && first(styles, 'cellXfs') ? all(first(styles, 'cellXfs')!, 'xf') : []).map((xf) => {
    const id = Number(xf.getAttribute('numFmtId') ?? 0)
    return customFormats.get(id) ?? BUILT_IN_FORMATS[id]
  })

  // Hidden sheets stay hidden, as in Excel.
  const visible = all(workbook, 'sheet')
    .filter((entry) => !['hidden', 'veryHidden'].includes(entry.getAttribute('state') ?? ''))
    .map((entry) => ({ name: entry.getAttribute('name') ?? '', path: parts.byId.get(relationshipId(entry) ?? '') }))
  // Refused before any sheet is parsed: a workbook too big to draw fails at once, not after seconds of parsing.
  if (inflated + visible.reduce((n, v) => n + (v.path ? sizeOf(v.path) : 0), 0) > MAX_WORKBOOK_BYTES)
    throw new Error('The workbook is too large to draw')

  const sheets: Sheet[] = []
  for (const { name, path } of visible) {
    const sheet = path ? await xml(path) : null
    // A chart sheet or a dialog sheet has no grid to draw.
    if (!sheet || !first(sheet, 'sheetData')) continue
    sheets.push(readSheet(name, sheet))
  }
  if (sheets.length === 0) throw new Error('No sheet to draw')
  return sheets

  function readSheet(name: string, sheet: Document): Sheet {
    // Hidden rows and columns stay hidden, as hidden sheets do: in a Secret meeting the viewer is all a reader gets,
    // and it must not show what the author hid.
    const hiddenColumns = new Set<number>()
    for (const col of all(sheet, 'col')) {
      if (!['1', 'true'].includes(col.getAttribute('hidden') ?? '')) continue
      const max = Math.min(Number(col.getAttribute('max')), MAX_COLUMNS)
      for (let j = Number(col.getAttribute('min')) - 1; j < max; j++) hiddenColumns.add(j)
    }
    const hiddenRows = new Set<number>()
    const rows: (Cell | null)[][] = []
    let truncated = false
    let width = 0
    let rowNumber = 0
    // ponytail: every row is read, even past MAX_ROWS, to know whether anything was left out; bounded by MAX_PART_BYTES.
    for (const row of children(first(sheet, 'sheetData')!, 'row')) {
      rowNumber = Number(row.getAttribute('r')) || rowNumber + 1
      if (['1', 'true'].includes(row.getAttribute('hidden') ?? '')) {
        hiddenRows.add(rowNumber - 1)
        continue
      }
      const cells: (Cell | null)[] = []
      let column = -1
      for (const c of children(row, 'c')) {
        const ref = c.getAttribute('r')
        column = ref ? columnIndex(ref) : column + 1
        if (hiddenColumns.has(column)) continue
        const cell = readCell(c)
        // Only a value counts: Excel writes formatted but empty cells and rows far past the data.
        if (!cell) continue
        if (column >= MAX_COLUMNS || rowNumber > MAX_ROWS) truncated = true
        else cells[column] = cell
      }
      if (cells.length === 0) continue
      rows[rowNumber - 1] = cells
      width = Math.max(width, cells.length)
    }
    // Excel shows the empty rows and cells between the filled ones; so does the table.
    const rowIndexes = Array.from({ length: rows.length }, (_, i) => i).filter((i) => !hiddenRows.has(i))
    const columns = Array.from({ length: width }, (_, j) => j).filter((j) => !hiddenColumns.has(j))
    return {
      name,
      rows: rowIndexes.map((i) => columns.map((j) => rows[i]?.[j] ?? null)),
      rowNumbers: rowIndexes.map((i) => i + 1),
      columns,
      truncated,
    }
  }

  function readCell(c: Element): Cell | null {
    const type = c.getAttribute('t')
    const value = children(c, 'v')[0]?.textContent ?? null
    if (type === 'inlineStr') {
      const text = all(children(c, 'is')[0] ?? c, 't')
        .map((t) => unescapeText(t.textContent ?? ''))
        .join('')
      return text ? { text, numeric: false } : null
    }
    if (value === null || value === '') return null
    if (type === 's') return { text: strings[Number(value)] ?? '', numeric: false }
    if (type === 'b') return { text: value === '1' ? 'TRUE' : 'FALSE', numeric: false }
    if (type === 'str') return { text: unescapeText(value), numeric: false }
    if (type === 'e' || type === 'd') return { text: value, numeric: false }
    const number = Number(value)
    if (!Number.isFinite(number)) return { text: value, numeric: false }
    return { text: formatNumber(number, cellFormats[Number(c.getAttribute('s') ?? 0)], date1904), numeric: true }
  }
}

import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import type { PDFDocumentLoadingTask, PDFPageProxy } from 'pdfjs-dist/legacy/build/pdf.mjs'
import { loadPdfJs } from './pdf'
import { columnName, MAX_COLUMNS, MAX_ROWS, readWorkbook, type Sheet } from './xlsx'

/** The widest a page gets at 100%, the width of a comfortable line of text. */
const MAX_WIDTH = 880
/** Gutter left and right of the page inside the stage. */
const GUTTER = 24
/**
 * The largest canvas iOS Safari draws (4096²); past it the page comes out blank. An A4 page at
 * 880px × 200% on a 2× screen is ~17.5 M pixels, so the drawing resolution is capped there.
 */
const MAX_CANVAS_PIXELS = 16_777_216
/**
 * MSG383 (FE): the file arrived but pdf.js, docx-preview or the XLSX reader cannot draw it — damaged, or written in a
 * way they do not read. Unlike MSG158 it does not ask to try again: the same bytes would fail the same way.
 */
const CANNOT_DISPLAY = 'Trình duyệt không hiển thị được tệp này. Tệp có thể bị hỏng hoặc dùng định dạng chưa hỗ trợ.'

/** The page width at 100%: the stage's width minus the gutters, capped. Follows the window. */
function useFitWidth() {
  const ref = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(0)
  useLayoutEffect(() => {
    const el = ref.current
    if (!el) return
    const observer = new ResizeObserver(() => setWidth(Math.min(MAX_WIDTH, el.clientWidth - 2 * GUTTER)))
    observer.observe(el)
    return () => observer.disconnect()
  }, [])
  return [ref, width] as const
}

/**
 * A PDF, one canvas per page, each drawn only when it comes near the screen (a 200-page file must
 * not draw 200 canvases up front). Reports which page holds the middle of the screen.
 */
export function PdfView({
  blob,
  zoom,
  onPage,
}: {
  blob: Blob
  zoom: number
  onPage: (page: { current: number; total: number }) => void
}) {
  const [ref, fit] = useFitWidth()
  const [pages, setPages] = useState<PDFPageProxy[] | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    // Destroying the loading task frees the document and its worker, loaded or not.
    const open: { task?: PDFDocumentLoadingTask } = {}
    let cancelled = false
    void (async () => {
      try {
        const pdfjs = await loadPdfJs()
        const data = new Uint8Array(await blob.arrayBuffer())
        // Left while pdf.js was still loading: create no worker the cleanup has already missed.
        if (cancelled) return
        open.task = pdfjs.getDocument({ data })
        const doc = await open.task.promise
        // ponytail: every page proxy is fetched up front for its size; fine for meeting papers,
        // switch to per-page sizes on demand if 1000-page files show up.
        const all = await Promise.all(Array.from({ length: doc.numPages }, (_, i) => doc.getPage(i + 1)))
        if (!cancelled) setPages(all)
      } catch {
        if (!cancelled) setFailed(true)
      }
    })()
    return () => {
      cancelled = true
      void open.task?.destroy()
    }
  }, [blob])

  const total = pages?.length ?? 0
  useEffect(() => {
    const stage = ref.current
    if (!stage || total === 0) return
    const report = () => {
      const middle = stage.getBoundingClientRect().top + stage.clientHeight / 2
      const sheets = stage.querySelectorAll<HTMLElement>('.pdf-page')
      let current = 1
      sheets.forEach((sheet, i) => {
        if (sheet.getBoundingClientRect().top <= middle) current = i + 1
      })
      onPage({ current, total })
    }
    report()
    stage.addEventListener('scroll', report, { passive: true })
    return () => stage.removeEventListener('scroll', report)
  }, [ref, total, onPage, zoom, fit])

  return (
    <div className="viewer-scroll" ref={ref}>
      {failed ? (
        <div className="viewer-message">
          <p className="alert alert-error">{CANNOT_DISPLAY}</p>
        </div>
      ) : (
        fit > 0 &&
        pages?.map((page, i) => (
          <PdfPage key={i} page={page} width={fit * zoom} label={`Trang ${i + 1} / ${pages.length}`} />
        ))
      )}
    </div>
  )
}

function PdfPage({ page, width, label }: { page: PDFPageProxy; width: number; label: string }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const [near, setNear] = useState(false)
  const base = page.getViewport({ scale: 1 })
  const height = (width / base.width) * base.height

  useEffect(() => {
    const el = canvas.current
    if (!el) return
    const observer = new IntersectionObserver(([entry]) => setNear(entry.isIntersecting), { rootMargin: '800px 0px' })
    observer.observe(el)
    return () => observer.disconnect()
  }, [])

  useEffect(() => {
    const el = canvas.current
    if (!near || !el) return
    // Drawn at the screen's pixel density, so text stays sharp on a retina display — down to the
    // canvas limit when that would be too many pixels; the CSS size stays the same either way.
    const density = Math.min(window.devicePixelRatio, Math.sqrt(MAX_CANVAS_PIXELS / (width * height)))
    const viewport = page.getViewport({ scale: (width / base.width) * density })
    // pdf.js draws on an opaque canvas (alpha: false), which is solid black between a resize and
    // the end of drawing: dragging the scrollbar fast showed black pages. Hidden until drawn, the
    // page shows its white sheet meanwhile, as a DOCX does.
    el.style.visibility = 'hidden'
    el.width = Math.floor(viewport.width)
    el.height = Math.floor(viewport.height)
    const task = page.render({ canvas: el, viewport })
    task.promise.then(() => (el.style.visibility = ''), () => {})
    return () => {
      task.cancel()
      // Free the bitmap of a page scrolled far away: a long PDF on a phone runs out of canvas memory.
      el.style.visibility = 'hidden'
      el.width = 0
      el.height = 0
    }
  }, [near, page, width, height, base.width])

  return (
    // The label sits on the sheet, not the canvas: a hidden canvas leaves the accessibility tree.
    <div className="pdf-page" style={{ width, height }} role="img" aria-label={label}>
      <canvas ref={canvas} style={{ width, height }} />
    </div>
  )
}

/**
 * docx-preview draws Word's page box; the sheet is the page here. A table wider than the sheet scrolls on its own, so
 * its scrollbar sits under the table rather than at the end of the document. Lives in the shadow root, out of
 * global.css's reach.
 */
const SHEET_STYLE =
  'section.docx { width: auto !important; min-height: 0 !important; padding: 0 !important; background: none !important; box-shadow: none !important; }' +
  ' table { display: block; max-width: 100%; overflow-x: auto; }'

/** A DOCX drawn as one flowing text — no pages, so no page counter (wireframe 7.5b). */
export function DocxView({ blob, zoom }: { blob: Blob; zoom: number }) {
  const [ref, fit] = useFitWidth()
  const body = useRef<HTMLDivElement>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    const el = body.current
    if (!el) return
    let cancelled = false
    let faces: FontFace[] = []
    void (async () => {
      try {
        const { renderAsync } = await import('docx-preview')
        // Drawn off-screen and made safe before it joins the page.
        const target = document.createElement('div')
        await renderAsync(blob, target, undefined, {
          className: 'docx',
          inWrapper: false,
          breakPages: false,
          ignoreLastRenderedPageBreak: true,
          // Word's fixed page width would overflow a phone; the stage sets the width instead.
          ignoreWidth: true,
          ignoreHeight: true,
          // An altChunk is HTML embedded in the file, drawn as a same-origin iframe: it could run script.
          renderAltChunks: false,
        })
        if (cancelled) return
        neutralizeLinks(target)
        faces = embeddedFonts(target)
        faces.forEach((face) => document.fonts.add(face))
        // The file's <style> tags (inside `target`) apply only inside the shadow root, never to the page:
        // a style name like `x}body{display:none}` would otherwise restyle the whole app (SCRUM-131).
        const shadow = el.shadowRoot ?? el.attachShadow({ mode: 'open' })
        const base = document.createElement('style')
        base.textContent = SHEET_STYLE
        shadow.replaceChildren(base, target)
        el.dataset.drawn = ''
      } catch {
        if (!cancelled) setFailed(true)
      }
    })()
    return () => {
      cancelled = true
      el.shadowRoot?.replaceChildren()
      delete el.dataset.drawn
      faces.forEach((face) => document.fonts.delete(face))
    }
  }, [blob])

  return (
    <div className="viewer-scroll" ref={ref}>
      {failed && (
        <div className="viewer-message">
          <p className="alert alert-error">{CANNOT_DISPLAY}</p>
        </div>
      )}
      {/* CSS zoom scales the text with the sheet, as a word processor's zoom does. */}
      <div className="docx-sheet" style={{ width: fit > 0 ? fit : undefined, zoom }} hidden={failed}>
        <div ref={body} />
      </div>
    </div>
  )
}

/**
 * An XLSX as Excel's grid, one sheet at a time, its tabs on top when there are several (SCRUM-285). Values only: what
 * the file saved, as text, so no formula runs and nothing in the file becomes markup.
 */
export function XlsxView({ blob, zoom }: { blob: Blob; zoom: number }) {
  // Kept with the file it was read from, so another file in the same viewer never shows the last one's grid or error.
  const [read, setRead] = useState<{ blob: Blob; sheets: Sheet[] | null } | null>(null)
  const [active, setActive] = useState(0)
  const current = read?.blob === blob ? read : null
  const sheets = current?.sheets ?? null
  const failed = current !== null && current.sheets === null

  useEffect(() => {
    let cancelled = false
    readWorkbook(blob).then(
      (all) => {
        if (cancelled) return
        setRead({ blob, sheets: all })
        setActive(0)
      },
      () => !cancelled && setRead({ blob, sheets: null }),
    )
    return () => {
      cancelled = true
    }
  }, [blob])

  const sheet = sheets?.[active]
  return (
    <div className="viewer-scroll">
      {failed ? (
        <div className="viewer-message">
          <p className="alert alert-error">{CANNOT_DISPLAY}</p>
        </div>
      ) : (
        sheets &&
        sheet && (
          <>
            {sheets.length > 1 && (
              <div className="tabs xlsx-tabs" role="tablist" aria-label="Trang tính">
                {sheets.map((s, i) => (
                  <button
                    key={i}
                    type="button"
                    role="tab"
                    aria-selected={i === active}
                    className={`tab${i === active ? ' tab-active' : ''}`}
                    onClick={() => setActive(i)}
                  >
                    {s.name}
                  </button>
                ))}
              </div>
            )}
            {sheet.truncated && (
              <p className="alert-hint xlsx-note">
                Trang tính lớn: chỉ hiện {MAX_ROWS.toLocaleString('vi-VN')} dòng và {MAX_COLUMNS} cột đầu.
              </p>
            )}
            {/* CSS zoom scales the grid with its text, as Excel's zoom does. */}
            <div className="xlsx-sheet" style={{ zoom }}>
              {sheet.rows.length === 0 ? (
                <p className="xlsx-empty">Trang tính trống.</p>
              ) : (
                <table className="xlsx-table" aria-label={sheet.name}>
                  <thead>
                    <tr>
                      <th aria-hidden="true" />
                      {sheet.columns.map((column) => (
                        <th key={column} scope="col">
                          {columnName(column)}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {sheet.rows.map((row, i) => (
                      <tr key={i}>
                        <th scope="row">{sheet.rowNumbers[i]}</th>
                        {row.map((cell, j) => (
                          <td key={j} className={cell?.numeric ? 'is-number' : undefined}>
                            {cell?.text}
                          </td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </>
        )
      )}
    </div>
  )
}

/**
 * Chrome ignores @font-face inside a shadow root, so a DOCX's embedded fonts join the page's FontFaceSet instead.
 * Only the @font-face rules are taken, rebuilt as FontFace objects: a crafted font name cannot carry any other CSS
 * with it. A face named like one of the app's own fonts is dropped, so a file cannot redraw the app's text.
 */
function embeddedFonts(root: HTMLElement): FontFace[] {
  const unquote = (name: string) => name.trim().replace(/^["']|["']$/g, '')
  const appFonts = new Set(
    getComputedStyle(document.body)
      .fontFamily.split(',')
      .map((f) => unquote(f).toLowerCase()),
  )
  const faces: FontFace[] = []
  root.querySelectorAll('style').forEach((style) => {
    const css = style.textContent ?? ''
    if (!css.includes('@font-face')) return
    const sheet = new CSSStyleSheet()
    sheet.replaceSync(css)
    // Rebuilt below; left in place, an engine that honours @font-face in a shadow root would skip the name check.
    style.remove()
    for (const rule of sheet.cssRules) {
      if (!(rule instanceof CSSFontFaceRule)) continue
      const family = unquote(rule.style.getPropertyValue('font-family'))
      const src = rule.style.getPropertyValue('src')
      if (!family || !src || appFonts.has(family.toLowerCase())) continue
      faces.push(
        new FontFace(family, src, {
          weight: rule.style.getPropertyValue('font-weight') || 'normal',
          style: rule.style.getPropertyValue('font-style') || 'normal',
        }),
      )
    }
  })
  return faces
}

const SAFE_PROTOCOLS = new Set(['http:', 'https:', 'mailto:'])

/**
 * docx-preview copies a hyperlink's target into `href` as written in the file, so an uploaded DOCX
 * could carry `javascript:` and run in our origin, where the access token lives. Keep web, mail and
 * in-document links only; the outside ones open in a new tab, away from the viewer.
 *
 * An in-document link (a table of contents line) scrolls here instead of navigating: the browser cannot find a
 * bookmark inside the shadow root, and the new history entry would drop the state that keeps the viewer open
 * (SCRUM-299).
 */
function neutralizeLinks(root: HTMLElement) {
  root.querySelectorAll('iframe, object, embed, script').forEach((el) => el.remove())
  root.querySelectorAll<HTMLAnchorElement>('a[href]').forEach((a) => {
    const href = a.getAttribute('href') ?? ''
    if (href.startsWith('#')) {
      const bookmark = href.slice(1)
      a.addEventListener('click', (event) => {
        event.preventDefault()
        // `_top` is Word's built-in "Top of the Document": the file holds no bookmark for it.
        const place = bookmark === '_top' ? root : root.querySelector(`[id="${CSS.escape(bookmark)}"]`)
        place?.scrollIntoView()
      })
      return
    }
    let protocol = ''
    try {
      protocol = new URL(href, window.location.href).protocol
    } catch {
      // Not a URL at all: drop it.
    }
    if (!SAFE_PROTOCOLS.has(protocol)) return a.removeAttribute('href')
    a.target = '_blank'
    a.rel = 'noopener noreferrer'
  })
}

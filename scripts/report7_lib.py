"""Helpers shared by scripts/fill_report7.py and the section fillers in scripts/report7_sections/.

A section filler is a module exposing `fill(r: Report)`; it rebuilds ONE section of the Report 7
DOCX from the repo (find the heading, replace_section, add paragraphs / tables / figures), so a
re-run gives the same document.
"""

from __future__ import annotations

import re
import sys
import tempfile
from pathlib import Path

import docx
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Inches, Pt
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
SOURCE = DOCS / "08-reports" / "source" / "Report-7_Final Project Document.docx"

MAX_SIDE_PX = 3600  # Word shows "The picture can't be displayed" for very large bitmaps (10,000 px drawio exports)
_IMG_CACHE = Path(tempfile.gettempdir()) / "report7-images"


def prepare_image(path: Path, rotate: bool = False) -> Path:
    """An embeddable copy of `path`: RGB on white, longest side at most MAX_SIDE_PX (about 570 dpi across the
    6.3 in column, sharp in print), optionally turned 90 degrees so a wide diagram fills a portrait A4 page."""
    Image.MAX_IMAGE_PIXELS = None  # our own diagrams, not untrusted input
    path = Path(path)
    st = path.stat()
    out = _IMG_CACHE / f"{path.stem}-{st.st_size}-{int(st.st_mtime)}{'-rot' if rotate else ''}.png"
    if out.exists():
        return out
    _IMG_CACHE.mkdir(parents=True, exist_ok=True)
    im = Image.open(path)
    if im.mode in ("RGBA", "LA", "P"):
        im = im.convert("RGBA")
        bg = Image.new("RGB", im.size, "white")
        bg.paste(im, mask=im.split()[-1])
        im = bg
    else:
        im = im.convert("RGB")
    if rotate:
        im = im.rotate(90, expand=True)
    if max(im.size) > MAX_SIDE_PX:
        k = MAX_SIDE_PX / max(im.size)
        im = im.resize((round(im.size[0] * k), round(im.size[1] * k)), Image.LANCZOS)
    im.save(out, optimize=True)
    return out


CONTENT_W_IN = 6.3  # A4 portrait, 1in margins
CONTENT_H_IN = 8.6  # leaves room for the caption on the same page
PAGE_BUDGET = 150   # the school's limit for the whole document

BODY_FONT = "Times New Roman"  # house body font; sizes stay as they are


def tnr(run):
    """Point one run at the body font, keeping its size/bold/italic/color."""
    run.font.name = BODY_FONT
    return run


def unify_fonts(doc):
    """Point docDefaults and base styles at Times New Roman (idempotent).

    Only the font name is set; sizes, colors and style-level bold are untouched.
    Filler runs additionally carry the font directly (see new_para/table), so
    content stays TNR even where a style is overridden later.
    """
    # Set docDefaults to Times New Roman so tables/lists/styles never fall back to Calibri
    styles_el = doc.styles.element
    dd = styles_el.find(qn("w:docDefaults"))
    if dd is not None:
        rpr = dd.find(f".//{qn('w:rPr')}")
        if rpr is not None:
            rf = rpr.find(qn("w:rFonts"))
            if rf is None:
                rf = OxmlElement("w:rFonts")
                rpr.insert(0, rf)
            for a in ("asciiTheme", "hAnsiTheme", "eastAsiaTheme", "cstheme"):
                if qn(f"w:{a}") in rf.attrib:
                    del rf.attrib[qn(f"w:{a}")]
            for a in ("ascii", "hAnsi", "eastAsia", "cs"):
                rf.set(qn(f"w:{a}"), BODY_FONT)

    for name in ("Normal", "List Paragraph", "Title", "Caption", "Footer",
                 "Heading 1", "Heading 2", "Heading 3",
                 "Heading 4", "Heading 5", "Heading 6",
                 "Heading 7", "Heading 8", "Heading 9"):
        try:
            st = doc.styles[name]
        except KeyError:
            continue
        st.font.name = BODY_FONT


def _text(el) -> str:
    return "".join(t.text or "" for t in el.iter(qn("w:t")))


def _style(el) -> str:
    ppr = el.find(qn("w:pPr"))
    if ppr is not None:
        st = ppr.find(qn("w:pStyle"))
        if st is not None:
            return st.get(qn("w:val")) or ""
    return ""


def is_heading(el) -> bool:
    return el.tag == qn("w:p") and _style(el).lower().startswith("heading")


def norm(s: str) -> str:
    return re.sub(r"\s+", " ", s).strip().lower()


class Report:
    def __init__(self, path: Path):
        self.doc = docx.Document(str(path))
        self.body = self.doc.element.body
        self.fig = [0, 0]  # chapter, running number

    def children(self):
        return [c for c in self.body.iterchildren() if c.tag != qn("w:sectPr")]

    def find_heading(self, text: str):
        """The unique heading whose normalised text equals `text`."""
        hits = [c for c in self.children() if is_heading(c) and norm(_text(c)) == norm(text)]
        if len(hits) != 1:
            sys.exit(f"heading {text!r}: expected 1 match, found {len(hits)}")
        return hits[0]

    def section(self, heading):
        """Elements after `heading` up to (not including) the next heading."""
        kids = self.children()
        i = kids.index(heading) + 1
        out = []
        while i < len(kids) and not is_heading(kids[i]):
            out.append(kids[i])
            i += 1
        return out

    def until(self, heading, next_heading):
        """Elements between two headings, sub-headings included."""
        kids = self.children()
        return kids[kids.index(heading) + 1: kids.index(next_heading)]

    # ---- builders: return detached elements
    def new_para(self, text="", style=None, align=None, italic=False, bold=False, size=None):
        p = self.doc.add_paragraph()
        if style:
            p.style = self.doc.styles[style]
        if text:
            r = p.add_run(text)
            # never write False: it would override the style (e.g. Heading bold)
            if italic:
                r.italic = True
            if bold:
                r.bold = True
            tnr(r)
            if size:
                r.font.size = Pt(size)
        if align is not None:
            p.alignment = align
        el = p._p
        self.body.remove(el)
        return el

    def heading(self, text: str, level: int):
        return self.new_para(text, style=f"Heading {level}")

    def text(self, text: str, bold=False, italic=False):
        return self.new_para(text, bold=bold, italic=italic)

    def bullets(self, items):
        """Real Word bullet list paragraphs (List Paragraph + numId=2) instead of literal '• ' text."""
        out = []
        for it in items:
            el = self.new_para(it, style="List Paragraph")
            ppr = el.find(qn("w:pPr"))
            if ppr is None:
                ppr = OxmlElement("w:pPr")
                el.insert(0, ppr)
            numPr = OxmlElement("w:numPr")
            ilvl = OxmlElement("w:ilvl")
            ilvl.set(qn("w:val"), "0")
            numId = OxmlElement("w:numId")
            numId.set(qn("w:val"), "2")
            numPr.append(ilvl)
            numPr.append(numId)
            ppr.append(numPr)
            out.append(el)
        return out

    def table(self, header, rows, widths_in=None, size=10):
        """Table Grid table with a shaded bold header row; returns the <w:tbl> element."""
        t = self.doc.add_table(rows=1 + len(rows), cols=len(header))
        t.style = self.doc.styles["Table Grid"]
        for ri, row in enumerate([header] + [list(x) for x in rows]):
            for ci, val in enumerate(row):
                cell = t.cell(ri, ci)
                cell.text = ""
                run = cell.paragraphs[0].add_run(str(val))
                tnr(run)
                run.font.size = Pt(size)
                if ri == 0:
                    run.bold = True
                    shd = OxmlElement("w:shd")
                    shd.set(qn("w:val"), "clear")
                    shd.set(qn("w:fill"), "FFE8E1")
                    cell._tc.get_or_add_tcPr().append(shd)
                if widths_in:
                    cell.width = Inches(widths_in[ci])
        t.rows[0]._tr.get_or_add_trPr().append(OxmlElement("w:tblHeader"))
        el = t._tbl
        self.body.remove(el)
        return el

    def picture_para(self, path: Path, max_h_in: float = CONTENT_H_IN):
        path = prepare_image(path)
        w, h = Image.open(path).size
        width_in = min(CONTENT_W_IN, max_h_in * w / h)
        p = self.doc.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        p.paragraph_format.keep_with_next = True
        p.add_run().add_picture(str(path), width=Inches(width_in))
        el = p._p
        self.body.remove(el)
        return el

    def caption(self, chapter: int, text: str):
        if self.fig[0] != chapter:
            self.fig = [chapter, 0]
        self.fig[1] += 1
        return self.new_para(f"Figure {chapter}.{self.fig[1]}: {text}",
                             align=WD_ALIGN_PARAGRAPH.CENTER, italic=True, size=10)

    def figure(self, chapter: int, path: Path, text: str, max_h_in: float = CONTENT_H_IN):
        """Picture and caption. Lower `max_h_in` when a heading and text must share the page with the picture."""
        if not path.exists():
            sys.exit(f"missing diagram: {path}")
        return [self.picture_para(path, max_h_in), self.caption(chapter, text)]

    # ---- placement
    def replace_section(self, heading, new_elements):
        """Drop what sits under `heading` (to the next heading) and put `new_elements` there."""
        for el in self.section(heading):
            self.body.remove(el)
        self.insert_after(heading, new_elements)

    def replace_until(self, heading, next_heading, new_elements):
        """Same, but also drops sub-headings up to `next_heading`."""
        for el in self.until(heading, next_heading):
            self.body.remove(el)
        self.insert_after(heading, new_elements)

    def insert_after(self, anchor, elements):
        for el in elements:
            anchor.addnext(el)
            anchor = el

    def replace_first_image(self, heading, path: Path, chapter: int, text: str):
        """Swap the template's sample picture for ours, keep the rest of the section."""
        slot = next((e for e in self.section(heading)
                     if e.tag == qn("w:p") and list(e.iter(qn("w:drawing")))), None)
        if slot is None:
            sys.exit(f"no image slot under {_text(heading)!r}")
        pic, cap = self.figure(chapter, path, text)
        slot.addnext(pic)
        pic.addnext(cap)
        self.body.remove(slot)
        nxt = cap.getnext()
        if nxt is not None and nxt.tag == qn("w:p") and not _text(nxt).strip() \
                and not list(nxt.iter(qn("w:drawing"))):
            self.body.remove(nxt)

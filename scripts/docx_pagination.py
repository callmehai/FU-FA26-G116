"""Keep report pages tidy in Word and PDF without changing a word of content.

    python scripts/docx_pagination.py <file.docx> [...]     # edits word/document.xml in place, idempotent

- a table header, a band row and a bold label never stay alone at the bottom of a page;
- a picture keeps its introduction, caption and "View the full-size image" link;
- a short table row is not split over two pages;
- text and pictures get a small gap from the table above or below them.
"""

from __future__ import annotations

import re
import shutil
import sys
import zipfile
from pathlib import Path

from lxml import etree

W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"
GAP = 120  # twips
SHORT_ROW = 350  # characters; longer rows may split, or the page above would stay half empty
CAPTION = re.compile(r"^(Figure|Hình)\s+[\w.]+\s*[:.]|^View the full-size image")


def q(tag: str) -> str:
    return f"{{{W}}}{tag}"


def text(el) -> str:
    return "".join(t.text or "" for t in el.iter(q("t"))).strip()


def has_picture(el) -> bool:
    return next(el.iter(q("drawing"), q("pict")), None) is not None


def _ppr(p):
    ppr = p.find(q("pPr"))
    if ppr is None:
        ppr = etree.Element(q("pPr"))
        p.insert(0, ppr)
    return ppr


def keep_next(p):
    ppr = _ppr(p)
    el = ppr.find(q("keepNext"))
    if el is None:
        el = etree.Element(q("keepNext"))
        ppr.insert(1 if ppr.find(q("pStyle")) is not None else 0, el)
    el.attrib.pop(q("val"), None)


# CT_PPr children that come before w:spacing
_BEFORE_SPACING = {q(t) for t in ("pStyle", "keepNext", "keepLines", "pageBreakBefore", "framePr", "widowControl",
                                  "numPr", "suppressLineNumbers", "pBdr", "shd", "tabs", "suppressAutoHyphens",
                                  "kinsoku", "wordWrap", "overflowPunct", "topLinePunct", "autoSpaceDE",
                                  "autoSpaceDN", "bidi", "adjustRightInd", "snapToGrid")}


class Styles:
    def __init__(self, root):
        self.by_id = {s.get(q("styleId")): s for s in root.iter(q("style"))} if root is not None else {}
        self.default = next((i for i, s in self.by_id.items()
                             if s.get(q("type")) == "paragraph" and s.get(q("default")) in ("1", "true")), None)
        self.doc_default = root.find(f"{q('docDefaults')}/{q('pPrDefault')}/{q('pPr')}") if root is not None else None

    def spacing(self, p, side: str) -> int:
        ppr = p.find(q("pPr"))
        ps = ppr.find(q("pStyle")) if ppr is not None else None
        sid, places = (ps.get(q("val")) if ps is not None else self.default), [ppr]
        while sid in self.by_id:
            s = self.by_id[sid]
            places.append(s.find(q("pPr")))
            based = s.find(q("basedOn"))
            sid = based.get(q("val")) if based is not None else None
        for place in [*places, self.doc_default]:
            sp = place.find(q("spacing")) if place is not None else None
            if sp is not None and sp.get(q(side)) is not None:
                return int(float(sp.get(q(side))))
        return 0


def _gap(p, side: str, styles: Styles):
    if styles.spacing(p, side) >= GAP:
        return
    ppr = _ppr(p)
    sp = ppr.find(q("spacing"))
    if sp is None:
        sp = etree.Element(q("spacing"))
        at = next((i for i, c in enumerate(ppr) if c.tag not in _BEFORE_SPACING), len(ppr))
        ppr.insert(at, sp)
    sp.set(q(side), str(GAP))


def _all_bold(el) -> bool:
    runs = [r for r in el.iter(q("r")) if text(r)]
    return bool(runs) and all(
        (b := r.find(f"{q('rPr')}/{q('b')}")) is not None and b.get(q("val")) not in ("0", "false") for r in runs)


def _is_bold_label(p) -> bool:
    t = text(p)
    if not t or len(t) > 90:
        return False
    ps = p.find(f"{q('pPr')}/{q('pStyle')}")
    if ps is not None and re.match(r"(Heading|u)\d", ps.get(q("val")) or ""):
        return True
    return _all_bold(p)


def _fix_table(tbl):
    rows = tbl.findall(q("tr"))
    for i, row in enumerate(rows):
        if has_picture(row):
            continue
        cells = [text(c) for c in row.findall(q("tc"))]
        if len(text(row)) <= SHORT_ROW:
            trpr = row.find(q("trPr"))
            if trpr is None:
                trpr = etree.Element(q("trPr"))
                prior = row.find(q("tblPrEx"))
                row.insert(0 if prior is None else 1, trpr)
            if trpr.find(q("cantSplit")) is None:
                trpr.insert(0, etree.Element(q("cantSplit")))
        # the header row, and a band row that only names the rows under it, stay with the next row
        band = len(cells) == 1 or (len(cells) > 2 and sum(map(bool, cells)) == 1) or (
            _all_bold(row) and i + 1 < len(rows) and not _all_bold(rows[i + 1]))
        if i + 1 < len(rows) and (i == 0 or band) and len(text(row)) <= SHORT_ROW:
            for p in row.iter(q("p")):
                keep_next(p)


def tidy(body, styles_root=None):
    styles = Styles(styles_root)
    items = [e for e in body if e.tag in (q("p"), q("tbl"), q("sdt"))]
    for i, e in enumerate(items):
        nxt = items[i + 1] if i + 1 < len(items) else None
        prev = items[i - 1] if i else None
        if e.tag != q("p"):  # a table, or a content control that may hold some
            for tbl in [e] if e.tag == q("tbl") else e.iter(q("tbl")):
                if len(tbl.findall(q("tr"))) > 1:
                    _fix_table(tbl)
            continue
        if nxt is None:
            continue
        t, pic = text(e), has_picture(e)
        if not t and not pic:
            continue
        nxt_text, nxt_pic = text(nxt), has_picture(nxt)
        before_table, before_p = nxt.tag == q("tbl"), nxt.tag == q("p")
        caption = bool(CAPTION.match(t))
        if pic:
            if before_p and CAPTION.match(nxt_text):
                keep_next(e)
        elif caption:
            if before_p and nxt_text.startswith("View the full-size image"):
                keep_next(e)
        elif before_table or _is_bold_label(e) or (t.endswith(":") and len(t) <= 250) or (
                before_p and nxt_pic and not nxt_text and len(t) <= 400):
            keep_next(e)
            if before_p and not nxt_text and not nxt_pic and i + 2 < len(items) and items[i + 2].tag == q("tbl"):
                keep_next(nxt)  # an empty line between a label and its table
        if prev is not None and (prev.tag == q("tbl") or (pic and CAPTION.match(text(prev)))):
            _gap(e, "before", styles)
        if caption and (before_table or (nxt_text and not CAPTION.match(nxt_text)
                                         and styles.spacing(nxt, "before") < GAP)):
            _gap(e, "after", styles)


def tidy_file(path: Path) -> bool:
    with zipfile.ZipFile(path) as z:
        old = z.read("word/document.xml")
        root = etree.fromstring(old)
        before = etree.tostring(root)
        styles = etree.fromstring(z.read("word/styles.xml"))
        words = text(root)
        tidy(root.find(q("body")), styles)
        if text(root) != words:
            raise SystemExit(f"{path}: text changed, not written")
        if etree.tostring(root) == before:
            return False
        new = etree.tostring(root, xml_declaration=True, encoding="UTF-8", standalone=True)
        tmp = path.with_suffix(".tmp")
        with zipfile.ZipFile(tmp, "w") as out:
            for info in z.infolist():
                out.writestr(info, new if info.filename == "word/document.xml" else z.read(info.filename),
                             compress_type=info.compress_type)
    shutil.move(tmp, path)
    return True


if __name__ == "__main__":
    for name in sys.argv[1:]:
        print(name, "updated" if tidy_file(Path(name)) else "already tidy")

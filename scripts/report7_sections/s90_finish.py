"""Last filler: footer, space above headings, figure numbering in document order.

- footer: the template says "ProjectCode" and a fixed " / 28" pages; use the real name and a NUMPAGES field;
- captions "Figure N.M: ..." are renumbered per chapter in the order they appear, so fillers that
  add figures to the same chapter never produce two "Figure 3.1".
"""

from __future__ import annotations

import re
from copy import deepcopy

from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Pt
from docx.text.paragraph import Paragraph

from report7_lib import Report, _text

CAP = re.compile(r"^Figure (\d+)\.\d+:")


def _fix_footer(r: Report):
    doc = r.doc
    # Never touch sec.footer (python-docx creates a new empty footer part for
    # sections without one); work on the raw sectPr references instead.
    RID = qn("r:id")
    done_parts: set[str] = set()

    def fix_part(part):
        for t in part.element.iter(qn("w:t")):
            if "ProjectCode" in (t.text or ""):
                t.text = "TrustCabinet – Final Project Document"
            elif (t.text or "").strip() == "/ 28":
                run = t.getparent()
                t.text = " / "
                for kind, txt in (("begin", None), ("instr", " NUMPAGES "), ("separate", None), ("text", "1"), ("end", None)):
                    nr = deepcopy(run)
                    for c in list(nr):
                        if c.tag != qn("w:rPr"):
                            nr.remove(c)
                    if kind == "instr":
                        e = OxmlElement("w:instrText")
                        e.set(qn("xml:space"), "preserve")
                        e.text = txt
                    elif kind == "text":
                        e = OxmlElement("w:t")
                        e.text = txt
                    else:
                        e = OxmlElement("w:fldChar")
                        e.set(qn("w:fldCharType"), kind)
                    nr.append(e)
                    run.addnext(nr)
                    run = nr

    def part_text(rId):
        try:
            part = doc.part.rels[rId].target_part
        except KeyError:
            return None, None
        txt = "".join(t.text or "" for t in part.element.iter(qn("w:t"))).strip()
        return part, txt

    # 1. fix every footer part that carries content (normally just footer1.xml)
    for sp in [r.body.find(qn("w:sectPr"))] + [
            p.find(qn("w:pPr")).find(qn("w:sectPr"))
            for p in r.body.iter(qn("w:p"))
            if p.find(qn("w:pPr")) is not None and p.find(qn("w:pPr")).find(qn("w:sectPr")) is not None]:
        if sp is None:
            continue
        for ref in sp.findall(qn("w:footerReference")):
            rId = ref.get(RID)
            if rId in done_parts:
                continue
            done_parts.add(rId)
            part, _ = part_text(rId)
            if part is not None:
                fix_part(part)

    # 2. drop references to EMPTY footer parts on every section but the first,
    # so those sections inherit the real footer instead of showing nothing
    sectprs = [p.find(qn("w:pPr")).find(qn("w:sectPr"))
               for p in r.body.iter(qn("w:p"))
               if p.find(qn("w:pPr")) is not None and p.find(qn("w:pPr")).find(qn("w:sectPr")) is not None]
    body_sp = r.body.find(qn("w:sectPr"))
    if body_sp is not None:
        sectprs.append(body_sp)
    for sp in sectprs[1:]:
        for ref in list(sp.findall(qn("w:footerReference"))):
            _, txt = part_text(ref.get(RID))
            if txt == "":
                sp.remove(ref)


def _renumber_figures(r: Report):
    count: dict[str, int] = {}
    for p in r.body.iter(qn("w:p")):
        m = CAP.match(_text(p).strip())
        if not m:
            continue
        ch = m.group(1)
        count[ch] = count.get(ch, 0) + 1
        first = next(iter(p.iter(qn("w:t"))))
        first.text = CAP.sub(f"Figure {ch}.{count[ch]}:", first.text, count=1)


def _one_page_sequence(r: Report):
    """The template's last sectPr restarts numbering at 1; once s00 adds landscape sections before it, that
    restart lands mid-Chapter 4. Numbering already starts at 1 by default, so drop every restart."""
    for sp in r.body.iter(qn("w:sectPr")):
        pg = sp.find(qn("w:pgNumType"))
        if pg is not None and pg.get(qn("w:start")) is not None:
            del pg.attrib[qn("w:start")]


# Space above each heading, in step with Reports 1-4 and 6 (Heading 1 12 pt, lower levels a few points): the
# 8 pt a body paragraph leaves below it already separates the heading, and 24/18 pt made Report 7 look gappy.
HEADING_SPACE_PT = {"Heading 1": 12, "Heading 2": 6, "Heading 3": 6, "Heading 4": 6, "Heading 5": 6}
HEADING_AFTER_PT = 3  # a little air between a heading and its first line, the same on every level


def _heading_spacing(r: Report):
    """Space above headings is set on the styles; a direct "before = 0" a filler or the template left on a
    heading would override it, so that override is removed."""
    for name, pt in HEADING_SPACE_PT.items():
        try:
            style = r.doc.styles[name]
        except KeyError:
            continue
        style.paragraph_format.space_before = Pt(pt)
        style.paragraph_format.space_after = Pt(HEADING_AFTER_PT)
    for p in r.doc.paragraphs:
        if p.style is not None and p.style.name in HEADING_SPACE_PT:
            p.paragraph_format.space_before = None
            # a colour left on a run by the template (dark blue on "3. Future Work") would set one heading apart
            for color in list(p._p.iter(qn("w:color"))):
                color.getparent().remove(color)


def _break_paragraphs_to_headings(r: Report) -> int:
    """An empty paragraph holding only a page break, followed by a heading, becomes "page break before" on that
    heading. Otherwise, when the text or table above fills its page exactly, the empty paragraph lands alone on
    the next page and the break leaves that page blank."""
    n = 0
    for p in list(r.body.iter(qn("w:p"))):
        if _text(p).strip():
            continue
        brs = [b for b in p.iter(qn("w:br")) if b.get(qn("w:type")) == "page"]
        if not brs:
            continue
        runs_ok = all(c.tag in (qn("w:pPr"), qn("w:r")) for c in p)
        parts_ok = all(c.tag in (qn("w:rPr"), qn("w:br"), qn("w:lastRenderedPageBreak"))
                       for run in p.findall(qn("w:r")) for c in run)
        nxt = p.getnext()
        if not (runs_ok and parts_ok and nxt is not None and nxt.tag == qn("w:p")):
            continue
        heading = Paragraph(nxt, r.doc._body)
        if heading.style is None or not heading.style.name.startswith("Heading"):
            continue
        heading.paragraph_format.page_break_before = True
        p.getparent().remove(p)
        n += 1
    return n


def fill(r: Report):
    _fix_footer(r)
    _heading_spacing(r)
    print(f"  page-break paragraphs moved onto headings: {_break_paragraphs_to_headings(r)}")
    _renumber_figures(r)
    _one_page_sequence(r)

"""After the figures are numbered: a "View the full-size image on Google Drive" line under every diagram.

Reports 2, 3 and 4 put that line under each diagram, linked to the full-size image on Drive. Report 7 shows the
same diagrams, so each one gets the same link: the picture is matched against the pictures of those reports (the
Drive file ids live only there), and the line is copied under the caption. A picture no report links (a wireframe,
the cover logo) gets no line. Idempotent: a caption already followed by the line is left alone.
"""

from __future__ import annotations

import io
import re

from docx import Document
from docx.opc.constants import RELATIONSHIP_TYPE as RT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from PIL import Image, ImageChops, ImageStat

Image.MAX_IMAGE_PIXELS = None  # Report 4 holds diagrams past the default bomb limit; all are our own files

from report7_lib import DOCS, Report, _text

LINK_TEXT = "View the full-size image on Google Drive"
SOURCES = ["Report_2_Project_Management_Plan.docx", "Report_3_Software_Requirement_Specification.docx",
           "Report-4_Software Design Specification.docx"]
# State machines appear in no other report; their Drive copies sit in Diagrams / State machine (same bytes as the repo).
DRIVE_ONLY = {
    "SM-01_Meeting.png": "1GaGWtRO0iTQzbl06qzEYDTCFYMFX343l",
    "SM-02_Agenda.png": "1vBdgWq4ABipj0JIvA_TyebI9y8phOtlN",
    "SM-08_Voting.png": "1rn91iYkrk1UQ3mkzc37Zj9bYh7NK7dVU",
    "SM-12_MeetingSummary.png": "17ewlnnuXJXj3GXa2GAhGxxJUCA5tY5TB",
    "SM-13_Minutes.png": "12zLRfnO-1fWd_7EMW5W4GqjYEe58dMzu",
}
LINK = re.compile(r"^View the full-size (image|Figure (\S+) overview) on Google Drive$")
MAX_DIFF = 6.0  # mean grey-level difference (0-255) on a 48x48 thumbnail; same diagram scores ~0-2
CAP = re.compile(r"^Figure \d+(\.\d+)?:")


def _thumb(blob: bytes):
    im = Image.open(io.BytesIO(blob))
    im = im.convert("RGBA")
    bg = Image.new("RGBA", im.size, "white")
    bg.alpha_composite(im)
    g = bg.convert("L")
    return g.size[0] / g.size[1], g.resize((48, 48))


def _blob_of(para, part):
    for blip in para.iter(qn("a:blip")):
        rid = blip.get(qn("r:embed"))
        if rid and rid in part.rels:
            return part.rels[rid].target_part.blob
    return None


def _linked_pictures():
    """(aspect, thumbnail, url) for every picture a source report links to Drive."""
    out = []
    for name in SOURCES:
        doc = Document(str(DOCS / "08-reports" / "source" / name))
        part = doc.part
        paras = list(doc.element.body.iter(qn("w:p")))
        for p in paras:
            m = LINK.match(_text(p).strip())
            if not m:
                continue
            h = p.find(qn("w:hyperlink"))
            rid = h.get(qn("r:id")) if h is not None else None
            if not rid or rid not in part.rels:
                continue
            url = part.rels[rid].target_ref
            prev, blob = p.getprevious(), None
            if m.group(2):  # Report 4 splits a big class diagram: the overview is the picture above "Figure X:"
                cap = next((q for q in paras if _text(q).strip().startswith(f"Figure {m.group(2)}:")), None)
                prev = cap.getprevious() if cap is not None else None
            for _ in range(3):  # picture, caption, link: the picture is one or two paragraphs up
                if prev is None:
                    break
                blob = _blob_of(prev, part)
                if blob:
                    break
                prev = prev.getprevious()
            if blob:
                try:
                    a, t = _thumb(blob)
                except Exception:
                    continue
                out.append((a, t, url))
    for name, fid in DRIVE_ONLY.items():
        a, t = _thumb((DOCS / "10-statemachine" / name).read_bytes())
        out.append((a, t, f"https://drive.google.com/file/d/{fid}/view"))
    return out


def _diff(a, b) -> float:
    return ImageStat.Stat(ImageChops.difference(a, b)).mean[0]


def _match(blob: bytes, linked):
    try:
        a, t = _thumb(blob)
    except Exception:
        return None
    # Report 7 turns wide diagrams a quarter turn to fit a portrait page
    tries = ((a, t), (1 / a, t.rotate(90)), (1 / a, t.rotate(-90)))
    best, url = MAX_DIFF, None
    for la, lt, lu in linked:
        for aspect, thumb in tries:
            if abs(aspect - la) / la > 0.08:
                continue
            d = _diff(thumb, lt)
            if d < best:
                best, url = d, lu
    return url


def _link_para(r: Report, url: str):
    rid = r.doc.part.relate_to(url, RT.HYPERLINK, is_external=True)
    p = OxmlElement("w:p")
    ppr = OxmlElement("w:pPr")
    sp = OxmlElement("w:spacing")
    sp.set(qn("w:after"), "0")
    jc = OxmlElement("w:jc")
    jc.set(qn("w:val"), "center")
    ppr.append(sp)
    ppr.append(jc)
    p.append(ppr)
    h = OxmlElement("w:hyperlink")
    h.set(qn("r:id"), rid)
    run = OxmlElement("w:r")
    rpr = OxmlElement("w:rPr")
    for tag, attr, val in (("w:rFonts", "w:ascii", "Times New Roman"), ("w:color", "w:val", "0563C1"),
                           ("w:u", "w:val", "single")):
        e = OxmlElement(tag)
        e.set(qn(attr), val)
        if tag == "w:rFonts":
            e.set(qn("w:hAnsi"), "Times New Roman")
        rpr.append(e)
    run.append(rpr)
    t = OxmlElement("w:t")
    t.text = LINK_TEXT
    run.append(t)
    h.append(run)
    p.append(h)
    return p


def fill(r: Report):
    linked = _linked_pictures()
    part = r.doc.part
    added = kept = 0
    missing = []
    for p in list(r.body.iter(qn("w:p"))):
        blob = _blob_of(p, part)
        if not blob:
            continue
        cap = p.getnext()
        if cap is None or cap.tag != qn("w:p") or not CAP.match(_text(cap).strip()):
            continue
        nxt = cap.getnext()
        if nxt is not None and nxt.tag == qn("w:p") and _text(nxt).strip() == LINK_TEXT:
            kept += 1
            continue
        url = _match(blob, linked)
        if url:
            cap.addnext(_link_para(r, url))
            added += 1
        else:
            missing.append(_text(cap).strip()[:70])
    print(f"  source links: {added} added, {kept} already there ({len(linked)} linked pictures in Reports 2-4)")
    for m in missing:
        print(f"  no linked source: {m}")

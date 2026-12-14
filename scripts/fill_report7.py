"""Fill Report 7 (Final Project Document) from the repo.

Source of truth: docs/08-reports/README.md -- the DOCX in docs/08-reports/source/ is edited,
never a Markdown snapshot. Report 7 is the template of the school and only collects what Reports
1-6 already hold. Each section is rebuilt by one filler in scripts/report7_sections/ (files run in
name order, each exposing `fill(r)`), so a run is idempotent and sections can be written in
parallel. Report 7 carries only 2-4 representative class and sequence diagrams; the full set stays in Report 4.
The fillers, not the DOCX, are the source: a --write rebuilds every section, so hand edits in Word are lost.

Usage:
    python scripts/fill_report7.py                        # dry run
    python scripts/fill_report7.py --output /tmp/R7.docx  # write a copy
    python scripts/fill_report7.py --write                # modify the source in place
    python scripts/fill_report7.py --only s00_diagrams    # run a subset of fillers
Then:
    python scripts/check_report7.py --update-toc          # TOC, page budget, leftovers
"""

from __future__ import annotations

import argparse
import importlib.util
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from docx.oxml import OxmlElement  # noqa: E402
from docx.oxml.ns import qn  # noqa: E402

from docx_pagination import tidy  # noqa: E402
from report7_lib import SOURCE, Report, _text, unify_fonts  # noqa: E402

WP = "{http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing}docPr"


def load_fillers(only):
    out = []
    for f in sorted((HERE / "report7_sections").glob("s*.py")):
        if only and f.stem not in only:
            continue
        spec = importlib.util.spec_from_file_location(f.stem, f)
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        out.append((f.stem, mod))
    return out


def finish_pictures(r: Report):
    """Unique drawing ids (python-docx restarts them) and alt text taken from the caption below."""
    n = 0
    for para in r.body.iter(qn("w:p")):
        for dp in para.iter(WP):
            n += 1
            dp.set("id", str(n))
            nxt = para.getnext()
            cap = _text(nxt).strip() if nxt is not None and nxt.tag == qn("w:p") else ""
            if cap.startswith("Figure ") and not dp.get("descr"):
                dp.set("descr", cap)
            elif n == 1 and not dp.get("descr"):
                dp.set("descr", "FPT University logo")  # the template's cover logo has no caption


def drop_unused_images(r: Report) -> int:
    """Remove image parts no drawing points at any more: a rebuild replaces pictures, and python-docx keeps
    the old parts related, so the file would otherwise grow with every run."""
    used = {v for el in r.body.iter() for k, v in el.attrib.items()
            if k in (qn("r:embed"), qn("r:link"), qn("r:id"))}
    part = r.doc.part
    drop = [rid for rid, rel in part.rels.items() if rel.reltype.endswith("/image") and rid not in used]
    for rid in drop:
        part.drop_rel(rid)
    return len(drop)


COMMENT_MARKS = ("w:commentRangeStart", "w:commentRangeEnd")


def _top(r: Report, el):
    """The body child (paragraph or table) that holds `el`."""
    while el.getparent() is not r.body:
        el = el.getparent()
    return el


def capture_comments(r: Report):
    """Where each Word comment sits before the rebuild, then strip its marks from the body.

    A filler replaces whole sections, so the marks of a review comment would vanish with the old text while the
    comment itself stays in comments.xml. For each comment this records the text of the paragraph or table it
    marks (for a picture, the caption under it) and the headings above it, nearest first."""
    from report7_lib import is_heading
    saved = []
    for start in list(r.body.iter(qn("w:commentRangeStart"))):
        cid = start.get(qn("w:id"))
        top = _top(r, start)
        key, picture = _text(top).strip(), False
        if not key and top.getnext() is not None:
            key, picture = _text(top.getnext()).strip(), True
        heads, el = [], top.getprevious()
        while el is not None:
            if is_heading(el):
                heads.append(_text(el).strip())
            el = el.getprevious()
        saved.append((cid, key, picture, heads))
    for tag in COMMENT_MARKS:
        for m in list(r.body.iter(qn(tag))):
            m.getparent().remove(m)
    for ref in list(r.body.iter(qn("w:commentReference"))):
        run = ref.getparent()
        run.getparent().remove(run)
    return saved


def reattach_comments(r: Report, saved) -> list[str]:
    """Put each comment back on the paragraph that now says the same thing (same opening words); when that text was
    rewritten beyond recognition or removed, on the nearest heading above it that still exists."""
    from report7_lib import is_heading, norm
    kids = r.children()
    by_text = {}
    for k in kids:
        by_text.setdefault(norm(_text(k))[:60], k)
    headings = {norm(_text(k)): k for k in kids if is_heading(k)}
    report = []
    for cid, key, picture, heads in saved:
        target, how = None, "text"
        if key:
            target = by_text.get(norm(key)[:60])
            if target is not None and picture and target.getprevious() is not None:
                target = target.getprevious()
        if target is None:
            how = "heading"
            target = next((headings[norm(h)] for h in heads if norm(h) in headings), None)
        if target is None:
            report.append(f"comment {cid}: no place found, left unanchored")
            continue
        paras = list(target.iter(qn("w:p"))) if target.tag == qn("w:tbl") else [target]
        first, last = paras[0], paras[-1]
        s = OxmlElement("w:commentRangeStart")
        s.set(qn("w:id"), cid)
        ppr = first.find(qn("w:pPr"))
        if ppr is not None:
            ppr.addnext(s)
        else:
            first.insert(0, s)
        e = OxmlElement("w:commentRangeEnd")
        e.set(qn("w:id"), cid)
        last.append(e)
        run = OxmlElement("w:r")
        ref = OxmlElement("w:commentReference")
        ref.set(qn("w:id"), cid)
        run.append(ref)
        last.append(run)
        if how == "heading":
            report.append(f"comment {cid}: its text changed or was removed, now on heading {_text(target).strip()[:50]!r}")
    return report


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--source", type=Path, default=SOURCE)
    ap.add_argument("--output", type=Path, help="write a copy here")
    ap.add_argument("--write", action="store_true", help="modify the source in place")
    ap.add_argument("--only", nargs="*", help="filler names to run, e.g. s00_diagrams")
    args = ap.parse_args()

    r = Report(args.source)
    unify_fonts(r.doc)
    comments = capture_comments(r)
    for name, mod in load_fillers(args.only):
        print(f"filler {name}")
        mod.fill(r)
    finish_pictures(r)
    for line in reattach_comments(r, comments):
        print(line)
    print(f"review comments kept: {len(comments)}")
    print(f"unused images dropped: {drop_unused_images(r)}")
    print(f"figures in document: {len(list(r.body.iter(qn('w:drawing'))))}")
    tidy(r.body, r.doc.styles.element)
    target = args.source if args.write else args.output
    if target is None:
        print("dry run: nothing written (use --output or --write)")
        return
    r.doc.save(str(target))
    print(f"wrote {target}")


if __name__ == "__main__":
    main()

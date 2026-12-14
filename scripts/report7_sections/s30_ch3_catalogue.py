"""Chapter 3 catalogue: entity purposes, actors, UC inventory, screen descriptions, external services, background jobs.

Entity purposes, the UC inventory and the screen list are read from Report 3 (the SRS), shortened to one line each.
Chapter 3 is business language, so no vendor or technology names appear here.
"""

from __future__ import annotations

import re

import docx
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

from report7_lib import DOCS, Report, _text, is_heading

REPORT3 = DOCS / "08-reports" / "source" / "Report_3_Software_Requirement_Specification.docx"

FEATURES = {
    "FE-01": "Authentication & Account Security",
    "FE-02": "User & Profile Management",
    "FE-03": "Role-Based Access Control",
    "FE-04": "Meeting Management",
    "FE-05": "Agenda Management",
    "FE-06": "Meeting Participant Management",
    "FE-07": "Personal Document Library & Meeting Document Management",
    "FE-08": "Online Meeting Room Management",
    "FE-09": "Meeting Recording",
    "FE-10": "Transcription, Speaker Identification & Meeting Summary",
    "FE-11": "Voting Management",
    "FE-12": "Meeting Minutes & Approval",
    "FE-13": "Email & In-App Notification",
    "FE-14": "Reporting & Statistics",
    "FE-15": "Working Calendar & Meeting Time Search",
}

ACTORS = [
    ("Guest", "An external person without an internal account, invited to one specific meeting by name and email. "
              "The Guest verifies the invited email and then uses only the permitted functions of that meeting."),
    ("Member", "An internal user whose system role may create meetings; creates, updates, submits for approval, "
               "publishes, reschedules and cancels the meetings they organise."),
    ("Approver", "A system-authorised user assigned to one meeting approval request who approves it or rejects it with a reason. "
                 "The approval permission alone does not give access to every meeting."),
    ("System Admin", "Manages user accounts, roles, permissions and system-wide configuration, and reads the audit log."),
    ("Chair", "The user chairing one meeting: starts and ends it, runs the agenda, opens and closes votes and records "
              "their conclusions, moderates the online room, approves or returns the minutes."),
    ("Secretary", "The user supporting one meeting: prepares the agenda, manages the roster, attendance and documents, "
                  "takes notes, records or uploads audio, reviews transcripts and summaries, and prepares and submits the minutes."),
    ("Participant", "An internal user invited to one meeting: responds to the invitation, joins the online room, reads "
                    "and comments on documents, votes, and reads the issued minutes."),
    ("Identity provider (Google)", "Secondary actor. Confirms the identity of a user who signs in with a Google account (UC-02)."),
    ("Email delivery service", "Secondary actor. Delivers password-reset messages, meeting invitations, guest verification "
                               "codes and notification emails."),
]

EXTRA_SCREENS = []  # All 66 screens (1.1 to 15.7) are now documented in Report 3's screen table.

SCREEN_FIXES = {}

EXTERNAL = [
    ("Google sign-in", "Browser → Google → TrustCabinet",
     "The user authenticates with their Google account in a Google pop-up; TrustCabinet then checks the returned identity "
     "proof (issuer, audience, expiry, verified email) and signs the user in, linking the account by verified email on first use."),
    ("Email delivery", "TrustCabinet → email delivery service",
     "Sends meeting invitations (with a calendar file), password-reset links, guest verification codes and notification emails. "
     "Invitations wait in a queue and are retried when delivery fails."),
    ("Media server (online room)", "TrustCabinet ↔ media server ↔ Browser",
     "Carries the live audio, video and screen sharing of the online room. TrustCabinet issues each authorised person a "
     "short-lived room access, reads the room events (joined, left, screen shared) and closes the room or removes a person "
     "whose access has ended."),
    ("Speech recognition", "TrustCabinet → speech service (own server)",
     "Turns recorded meeting audio into a Vietnamese transcript with separated speakers and, for people who consented to "
     "Voice ID, suggests the speaker name. It runs on the team's own server; audio does not leave the system."),
    ("Language model (AI draft)", "TrustCabinet → language model (own server)",
     "Writes the three-section draft of the meeting content from the transcript, the agenda and the vote results. "
     "Text only is sent and all processing stays on the team's own server."),
    ("File storage", "TrustCabinet ↔ object storage (internal)",
     "Keeps the bytes of personal and meeting documents and recordings in an internal store. TrustCabinet reads a file back "
     "only after checking the permission of the caller."),
]

JOBS = [  # names, order and JOB ids of Report 3's background job table
    ("Process notifications (JOB-01)", "Scheduled", "Every 5 seconds: creates the meeting reminders that are due and pushes new in-app notifications to connected users."),
    ("Deliver queued emails (JOB-02)", "Queue", "Every 5 seconds, when email is enabled: sends the queued meeting invitation and notification emails and retries failed ones under the retry policy."),
    ("Erase expired recordings (JOB-03)", "Scheduled", "Every 15 minutes: erases recordings and per-microphone sentences whose retention period has run out, and saves a room-microphone take that was left open for hours."),
    ("Cancel or end overdue meetings (JOB-04)", "Scheduled", "Every 15 minutes: cancels meetings nobody started a day after their planned start and ends meetings nobody ended 24 hours after their planned end (BR-029, BR-027)."),
    ("Remove expired personal data (JOB-05)", "Scheduled", "At start-up and then hourly: removes orphaned audio files, vote drafts of cancelled meetings, old notifications, expired guest codes and old email bodies."),
    ("Transcribe recordings (JOB-06)", "Queue", "Every 3 seconds: runs waiting transcriptions one at a time, in order."),
    ("Write AI drafts of the minutes (JOB-07)", "Queue", "Every 3 seconds: writes queued meeting-content drafts one at a time, in order."),
    ("Build combined recordings (JOB-08)", "Scheduled", "Every 30 seconds: once the sources of an ended online or hybrid meeting settle, builds the combined recording, one meeting at a time."),
    ("Purge unused document files (JOB-09)", "Scheduled", "At start-up and then hourly, while file storage is configured: deletes stored files no document points at once their 24-hour grace period is over, and writes one audit entry with the count."),
    ("Tidy online rooms (JOB-10)", "Scheduled", "Every 30 seconds: closes rooms of ended meetings and removes people who lost access (deactivated, removed from the meeting), because room events are not guaranteed to arrive."),
    ("Make playback copies (JOB-11)", "Queue", "Every 5 seconds: makes the oldest requested light MP3 copy of a WAV recording, so playback does not stream the large original."),
    ("Retain Voice ID samples (JOB-12)", "Scheduled", "At start-up and then hourly: deletes voice samples older than 6 months after a 14-day warning, and ends on-behalf Voice ID consents not confirmed within 30 days (BR-158, BR-159)."),
]

SCRUB = [  # (regex, replacement) applied to text read from Report 3
    (r"\bResend Email\b", "the email delivery service"),
    (r"\bSMTP\b", "email"),
    (r"\bLiveKit\b", "the media server"),
    (r"\bCloudflare R2\b", "file storage"),
    (r"\bSeaweedFS\b", "file storage"),
]


def scrub(s: str) -> str:
    for pat, rep in SCRUB:
        s = re.sub(pat, rep, s)
    return s


def short(s: str, limit: int) -> str:
    """The first sentence of a Report 3 description, never cut mid-sentence and never ending in '…'.

    A first sentence longer than `limit` is shortened at its last ';' that fits (the clause before a ';' is a
    complete statement); a second sentence is added while both fit."""
    s = re.sub(r"\s+", " ", s).strip()
    sents = [x.strip() for x in re.split(r"(?<=\.)\s+(?=[A-Z])", s) if x.strip()]
    first = sents[0] if sents else s
    if len(first) > limit:
        k = first.rfind(";", 0, limit)
        if k > 40:
            first = first[:k] + "."
    first = first.rstrip(";,: ")
    if not first.endswith("."):
        first += "."
    if len(sents) > 1 and len(first) + 1 + len(sents[1]) <= limit:
        first = f"{first} {sents[1]}"
    return scrub(first)


def read_report3():
    d = docx.Document(str(REPORT3))
    body = list(d.element.body)

    def tx(e):
        return "".join(t.text or "" for t in e.iter(qn("w:t")))

    entities = []
    for i, e in enumerate(body):
        m = re.fullmatch(r"Entity \d+: (\w+)", tx(e).strip())
        if m:
            entities.append((m.group(1), short(tx(body[i + 1]), 170)))

    def table_by_header(first, second):
        for t in d.tables:
            h = [c.text.strip() for c in t.rows[0].cells]
            if h[:2] == [first, second]:
                return [[c.text.strip() for c in row.cells] for row in t.rows[1:]]
        raise SystemExit(f"Report 3 table {first!r}/{second!r} not found")

    ucs = table_by_header("ID", "Use Case")
    screens = table_by_header("#", "Screen Name")
    return entities, ucs, screens


def _num_key(s: str):
    parts = re.match(r"(\d+)\.(\d+)(\w*)", s)
    return (int(parts.group(1)), int(parts.group(2)), parts.group(3))


def tbl(r: Report, header, rows, widths, size=10):
    """r.table with the column widths also written to the grid and a fixed layout, so Word and LibreOffice honour them."""
    el = r.table(header, rows, widths, size)
    grid = el.find(qn("w:tblGrid"))
    for col, w in zip(grid.findall(qn("w:gridCol")), widths):
        col.set(qn("w:w"), str(int(w * 1440)))
    pr = el.find(qn("w:tblPr"))
    for old in pr.findall(qn("w:tblLayout")):
        pr.remove(old)
    lay = OxmlElement("w:tblLayout")
    lay.set(qn("w:type"), "fixed")
    pr.append(lay)
    return el


def drop_instructions(r: Report, h):
    """Remove the template's [bracketed instruction] paragraphs and sample tables under `h`; drop a repeated caption."""
    prev = None
    for el in r.section(h):
        t = _text(el).strip()
        if el.tag == qn("w:tbl") or (el.tag == qn("w:p") and t.startswith("[")):
            r.body.remove(el)
        elif el.tag == qn("w:p") and t.startswith("Figure ") and prev and re.sub(r"^Figure [\d.]+:", "", t) == re.sub(r"^Figure [\d.]+:", "", prev):
            r.body.remove(el)
        prev = t if el.tag == qn("w:p") else None


def fill(r: Report):
    entities, ucs, screens = read_report3()

    # 1.3 entity purposes: keep the ERD figure, replace the sample table and the instruction.
    h = r.find_heading("1.3. Entity Relationship Diagram")
    drop_instructions(r, h)
    sec = r.section(h)
    anchor = next((e for e in sec if _text(e).strip() == "Entity Purposes"), None)
    els = [tbl(r, ["Entity", "Purpose"], entities, [1.6, 4.7], size=10)]
    if anchor is None:
        anchor = sec[-1]
        els.insert(0, r.text("Entity Purposes", bold=True))
    r.insert_after(anchor, els)

    # 1.4.1 actors
    h = r.find_heading("1.4.1 System Actors")
    r.replace_section(h, [tbl(r, ["#", "Actor", "Description"],
                                  [(i, a, d) for i, (a, d) in enumerate(ACTORS, 1)], [0.3, 1.5, 4.5], size=10)])

    # 1.4.3 use case inventory
    h = r.find_heading("1.4.3 Use Case Inventory")
    rows = []
    for uc_id, name, feat, desc in ucs:
        if re.fullmatch(r"UC-\d+[a-z]", uc_id) and uc_id not in ("UC-37a", "UC-80f"):
            continue  # sub-use cases are listed inside their parent's specification
        rows.append((uc_id, scrub(name), scrub(feat), short(desc, 170)))
    rows.sort(key=lambda x: (int(re.match(r"UC-(\d+)", x[0]).group(1)), x[0]))
    r.replace_section(h, [
        r.text(f"The system defines {len(rows)} top-level use cases across 15 features (FE-01 to FE-15). "
               "Sub-use cases (e.g., UC-06a, UC-11a, UC-80a–e) are grouped under their parent use case."),
        tbl(r, ["ID", "Use Case", "Feature", "Description"], rows, [0.55, 1.65, 1.35, 2.75], size=10),
    ])

    # 1.5 overview
    h = r.find_heading("1.5. System Functionalities")
    for el in r.section(h):
        if el.tag == qn("w:p") and _text(el).strip().startswith("["):
            r.body.remove(el)
    intro = ("The system offers the functions below through screens for the internal roles, a guest "
             "view for invited outside people, notification and email channels, and background jobs "
             "that keep data in line with the rules.")
    for el in r.section(h):  # an earlier run left its copy: keep the section idempotent
        if el.tag == qn("w:p") and _text(el).strip() == intro:
            r.body.remove(el)
    r.insert_after(h, [r.text("The system offers the functions below through screens for the internal roles, a guest "
                              "view for invited outside people, notification and email channels, and background jobs "
                              "that keep data in line with the rules.")])

    # 1.5.1a: only the template instruction goes; the figure stays
    drop_instructions(r, r.find_heading("a. Screen Flow"))

    # 1.5.1b screen descriptions
    rows = []
    for num, name, feat, desc in screens:
        code = feat.split()[0]
        rows.append((num, scrub(name), f"{code} {FEATURES.get(code, feat[len(code):].strip())}",
                     SCREEN_FIXES.get(num) or short(desc, 190)))
    for num, name, code, desc in EXTRA_SCREENS:
        rows.append((num, name, f"{code} {FEATURES[code]}", desc))
    rows.sort(key=lambda x: _num_key(x[0]))
    h = r.find_heading("b. Descriptions")
    r.replace_section(h, [tbl(r, ["#", "Screen Name", "Feature", "Description"], rows, [0.4, 1.5, 1.5, 2.9], size=10)])

    # 1.5.2 external services
    h = r.find_heading("1.5.2 External API Inventory")
    r.replace_section(h, [tbl(r, ["#", "API Name", "Calling Path", "Description"],
                                  [(i, *x) for i, x in enumerate(EXTERNAL, 1)], [0.3, 1.3, 1.5, 3.2], size=10)])

    # 1.5.3 background jobs
    h = r.find_heading("1.5.3 Background Job Inventory")
    r.replace_section(h, [tbl(r, ["#", "Job Name", "Group", "Description"],
                                  [(i, *x) for i, x in enumerate(JOBS, 1)], [0.3, 1.5, 0.9, 3.6], size=10)])

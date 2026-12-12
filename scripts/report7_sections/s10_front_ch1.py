"""Cover members, Acknowledgements, Definitions and Acronyms, Chapter 1 (sections 1-6)."""

from __future__ import annotations

from report7_lib import DOCS, Report, tnr
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

MEMBERS = [
    ("Tran Viet Hai", "HE190610", "Team Leader, Frontend Lead"),
    ("Pham Gia Khanh", "HE190566", "Business Analyst, UI/UX"),
    ("Hoang Duc Loc", "HE190814", "Backend Lead"),
    ("Nguyen Quang Huy", "HE190495", "Architecture, Backend, Frontend"),
    ("Nguyen Truong Huy", "HE190850", "Test Lead, Quality Assurance"),
]

# the six market gaps of Report 1, section "Existing solutions" (ID and title as written there)
GAPS = [
    ("GAP-01", "No self-hosted deployment option"),
    ("GAP-02", "Conferencing is an external dependency"),
    ("GAP-03", "Fragmented toolchain and data silos"),
    ("GAP-04", "Discussion outcomes are not turned into a structured record"),
    ("GAP-05", "No formal meeting governance"),
    ("GAP-06", "Meeting intelligence and document governance never coexist"),
]

ACRONYMS = [
    ("IMDMS", "Internal Meeting and Document Management System - the project code of TrustCabinet"),
    ("AI", "Artificial Intelligence"),
    ("API", "Application Programming Interface"),
    ("ASR", "Automatic Speech Recognition - converts speech to text"),
    ("BA", "Business Analyst"),
    ("BF", "Business Flow - the five main flows BF-01 to BF-05 (Chapter 3, section 1.2)"),
    ("BR", "Business Rule"),
    ("Chair", "The person who presides over a meeting, starts and ends it, and approves its minutes"),
    ("Diarization", "Splitting a recording into segments by speaker (\"Speaker 1, 2, 3...\")"),
    ("ERD", "Entity Relationship Diagram"),
    ("FE", "Feature; also Front-End in technical context"),
    ("JWT", "JSON Web Token - the signed token used for sign-in sessions"),
    ("LI / EX", "Limitation / Exclusion - an item deliberately out of scope"),
    ("LiveKit", "Open-source SFU used for the online meeting room"),
    ("MSG", "Message code, e.g. MSG07 - standardized system message identifier"),
    ("NFR", "Non-Functional Requirement"),
    ("PO", "Product Owner (Dinh Van Toi, TrustSoft)"),
    ("RBAC", "Role-Based Access Control"),
    ("SFU", "Selective Forwarding Unit - a media server that relays each participant's stream to the others"),
    ("SRS", "Software Requirement Specification"),
    ("UC", "Use Case"),
    ("VAD", "Voice Activity Detection - finds the parts of a recording that contain speech"),
    ("Voice ID", "Optional recognition of a speaker from a voice sample given with consent; the sample is stored only as an encrypted vector"),
]


def _cell_lines(cell, lines):
    cell.text = ""
    first = True
    for line in lines:
        p = cell.paragraphs[0] if first else cell.add_paragraph()
        first = False
        tnr(p.add_run(line))


def _page_break():
    """Detached empty paragraph carrying a page break."""
    p = OxmlElement("w:p")
    run = OxmlElement("w:r")
    br = OxmlElement("w:br")
    br.set(qn("w:type"), "page")
    run.append(br)
    p.append(run)
    return p


def fill_cover(r: Report):
    for t in r.doc.tables[:4]:
        for row in t.rows:
            label = row.cells[0].text.strip()
            if label == "Group Members":
                _cell_lines(row.cells[1], [f"{n} ({roll}) - {role}" for n, roll, role in MEMBERS])
            elif label == "Supervisor":
                _cell_lines(row.cells[1], ["Nguyen Quang Hung"])
            elif label == "Ext Supervisor":
                _cell_lines(row.cells[1], ["Dinh Van Toi - Product Owner, TrustSoft Company"])
            elif label == "Capstone Project code":
                _cell_lines(row.cells[1], ["IMDMS"])


def fill_front(r: Report):
    h = r.find_heading("Acknowledgements")
    r.replace_section(h, [
        r.text("We would like to thank our supervisor, Mr. Nguyen Quang Hung, for the guidance and the timely "
               "feedback he gave on every report version during the fifteen weeks of the capstone."),
        r.text("We thank Mr. Dinh Van Toi, the Product Owner from TrustSoft Company, who defined the business "
               "problem, answered our questions about meeting practice and confirmed the scope and the "
               "acceptance of each iteration. We also thank the review council, whose comments in October 2026 "
               "led us to bring Voice ID into the project and to run speech recognition on our own server."),
        r.text("Finally, we thank our lecturers at FPT University for the knowledge that made this work "
               "possible, and our families and friends for their support."),
    ])
    h = r.find_heading("Definition and Acronyms")
    r.replace_section(h, [r.table(["Acronym", "Definition"], ACRONYMS, [1.3, 5.0], size=10)])


ASIS = [
    ("Scheduling is done in a calendar; links and changes go through chat",
     "Participants miss changes; there is no approval step and no confidentiality level on a meeting"),
    ("Agendas, specifications and reports are shared as chat messages, links or folders",
     "Time spent searching for the latest file and checking what was reviewed"),
    ("A note-taker writes notes during the meeting",
     "The note-taker takes part less; details of decisions and owners are lost"),
    ("Votes are verbal or \"agree\" in chat",
     "No structured record linked to the meeting; a decision cannot be proved when questioned"),
    ("Minutes are written afterwards from notes and shared by link",
     "Delay of one or two days; the format differs from one meeting to the next"),
    ("Access to documents is per link or per folder",
     "No consistent rule on who may see a confidential meeting, its audio and its minutes"),
]

TOBE = [
    ("Organizer creates a meeting and submits it to an assigned approver; publication sends invitations",
     "Changed - one controlled flow with a recorded status history"),
    ("Documents come from the personal library or are uploaded into the meeting, visible by meeting permission",
     "Automated - one place per meeting, no search through chats"),
    ("The meeting is held in the built-in online room; the Chair controls the agenda and Register to Speak",
     "Changed - no external conferencing service"),
    ("The Secretary records attendance; the audio is recorded and transcribed in Vietnamese with speaker labels",
     "Automated - nobody has to type everything during the meeting"),
    ("The Chair opens a vote in the meeting and records a conclusion",
     "Changed - structured result bound to the meeting"),
    ("An AI draft of the minutes from the fixed template; the Secretary edits and sends it; the Chair approves or returns it",
     "Automated and controlled - issued minutes are locked and searchable by permission"),
    ("Roles and the capability matrix decide what each user sees; the server checks every request",
     "Eliminated - ad-hoc sharing by link"),
]


BKAV_FIGURE = DOCS / "08-reports" / "source" / "figures" / "bkav-ecabinet.png"

# (name, lead sentence, item rows) - Report 1 Section III, one table per product as there
PRODUCTS = [
    ("Fellow",
     "Fellow is an AI meeting assistant that records live or uploaded meetings and turns them into transcripts, "
     "summaries, key decisions and other meeting outcomes.",
     [("Website / Link", "https://fellow.ai"),
      ("Target users", "Teams and organizations that need AI-assisted meeting capture, documentation and follow-up"),
      ("Core features", "Meeting recording; audio/video upload; transcription; editable AI summaries; key-decision "
                        "extraction; collaborative meeting notes; searchable meeting history"),
      ("Strengths", "Mature capture-and-recap workflow for live and uploaded recordings"),
      ("Weaknesses", "Voting is handled through reactions and informal pulse checks, not structured voting sessions "
                     "with recorded outcomes"),
      ("Gap for this project", "GAP-04, GAP-05: TrustCabinet turns the speaker-attributed transcript, decisions and "
                               "structured votes into one approved meeting record.")]),
    ("Fireflies.ai",
     "Fireflies.ai records, transcribes and analyzes conversations across several video conferencing platforms.",
     [("Website / Link", "https://fireflies.ai"),
      ("Target users", "Remote teams, sales professionals and project managers"),
      ("Core features", "Automated recording and transcription, AI summaries, sentiment analysis, conversation "
                        "intelligence, CRM and task integrations"),
      ("Strengths", "Multi-platform integration (Zoom, Teams, Google Meet), transcription accuracy, conversational search"),
      ("Weaknesses", "Confidential audio is processed on a third-party cloud; recurring subscription; limited document workflow"),
      ("Gap for this project", "GAP-01, GAP-05, GAP-06: no self-hosted, end-to-end document-governance and voting workflow.")]),
    ("Asana + Zoom + AI Studio",
     "A toolchain that project teams assemble from separate products.",
     [("Website / Link", "https://asana.com / https://zoom.us"),
      ("Target users", "Tech-savvy project teams combining separate tools"),
      ("Core features", "Video conferencing in Zoom, custom script processing in AI Studio, task tracking in Asana"),
      ("Strengths", "Flexible, powerful standalone tools for each step"),
      ("Weaknesses", "Manual effort to bridge data across platforms, fragmented experience, several SaaS subscriptions"),
      ("Gap for this project", "GAP-01, GAP-03, GAP-05: data silos and no unified role-based access or audit logging.")]),
    ("ClickUp",
     "ClickUp is an all-in-one productivity platform that joins task management, documents and AI meeting tools.",
     [("Website / Link", "https://clickup.com"),
      ("Target users", "Cross-functional teams, project managers and agile organizations"),
      ("Core features", "ClickUp Brain (transcript analysis, automatic follow-up tasks, AI Notetaker, Action Item "
                        "Extractor) and Docs"),
      ("Strengths", "One workspace for tasks and documents with strong automation"),
      ("Weaknesses", "High platform complexity, recurring subscription, no specialized internal governance workflow"),
      ("Gap for this project", "GAP-01, GAP-05, GAP-06: no self-hosted deployment and no formal minutes approval workflow.")]),
    ("Bkav eCabinet",
     "Bkav eCabinet is a Vietnamese paperless-meeting suite: the agenda, the meeting documents, voting and "
     "requests to speak are handled on screen instead of on paper.",
     [("Vendor", "Bkav, Vietnam"),
      ("Target users", "Organizations holding paperless meetings"),
      ("Core features", "Meeting organization; agenda; meeting documents; voting and opinion polls; meeting "
                        "operation and registration to speak"),
      ("Strengths", "Covers the full meeting flow; Vietnamese vendor with on-site deployment support"),
      ("Weaknesses", "Costly: 624 million VND per unit per year, or 12.48 million VND per user per year"),
      ("Gap for this project", "GAP-04, GAP-06: no transcripts and no locally AI-drafted minutes.")]),
]


def fill_ch1(r: Report):
    h1 = r.find_heading("1. Project Overview")
    h2 = r.find_heading("2. Rationale/Background")
    h3 = r.find_heading("3. Business Process Improvement")
    h4 = r.find_heading("4. Related / Comparable Products")
    h5 = r.find_heading("5. Technologies and Tools")
    h6 = r.find_heading("6. Theoretical Foundations")
    ch2 = r.find_heading("Chapter 2 - Project Management Plan")

    # 1. Project Overview (aligned directly with Report 1 Section I)
    r.replace_until(h1, h2, [
        r.table(["Item", "Content"], [
            ("English name", "TrustCabinet — Internal Meeting and Document Management System for TrustSoft Company"),
            ("Vietnamese name", "TrustCabinet - Hệ thống quản lý cuộc họp và tài liệu nội bộ cho Công ty TrustSoft"),
            ("Project code / Group", "IMDMS / SEP490-G116"),
            ("Software type", "Web application, responsive (no native mobile app)"),
            ("Customer", "TrustSoft Company, Hanoi - Product Owner: Dinh Van Toi"),
            ("Supervisor", "Nguyen Quang Hung"),
            ("Duration", "15 weeks, 14/09/2026 - 27/12/2026"),
            ("Team", "; ".join(f"{n} ({roll}, {role})" for n, roll, role in MEMBERS)),
        ], [1.5, 4.8], size=10),
        r.text("The purpose of this project is to develop TrustCabinet, a centralized Internal Meeting and Document "
               "Management System for TrustSoft. TrustCabinet brings agendas, supporting files, recordings, votes "
               "and formal minutes into a single internally hosted platform. Its main capabilities are:"),
        *r.bullets([
            "Identity and access: email/password or Google sign-in, user and role administration, and a configurable role-permission matrix (FE-01 to FE-03).",
            "Meeting operations: scheduling with approval or cancellation, agenda, participants and attendance, a personal document library and meeting documents with comments (FE-04 to FE-07).",
            "Online meeting room: a built-in browser meeting room with audio, video, screen sharing, chat and Register to Speak (FE-08).",
            "Meeting intelligence: audio recording, Vietnamese transcription with speaker attribution, optional Voice ID under consent, and AI-assisted minutes drafting from a fixed template (FE-09, FE-10).",
            "Meeting governance: in-meeting voting with recorded Chair conclusions, and formal minutes approval, issuance and correction (FE-11, FE-12).",
            "Communication and visibility: real-time in-app and email notifications, aggregated reports and statistics with Excel export, and working calendar with common meeting time search (FE-13 to FE-15).",
        ]),
        r.text("Out of scope: recording bots and server-side automatic recording, real-time transcription or live "
               "captions, video processing, multi-language translation, bridges to external conferencing platforms, "
               "electronic or certificate-authority digital signatures on minutes, task and action-item tracking, "
               "personal dashboard and account auto-lockout, native mobile clients, multi-tenancy, and external "
               "HRM/ERP/calendar/chat integrations."),
    ])

    # 2. Rationale/Background (aligned directly with Report 1 Section II)
    r.replace_until(h2, h3, [
        r.text("TrustSoft is a Hanoi-based technology company where project teams run three to five internal "
               "meetings per week, including sprint planning, client syncs, and internal reviews. These meetings "
               "are currently coordinated through a patchwork of tools: Google Calendar for scheduling, Zalo or "
               "Teams for sharing meeting links and updates, and Google Docs, paper notes, or personal digital "
               "notes for recording discussion outcomes."),
        r.text("The problem. Meeting-related documents are handled separately from the meeting process: agendas, "
               "specifications and reports travel through chat messages and shared folders, so participants must "
               "search several places for the latest version. During meetings, the designated note-taker "
               "participates less actively in the discussion. Voting is handled informally through verbal "
               "responses or chat messages such as \"agree\", leaving no structured record. Afterward, minutes "
               "are written manually, arrive one or two days late as long unstructured text, and are not linked "
               "to the documents, decisions and votes of the meeting."),
        r.text("Why existing solutions are not enough. Commercial AI meeting assistants (Fellow, Fireflies.ai, "
               "ClickUp) attach to external conferencing services and process confidential audio on third-party "
               "clouds with recurring subscriptions. Combining separate tools (Asana + Zoom + AI Studio) leaves "
               "data silos and manual synchronization. Document-governance platforms handle approval and access "
               "control but treat meetings only as calendar entries. Six core gaps (GAP-01 to GAP-06) remain "
               "unaddressed by existing tools, and every feature of TrustCabinet closes at least one of them. "
               "Vietnamese paperless-meeting suites (Bkav eCabinet) cover the in-room flow but cost a licence per "
               "unit and offer no transcripts or AI-drafted minutes."),
        r.table(["ID", "Gap"], GAPS, widths_in=[0.8, 5.5], size=10),
        r.text("Opportunity. As speech recognition and automatic summarization technologies have matured, it has "
               "become practical to connect what is prepared before a meeting, discussed and decided during it, "
               "and formally recorded afterward within one internally hosted workflow without adding manual "
               "overhead for TrustSoft's project teams."),
    ])

    # 3. Business Process Improvement
    r.replace_until(h3, h4, [
        r.heading("3.1 Current (As-Is) Process Analysis", 3),
        r.text("The current process at TrustSoft is informal and distributed across several separate tools. "
               "The table below summarizes each step as it occurs today and its operational impact."),
        r.table(["As-is step", "Pain point and impact"], ASIS, [3.1, 3.2], size=10),
        r.heading("3.2 Feasibility Study", 3),
        r.table(["Dimension", "Finding"], [
            ("Technical", "Feasible with open-source components. A proof of concept for the online room and Vietnamese transcription was validated during initial planning. The room runs on a self-hosted LiveKit SFU; transcription and speaker separation run on CPU in an in-house speech worker; the AI draft of the minutes runs on a self-hosted language model."),
            ("Economic", "No external project budget; only free, open-source or student-licensed tools are used. The shared test server runs on one AWS Lightsail instance (4 vCPU) funded by student credits; document storage uses self-hosted SeaweedFS inside the Docker network with a 250 GB system limit. Ongoing customer cost is hosting only, with no per-user subscription fees."),
            ("Operational", "TrustSoft already holds the meetings this system supports, and its Product Owner confirmed the scope and accepted every iteration. Staff use a standard web browser with email or Google sign-in, requiring no client installation. Machine-generated transcripts are always reviewed by the Secretary, and recordings and voice vectors are handled under explicit consent and deletion rules (Law 91/2025/QH15)."),
        ], [1.1, 5.2], size=10),
        r.heading("3.3 Proposed (To-Be) Process Design", 3),
        r.text("The proposed process unifies access administration, meeting preparation and approval, online "
               "execution and voting, document sharing and review, and post-meeting transcription and formal "
               "minutes issuance into one controlled workflow. The table below summarizes the improvements over "
               "the current process."),
        r.table(["To-be step", "Change relative to as-is"], TOBE, [3.6, 2.7], size=10),
    ])

    # 4. Related / Comparable Products (aligned with Report 1 Section III; Bkav eCabinet from the defence slides)
    els = [r.text("Five representative market solutions were reviewed to identify capability gaps: Fellow, "
                  "Fireflies.ai and ClickUp are cloud SaaS platforms, Asana + Zoom + AI Studio is a combined "
                  "toolchain assembled by project teams, and Bkav eCabinet is a Vietnamese paperless-meeting suite.")]
    for i, (name, lead, rows) in enumerate(PRODUCTS, 1):
        els.append(r.heading(f"4.{i} {name}", 3))
        if lead:
            els.append(r.text(lead))
        if name == "Bkav eCabinet":
            els += r.figure(1, BKAV_FIGURE, "Main functions of Bkav eCabinet (vendor material)", max_h_in=2.6)
        els.append(r.table(["Item", "Content"], rows, [1.5, 4.8], size=10))
    els.append(r.heading(f"4.{len(PRODUCTS) + 1} Comparison", 3))
    r.replace_until(h4, h5, els + [
        r.table(["Capability", "Fellow", "Fireflies.ai", "ClickUp", "Asana + Zoom + AI Studio", "Bkav eCabinet",
                 "TrustCabinet"], [
            ("Built-in meeting room", "No", "No", "No", "Zoom (external)", "-", "Yes (LiveKit)"),
            ("Transcript and AI summary", "Yes", "Yes", "Yes", "Via AI Studio scripts", "No", "Yes (Vietnamese, local)"),
            ("Self-hosted / data in-house", "No", "No", "No", "No", "On-site deployment", "Yes, single server"),
            ("Meeting approval and roles", "No", "No", "Limited", "No", "-", "Yes (RBAC + workflow)"),
            ("Structured voting and Chair conclusion", "Reactions only", "No", "No", "No", "Voting, opinion polls", "Yes"),
            ("Formal minutes, approval and issue", "Recaps", "Summaries", "Docs", "Manual", "No AI draft", "Yes (approved & issued)"),
            ("Task / action-item tracking", "Notes only", "Via integrations", "Yes", "Asana", "-", "No (out of scope)"),
            ("Cost model", "Subscription", "Subscription", "Subscription", "Multiple subscriptions", "Licence per unit or user", "Hosting only"),
        ], [1.2, 0.75, 0.8, 0.75, 0.9, 0.9, 1.0], size=10),
        r.text("A dash means the vendor's public material does not say."),
        r.text("Summary: Existing meeting-intelligence and productivity products address capture, summaries, "
               "collaboration and task follow-up, while document-governance platforms emphasize approvals and "
               "access control. TrustCabinet combines meeting preparation and approval, a browser-based meeting "
               "room, meeting documents, in-meeting voting with recorded Chair conclusions, and reviewed "
               "post-meeting transcripts, summaries and approved minutes around one independent Meeting on "
               "infrastructure the customer controls (GAP-01 to GAP-06)."),
    ])

    # 5. Technologies and Tools
    r.replace_until(h5, h6, [
        r.heading("5.1 Back end and data", 3),
        r.table(["Technology", "Used for", "Why / alternative considered"], [
            ("ASP.NET Core 10 (Minimal API), C#", "REST API, SignalR hubs, background workers", "Course requirement and team expertise."),
            ("EF Core 10 + Npgsql; PostgreSQL 17", "Code-first model, migrations, all business data", "Free, fits a 4 GB server. Alternative: SQL Server, rejected for RAM and image size."),
            ("Redis 8", "Refresh tokens for sign-in, expiring by TTL", "Losing it only forces a new sign-in. Alternative: a database table."),
            ("JWT bearer + Google sign-in", "Sessions and optional Google sign-in", "No separate identity provider required."),
            ("S3-compatible storage: SeaweedFS (dev and server)", "Document, audio and file bytes", "One S3 API in Docker Compose; every byte passes through the backend, 250 GB limit."),
            ("Resend", "Invitation, change, guest OTP and reset emails, delivery results", "Delivery status is visible via webhook, unlike personal SMTP."),
            ("QuestPDF, PdfPig, AngleSharp", "Minutes export, PDF page counting, HTML minutes handling", "In-process libraries; no external service."),
        ], [1.9, 2.0, 2.4], size=10),
        r.heading("5.2 Front end", 3),
        r.table(["Technology", "Used for", "Why / alternative considered"], [
            ("React 19, TypeScript, Vite", "Single-page app, split by feature", "Common stack, fast build. Alternative: Blazor."),
            ("React Router 7", "Route table with capability-gated routes", "A restricted route renders the same 404 as an unknown one."),
            ("@microsoft/signalr", "Live notifications and meeting state", "Same stack as the server hub."),
            ("livekit-client, @livekit/components-react", "Online room in the browser", "Matches the self-hosted SFU."),
            ("Lucide icons, Be Vietnam Pro", "Icons and typeface", "Light, consistent look with full Vietnamese diacritics."),
        ], [2.2, 1.9, 2.2], size=10),
        r.heading("5.3 Real-time media, speech and AI", 3),
        r.table(["Technology", "Used for", "Why / alternative considered"], [
            ("LiveKit server v1.13 (SFU, self-hosted)", "Audio, video, screen sharing in the room", "Proven, Apache-2.0, includes TURN. Alternative: peer-to-peer mesh, which does not scale."),
            ("Python worker with sherpa-onnx & pyannote (CPU)", "Vietnamese speech to text, word-level speaker separation, voice vectors, MP3 playback", "Audio never leaves the team's server; pyannote refines speaker turns."),
            ("Gipformer 1.5 (RNN-T), 3D-Speaker ERes2Net, Silero VAD, viBERT-capu", "Transcription, speaker embeddings, silence filter, punctuation", "Open licences (MIT, Apache-2.0, CC BY-SA); hashes verified on startup."),
            ("Self-hosted language model (default qwen2.5:7b-instruct)", "AI draft of the minutes", "Runs only on the team's self-hosted AI server (with fallback); no external AI API."),
        ], [2.1, 1.9, 2.3], size=10),
        r.heading("5.4 Delivery and quality tools", 3),
        r.table(["Tool", "Used for"], [
            ("Git, GitHub, GitHub Actions", "Version control, pull requests, CI that builds the backend with warnings as errors and runs tests"),
            ("Docker Compose, Caddy, AWS Lightsail", "Shared test server, deployed automatically with a database backup before migration"),
            ("xUnit with a real PostgreSQL; node --test; browser acceptance runner", "Integration and use-case tests, front-end unit tests, browser acceptance runs"),
            ("Jira (project SCRUM), Google Workspace, draw.io", "Backlog and tracking, documents, diagrams"),
        ], [2.3, 4.0], size=10),
    ])

    # 6. Theoretical Foundations
    r.replace_until(h6, ch2, [
        r.text("This section summarizes the key architectural, security, real-time media, and artificial "
               "intelligence concepts applied in the design and implementation of TrustCabinet."),
        r.table(["Foundation", "Meaning and use in TrustCabinet"], [
            ("Clean Architecture (four projects)", "Dependencies point one way: Web -> Application -> Domain, and Infrastructure -> Application -> Domain. Domain holds entities and rules and references nothing; Application holds use-case services and ports; Infrastructure implements the ports. Automated architecture tests enforce the direction."),
            ("Role-based access control with capabilities", "A user has a role; a role is a set of capabilities that an administrator can edit while the system runs. The UI only hides what a user may not use; every endpoint re-checks on the server and answers 404 for a record the caller may not see, so its existence is not revealed."),
            ("Meeting life cycle as a state machine", "A meeting moves through Draft, WaitingApproval, Approved or Rejected, Published, InProgress, Ended and Cancelled; every change is written to an append-only status history kept as evidence."),
            ("Selective Forwarding Unit (SFU)", "Each participant sends one stream to a server that forwards it to the others. Upload cost stays flat per participant, unlike a peer-to-peer mesh where every client sends to every other."),
            ("Speech pipeline", "A recording is cut by voice activity detection, transcribed by a transducer model (RNN-T), punctuated by a small BERT model, and each speech segment gets a 512-dimension speaker vector. Segments with similar vectors are grouped into \"Speaker 1, 2, 3\" (diarization)."),
            ("Voice ID by embedding similarity", "A person who consents records a voice sample; only its encrypted vector is kept (AES-256-GCM) and consent can be withdrawn. A segment is named when its vector matches the stored one closely enough; a close match shared by two people is not named automatically."),
            ("Drafting with a language model", "The model receives the meeting facts, the attendance, the agenda outcomes and the reviewed transcript with a fixed template; the output is only a draft that the Secretary edits and the Chair approves."),
            ("Personal data protection", "Recordings and voice vectors are personal data, and a voice used to recognise a person is sensitive biometric data under Law 91/2025/QH15. The system stores them only with consent, allows withdrawal and erasure, and keeps the models in-house."),
        ], [1.7, 4.6], size=10),
        _page_break(),
    ])


def fill(r: Report):
    fill_cover(r)
    fill_front(r)
    fill_ch1(r)

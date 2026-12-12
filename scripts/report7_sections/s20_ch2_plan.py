"""Chapter 2 - Project Management Plan: objectives, scope, methodology, assumptions, schedule, risks, RACI."""

from __future__ import annotations

from report7_lib import DOCS, Report, _text, is_heading

# Report 2, Figure 1 (and the defence slide): the phases every iteration runs through
ITERATIVE_MODEL = DOCS / "08-reports" / "source" / "figures" / "report2-iterative-model.png"


def fill(r: Report):
    objectives(r)
    scope(r)
    methodology(r)
    assumptions(r)
    summary(r)
    schedule(r)
    risks(r)
    raci(r)


def objectives(r: Report):
    h = r.find_heading("1. Project Objectives")
    els = [
        r.text("General objective: develop TrustCabinet, a centralized, internally hosted paperless meeting "
               "and document management system for TrustSoft that covers the full meeting lifecycle from "
               "scheduling and document preparation to online collaboration, recording, Vietnamese transcription, "
               "voting, and approved meeting minutes."),
        r.text("Specific objectives and measurable targets:"),
        r.table(
            ["#", "Metric", "Unit", "Planned", "Actual", "Notes"],
            [
                ["1", "Effort Usage", "Person-day", "300", "300", "Total effective working capacity distributed across planned work packages."],
                ["2", "Review Defects", "Defects", "30", "167", "Must-fix findings from document and pull-request reviews. Rows 2 to 6 count each defect once, at the level that found it, up to 12/12/2026."],
                ["3", "Unit Test Defects", "Defects", "40", "2", "Defects found during developer-written unit testing."],
                ["4", "Integration Test Defects", "Defects", "30", "11", "Defects found when integrating frontend, backend APIs and services."],
                ["5", "System Test Defects", "Defects", "15", "49", "Defects found during system testing and the team’s trial use of the running system; 48 of them came from trial use."],
                ["6", "Acceptance Test Defects", "Defects", "5", "1", "Acceptance testing with the Product Owner; no critical defect open at closure."],
                ["7", "Timeliness", "%", "90", "70", "Ratio of deliverables completed on or before their scheduled due date."],
                ["8", "Requirement Completeness", "%", "90", "93", "Ratio of implemented and accepted requirements to baselined requirements (threshold: > 75%)."],
                ["9", "Unit Test Code Coverage", "%", "70", "72", "Line coverage measured on core backend business logic."],
            ],
            widths_in=[0.35, 1.35, 0.7, 0.65, 0.6, 2.65],
            size=10,
        ),
    ]
    r.replace_section(h, els)


def scope(r: Report):
    h = r.find_heading("2. Project Scope")
    els = [
        r.text("Target users: one organization (TrustSoft) with seven human roles - System Admin, Member "
               "(Meeting Creator), Approver, Chair, Secretary, Participant, and Guest. There is no "
               "multi-tenancy and no organizational unit hierarchy."),
        r.text("In scope (fifteen core features grouped into five functional areas):", bold=True),
        r.table(
            ["Group", "Features"],
            [
                ["Identity and access", "FE-01 Authentication & Account Security; FE-02 User & Profile Management; "
                                        "FE-03 Role-Based Access Control"],
                ["Meeting operations", "FE-04 Meeting Management; FE-05 Agenda Management; FE-06 Meeting Participant Management; "
                                       "FE-07 Personal Document Library & Meeting Document Management; FE-08 Online Meeting Room Management "
                                       "(including Register to Speak)"],
                ["Meeting intelligence", "FE-09 Meeting Recording; FE-10 Transcription, Speaker Identification & Meeting Summary "
                                         "(with optional Voice ID under consent)"],
                ["Meeting governance", "FE-11 Voting Management; FE-12 Meeting Minutes & Approval (AI draft, fixed template, "
                                       "send for approval, approve and issue, return and correct)"],
                ["Communication and visibility", "FE-13 Email & In-App Notification; FE-14 Reporting & Statistics; "
                                               "FE-15 Working Calendar & Meeting Time Search"],
            ],
            widths_in=[1.5, 4.8],
            size=10,
        ),
        r.text("Out of scope:", bold=True),
        r.text("The following capabilities are explicitly excluded from the project scope: recording bots and "
               "server-side automatic recording; real-time transcription, live captions or in-meeting AI "
               "assistance; video recording upload and video-based analysis; multi-language support, translation "
               "and subtitles; bridges to external conferencing platforms (Zoom, Google Meet, Microsoft Teams); "
               "electronic and certificate-authority digital signatures; HRM, ERP, external calendar or chat "
               "integrations and a public API; large-scale conferencing features (webinars, live streaming, "
               "breakout rooms, virtual backgrounds); conversation analytics (sentiment analysis, talk-time "
               "coaching); native mobile clients; multi-tenant SaaS deployment; task assignment, action-item "
               "tracking and deadline management; a separate Meeting Session layer, time-boxed voting, quorum "
               "rules, and a separate Resolution object."),
        r.text("Target scale: a single organization; the online meeting room is sized for internal team meetings "
               "rather than broadcast webinars."),
    ]
    r.replace_section(h, els)


def methodology(r: Report):
    h = r.find_heading("3. Process / Methodology")
    els = [
        r.text("Model. The team applies the Iterative Incremental model: an Initial Planning week, six two-week "
               "development iterations, and a two-week deployment phase. Rather than building the system in a "
               "single sequential pass, each iteration executes six standard phases - Planning, Requirements, "
               "Analysis & Design, Implementation, Testing, and Evaluation - adding a verified working increment "
               "onto the previous baseline."),
        *r.figure(2, ITERATIVE_MODEL, "Phases of the Iterative Incremental Model", max_h_in=3.6),
        r.text("This model fits TrustCabinet for two reasons. First, technically uncertain components (the "
               "built-in online meeting room and speaker-attributed Vietnamese transcription) cannot be estimated "
               "reliably upfront and are validated early through working increments. Second, detailed requirements "
               "are progressively refined as stakeholders review each increment."),
        r.text("Execution and quality control. Within each iteration, work is tracked in Jira sprints and each "
               "Use Case moves through a consistent pipeline: Requirement, Business Analyst, Backend, Frontend, "
               "BA Final Review, and independent QA Testing. Every code change enters through a peer-reviewed "
               "pull request with automated CI builds (warnings treated as errors) and automated tests, followed "
               "by automatic deployment to the staging server. Weekly progress reviews are held with the "
               "Supervisor, and requirement and acceptance decisions are confirmed with the Product Owner."),
        r.text("Team organization (Supervisor: Nguyen Quang Hung; Product Owner: Dinh Van Toi, TrustSoft):", bold=True),
        r.table(
            ["Area", "Owner(s)", "Integration point"],
            [
                ["Planning, frontend lead, online room UI, Jira", "Tran Viet Hai", "Pull-request review of front-end changes"],
                ["Requirements, UI/UX, BA final review, documents", "Pham Gia Khanh", "Reconciles UC specification with the code at BA Final Review"],
                ["Backend lead, architecture, database, CI and deployment", "Hoang Duc Loc", "Reviews back-end changes; owns repository integrity"],
                ["Participants, agenda, meeting lifecycle, attendance (back end and front end)", "Nguyen Quang Huy", "Pairs with the room and notification owners"],
                ["Testing, QA, notifications (front end)", "Nguyen Truong Huy", "Independent tester on every ticket before Done"],
            ],
            widths_in=[2.7, 1.5, 2.1],
            size=10,
        ),
    ]
    r.replace_section(h, els)


def assumptions(r: Report):
    h = r.find_heading("4. Assumptions & Constraints")
    els = [
        r.text("Assumptions", bold=True),
        r.table(
            ["No", "Description", "Category"],
            [
                ["1", "The Product Owner, Dinh Van Toi of TrustSoft, is available within the requirements phase of each iteration to confirm detailed requirements and acceptance criteria and to attend the demonstration of each increment.", "External Interfaces"],
                ["2", "Feedback from the supervisor on a submitted report version is received within seven days. If no comment is raised within that period, the version is treated as the current baseline for following work.", "External Interfaces"],
                ["3", "All five members remain on the team for the whole fifteen weeks and commit 40 hours per week (8 hours/day, 5 days/week).", "Resources"],
                ["4", "Meeting audio used to develop and test recording and transcription is produced by the team's own recorded meetings in Vietnamese. No real organizational meeting material is used as test data.", "Quality / Security"],
                ["5", "The free and educational licenses the team relies on (Jira, GitHub, Google Workspace) remain available for the whole project at no cost.", "Resources"],
            ],
            widths_in=[0.4, 4.7, 1.2],
            size=10,
        ),
        r.text("Constraints", bold=True),
        r.table(
            ["No", "Description", "Category"],
            [
                ["1", "The project must be delivered within the fifteen-week academic schedule, 14/09/2026 to 27/12/2026. The closing milestone cannot be moved, so scope rather than schedule absorbs any overrun.", "Schedule"],
                ["2", "The project has no budget. Only free, open-source or student-licensed tools, services and infrastructure may be used.", "Budget"],
                ["3", "The team consists of five student members committing 40 hours/week each, with a 20% unallocated buffer (75 person-days) to absorb reviews, rework and competing coursework. There is no dedicated designer or DevOps engineer.", "Resources"],
                ["4", "Product requirements, priorities and acceptance criteria are confirmed by the Product Owner (Dinh Van Toi, TrustSoft), and any scope change requires his approval. The supervisor provides academic guidance and reviews.", "External Interfaces"],
                ["5", "The core application, relational database, documents and the self-hosted LiveKit meeting-room service must support deployment inside TrustSoft. Optional Google sign-in coexists with email/password sign-in; outgoing mail uses Resend. Speech recognition, speaker attribution, Voice ID and AI minutes drafting run on self-hosted services with no external AI API called.", "Technology"],
                ["6", "Version 1 operates in Vietnamese only, with no translation and no subtitles.", "Scope"],
                ["7", "No recording bot joins a meeting and the server never records automatically. Audio is captured in the browser under human control after attendees are informed, or uploaded as an audio file; recordings and voice data are governed under Law 91/2025/QH15 with consent and deletion rules.", "Scope / Security"],
                ["8", "Meeting minutes are approved and issued by the Chair and are not signed: neither internal electronic signatures nor certificate-authority signatures on a USB token are in scope.", "Scope"],
                ["9", "The technology stack is fixed: ASP.NET Core 10 (C#) for the backend, React 19 with TypeScript and Vite for the frontend, PostgreSQL 17 via Entity Framework Core 10 for the database, Redis for refresh tokens, and LiveKit for the online meeting room.", "Technology"],
                ["10", "AI assistants are used strictly as controlled drafting aids guided by approved requirements and project guidelines. No real organizational data or credentials are shared with external tools, and every AI-assisted output is reviewed and verified by human team members before acceptance.", "Process / Security"],
            ],
            widths_in=[0.4, 4.7, 1.2],
            size=10,
        ),
    ]
    r.replace_section(h, els)


def summary(r: Report):
    h = r.find_heading("5. Project Plan Summary")
    els = [
        r.text("Effort is planned as 300 person-days of effective capacity (5 members x 40 hours/week x 15 weeks "
               "= 375 gross person-days, minus a 20% buffer of 75 person-days): 20 person-days for Initial Planning "
               "and 40 person-days for each of six iterations and the deployment phase. The subsections below "
               "summarize the project schedule, risks and mitigations, and responsibility assignments."),
    ]
    r.replace_section(h, els)


def schedule(r: Report):
    h = r.find_heading("5.1 Project Schedule")
    rows = [
        ["Initial Planning: topic, requirement baseline, repository, architecture, feasibility",
         "W2 (14-20/09)", "W2-W3",
         "Topic finalized 16/09; TrustSoft requirements session 18/09; repository scaffold merged 18/09, CI and PostgreSQL DB 19/09.", "Team; KhanhPG; LocHD"],
        ["Iteration 1: sign-in, users, roles (FE-01 to FE-03)",
         "W3-W4 (to 04/10)", "W3-W4",
         "Auth, user management, role matrix and server-side authorization merged 22-23/09.", "LocHD; HaiTV"],
        ["Mock defense (first trial)", "W5-W6", "W6 (14/10)",
         "Trial defense delivered 14/10; every council comment tracked as an action item.", "Team"],
        ["Iteration 2: meetings, agenda, participants, documents, notifications (FE-04 to FE-07, FE-13)",
         "W5-W6 (to 18/10)", "W5-W8",
         "Personal library and document viewing merged 23-25/10; voting and meeting documents merged 30/10.", "HuyNQ; HaiTV; HuyNT"],
        ["Iteration 3: audio and AI processing (FE-09, FE-10)",
         "W7-W8 (to 01/11)", "W7-W11",
         "Recording method decided 19/10; local model hosting decided 21/10; load test merged 03/11; AI draft demoed 04/11; recording and transcription completed 16/11.", "LocHD; HuyNQ; HaiTV"],
        ["Iteration 4: online meeting room (FE-08)", "W9-W10 (to 15/11)", "W9-W11",
         "Online room over LiveKit demonstrated 12/11; Raise Hand and Chair invitation to speak demonstrated 20/11.",
         "HaiTV; LocHD"],
        ["Iteration 5: voting and minutes (FE-11, FE-12)", "W11-W12 (to 29/11)", "W9-W11",
         "Voting, minutes submission, approval and issuance demonstrated 12/11; Chair direct approval on self-edit added 03/12, extended to any draft after the meeting 12/12.", "KhanhPG; LocHD; HuyNQ"],
        ["Iteration 6: reporting and working calendar (FE-14, FE-15)", "W13-W14 (to 13/12)", "W10-W12",
         "Reporting with Excel export merged 09-10/11; calendar sharing and common slot search completed in W10-W12.", "LocHD; HaiTV"],
        ["Second council review & Round 1 test suites", "W12", "W12-W13",
         "Round 1 UT, IT, ST and NFR test suites executed 21-27/11; reviewer feedback collected 27/11.", "Team; HuyNT"],
        ["Deployment: acceptance, stabilization, documentation & handover (14-27/12)",
         "W15-W16", "In progress",
         "Release build v1.0.0 tagged 03/12/2026; Round 2 tests executed 07/12; UAT-01 to UAT-08 Passed 09/12/2026 and PO signed off Accepted.",
         "HuyNT; KhanhPG; Team"],
    ]
    els = [
        r.text("Table 2.1 summarizes planned versus actual milestones across the fifteen-week capstone schedule "
               "(W1 = 07/09/2026)."),
        r.table(["Milestone", "Planned", "Actual", "Evidence / note", "Owner(s)"], rows,
                widths_in=[1.6, 0.85, 0.65, 2.35, 0.85], size=10),
    ]
    r.replace_section(h, els)


def risks(r: Report):
    h = r.find_heading("5.2 Risk and Mitigations")
    rows = [
        ["R01", "Real-time media features (online room connection, NAT traversal, multi-party audio/video quality) involve unfamiliar complexity.", "High / High",
         "Conduct an early feasibility study, build on a proven open-source media server (LiveKit) rather than peer-to-peer mesh, and reserve schedule buffer.",
         "Mitigated: online room runs end to end and passed load testing."],
        ["R02", "Automated Vietnamese speech transcription and speaker attribution may produce inaccurate output affecting summaries and minutes.", "Medium / High",
         "Evaluate candidate speech models early against sample recordings, establish a quality threshold, and provide manual transcript and speaker-label editing before summary generation.",
         "Mitigated: Secretary reviews and edits transcripts and speaker labels; AI drafts are editable and human-approved."],
        ["R03", "Self-hosted speech-processing and AI summarization models may exceed the memory or compute capacity of the primary server.", "Low / High",
         "Decouple AI and speech services behind internal interfaces so workers can run on dedicated hosts with fallback nodes, and degrade gracefully when unavailable.",
         "Mitigated: models run behind internal interfaces on in-house machines, with a fallback node."],
        ["R04", "Planned scope across the 15-week schedule may exceed available team capacity when coursework reduces effective hours.", "High / High",
         "Prioritize features with the Product Owner into must-have and should-have tiers, reserve a 20% capacity buffer, and manage scope through formal change control.",
         "Mitigated: non-essential items were removed with PO approval and core features finished on schedule."],
        ["R05", "Workload may be distributed unevenly or a team member may become unavailable, creating single-person bottlenecks.", "Medium / Medium",
         "Assign one accountable owner per work package while ensuring cross-training across modules, and rebalance tasks at each iteration review.",
         "Mitigated: tasks rebalanced across iterations with peer PR reviews."],
        ["R06", "AI-assisted code, tests or documentation may not match confirmed requirements or team quality standards.", "Medium / High",
         "Provide approved requirements and guidelines as input to every AI task; require peer and lead review, automated CI checks, independent testing and BA final review.",
         "Mitigated: all deliverables verified through CI, PR review, independent QA and BA review."],
    ]
    els = [
        r.text("Risks are reviewed at the end of every iteration. Probability and impact are re-assessed based "
               "on observed progress, and materialized risks are converted into tracked issues."),
        r.table(["#", "Risk", "Prob / Impact", "Mitigation", "Outcome"], rows,
                widths_in=[0.45, 1.65, 0.7, 1.9, 1.6], size=10),
    ]
    r.replace_section(h, els)


def raci(r: Report):
    h = r.find_heading("5.3 Responsibility Assignments")
    M = ["HaiTV", "KhanhPG", "LocHD", "HuyNQ", "HuyNT"]
    rows = [
        ["Documents", "Project Introduction", "C", "A/R", "C", "C", "C"],
        ["", "Project Management Plan", "A/R", "C", "C", "C", "C"],
        ["", "Software Requirement Specification (SRS)", "R", "A/R", "R", "R", "C"],
        ["", "Software Design Specification (SDS)", "A/R", "R", "R", "R", "I"],
        ["", "Test documentation and test reports", "C", "R", "R", "R", "A/R"],
        ["", "User Guides, Final Document, presentation and demo", "A/R", "R", "R", "R", "R"],
        ["Analysis and design", "System architecture", "C", "C", "A/R", "R", "I"],
        ["", "Use case diagram and main workflow", "R", "A/R", "R", "R", "C"],
        ["", "Database design", "C", "I", "A/R", "R", "I"],
        ["", "Class, sequence and package diagrams", "R", "R", "A/R", "R", "I"],
        ["", "UI design and mock-up", "C", "A/R", "I", "R", "C"],
        ["", "Audio / AI design (FE-09, FE-10)", "C", "I", "A/R", "R", "C"],
        ["", "Online room design (FE-08)", "C", "R", "A/R", "R", "C"],
        ["Implementation", "Technology and tools", "A", "C", "R", "C", "C"],
        ["", "Coding convention, definition of done", "C", "R", "A/R", "R", "R"],
        ["", "Frontend implementation", "A/R", "R", "R", "R", "R"],
        ["", "Backend implementation", "R", "R", "A/R", "R", "R"],
        ["", "Pull-request review, source control", "R", "I", "A/R", "R", "I"],
        ["", "CI and deployment to the test server", "R", "I", "A/R", "R", "C"],
        ["", "Tracking work in Jira", "A/R", "R", "R", "R", "R"],
        ["Test", "Test plan and strategy", "C", "I", "I", "I", "A/R"],
        ["", "Unit tests", "R", "R", "R", "R", "A"],
        ["", "Integration and regression tests", "I", "R", "R", "R", "A/R"],
        ["", "System tests", "C", "R", "R", "R", "A/R"],
        ["", "Acceptance scripts and support", "R", "R", "R", "R", "A/R"],
        ["", "Defect logging and tracking", "R", "R", "R", "R", "A/R"],
        ["Project management", "Iteration planning and evaluation", "A/R", "R", "R", "R", "R"],
        ["", "Communication with the supervisor", "A/R", "I", "C", "I", "I"],
        ["", "Risks and change requests", "A/R", "C", "C", "C", "C"],
        ["", "Document and configuration management", "R", "A/R", "R", "R", "R"],
    ]
    els = [
        r.text("R = Responsible, A = Accountable, C = Consulted, I = Informed. Members: HaiTV = Tran Viet Hai "
               "(Team Leader, Frontend Lead); KhanhPG = Pham Gia Khanh (Business Analyst, UI/UX); LocHD = Hoang "
               "Duc Loc (Backend Lead); HuyNQ = Nguyen Quang Huy (Architecture, Backend and Frontend); HuyNT = "
               "Nguyen Truong Huy (Test Lead, QA). The Supervisor (Nguyen Quang Hung) and the Product Owner "
               "(Dinh Van Toi) sit outside the chart.",
               italic=True),
        r.table(["Area", "Work package"] + M, rows, widths_in=[1.0, 2.5, 0.55, 0.65, 0.55, 0.55, 0.5], size=10),
    ]
    r.replace_section(h, els)
    ch3 = r.find_heading("Chapter 3 - Requirements Analysis")
    kids = r.children()
    for el in kids[kids.index(h) + 1:kids.index(ch3)]:
        if is_heading(el) and not _text(el).strip():
            r.body.remove(el)

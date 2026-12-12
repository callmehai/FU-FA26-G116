"""Chapter 5 (Delivery Package) and Chapter 6 (Conclusion and Future Work).

Facts come from docs/08-reports/test-reports (Report 5.0-5.5), Report 2 (objective metrics), AGENTS.md,
ADRs and git history of `app`. Where the repo holds no measured number, a TODO line is left instead of an estimate.
"""

from __future__ import annotations

from docx.oxml.ns import qn

from report7_lib import DOCS, Report

REPO = "https://github.com/callmehai/FU-FA26-G116.git"
FIG_R5 = DOCS / "08-reports" / "source" / "figures" / "report5"  # scripts/render_report5_figures.py


def _fill(r: Report, heading: str, elements):
    r.replace_section(r.find_heading(heading), elements)


def _drop_section(r: Report, heading: str):
    """Remove a template heading and what sits under it; a re-run finds it gone and does nothing."""
    from report7_lib import _text, is_heading, norm
    hit = [c for c in r.children() if is_heading(c) and norm(_text(c)) == norm(heading)]
    for h in hit:
        for el in r.section(h):
            r.body.remove(el)
        r.body.remove(h)


def _rename(r: Report, names, new: str):
    """The heading carrying one of `names` (before or after a renumbering), retitled `new`."""
    from report7_lib import _text, is_heading, norm
    h = next(c for c in r.children() if is_heading(c) and norm(_text(c)) in {norm(n) for n in names})
    runs = h.findall(qn("w:r"))
    for run in runs[1:]:
        h.remove(run)
    ts = list(runs[0].iter(qn("w:t")))
    for t in ts[1:]:
        t.getparent().remove(t)
    ts[0].text = new
    return h


def fill(r: Report):
    fill_ch5(r)
    fill_ch6(r)


# ------------------------------------------------------------------ Chapter 5
def fill_ch5(r: Report):
    for title in ("Chapter 5 – Delivery Package", "1. Test & Quality Summary"):
        h = r.find_heading(title)
        for el in r.section(h):
            r.body.remove(el)
    h1 = r.find_heading("1. Test & Quality Summary")
    r.insert_after(h1, [
        r.text("Testing covers Unit, Integration (UI and API), System (Functional and Non-Functional) and User Acceptance "
               "levels, each tracked in its own workbook. The results in this chapter are those of Round 1, the first run of "
               "each case."),
        r.table(
            ["Level", "Scope", "Result", "Workbook"],
            [
                ["UT", "Each production function: normal, abnormal and boundary cases. 626 cases across 149 functions.",
                 "617 Passed, 9 Failed (one defect, since fixed). Line coverage 71.5% (Application), 76.7% (Domain).", "Report5.1_Unit_Test.xlsx"],
                ["IT (UI)", "Front end, back end and database together through the browser. 561 cases across 15 features.",
                 "560 Passed, 1 Failed (minor).", "Report5.2_Integration_Test.xlsx"],
                ["IT (API)", "Every endpoint: normal use, validation messages, access rules, state rules and side effects. "
                 "831 cases across 15 features.", "827 Passed, 4 Failed (the same defect).", "Report5.2.2_Integration_Test_API_Test.xlsx"],
                ["ST (FR)", "The five business flows BF-01 to BF-05 end to end: 10 workflows, 57 cases.",
                 "57 Passed.", "Report5.3_System_Test_FRs.xlsx"],
                ["ST (NFR)", "Security, performance, usability, reliability and availability: 41 cases.",
                 "32 Passed, 1 Failed, 4 Blocked, 4 Skipped.", "Report5.4_System_Test_NFRs.xlsx"],
                ["AT", "Eight acceptance scenarios (UAT-01 to UAT-08) and a stakeholder feedback survey.",
                 "8 Passed; accepted by the Product Owner.", "Report5.5_Acceptance_Test.xlsx"],
            ],
            widths_in=[0.7, 2.6, 1.6, 1.4], size=10),
    ])

    # 1.1 Test results ------------------------------------------------------
    _fill(r, "1.1 Test Results", [
        r.text("Summary of test execution results across all testing levels (Round 1):"),
        r.table(
            ["Test Suite", "Level", "Defined", "Passed", "Failed", "Other / Pending", "Notes"],
            [
                ["Unit Test", "UT", "626 UTC (149 functions)", "617", "9", "0",
                 "The 9 failed cases come from one defect, since fixed. Line coverage 71.5% (Application) and 76.7% (Domain)."],
                ["Integration Test (UI)", "IT", "561 cases (15 modules)", "560", "1", "0", "One minor, non-critical issue."],
                ["Integration Test (API)", "IT", "831 cases (15 modules)", "827", "4", "0",
                 "All endpoints of the 15 features. The 4 failed cases come from the same defect as the unit tests."],
                ["System Test (FRs)", "ST", "57 cases (10 workflows)", "57", "0", "0", "BF-01 to BF-05 end to end."],
                ["System Test (NFRs)", "ST", "41 cases (5 attributes)", "32", "1", "4 Blocked, 4 Skip",
                 "Blocked cases need more capacity than the test server has."],
                ["Acceptance Test (UAT)", "AT", "8 scripts + survey + PO", "8", "0", "0",
                 "Survey: business fit 5/5, ease of use 4.5/5, overall 5.0/5. Accepted by the Product Owner."],
            ],
            widths_in=[0.95, 0.45, 0.9, 0.55, 0.5, 0.65, 2.3], size=10),
        r.text("Summary statistics from each test suite (Round 1):"),
        *r.figure(5, FIG_R5 / "fig5_1.png", "Unit Test Statistics (Round 1: 617 of 626 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_2.png", "UI Integration Test Statistics (Round 1: 560 of 561 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_2_2.png", "API Integration Test Statistics (Round 1: 827 of 831 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_3.png", "System Test Statistics, Functional Requirements (Round 1: 57 of 57 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_3_2.png", "System Test Statistics, Non-Functional Requirements (Round 1: 32 Pass, 1 Fail, 4 Blocked, 4 Skip)"),
        *r.figure(5, FIG_R5 / "fig5_4.png", "Acceptance Test Statistics (UAT-01 to UAT-08 Passed, Accepted by PO)"),
    ])

    # 1.2 / 1.3 defects -----------------------------------------------------
    _fill(r, "1.2 Test Levels’ Defects", [
        r.table(
            ["Metric", "Review", "UT", "IT", "ST", "AT", "Total", "Note"],
            [
                ["Total Defects", "167", "2", "11", "49", "1", "230",
                 "228 resolved; 2 remain open. 93 are in the software, the others in documents."],
                ["Open Defects (Critical)", "0", "0", "0", "0", "0", "0", "0 Critical defects open."],
                ["Open Defects (Major/Minor)", "0", "0", "1", "1", "0", "2", "A recording tooltip that does not open on phones; backups that are not yet daily and off-host."],
            ],
            widths_in=[1.4, 0.55, 0.4, 0.4, 0.4, 0.4, 0.5, 2.25], size=10),
        r.text("Each defect is counted once, at the level that found it; the totals are those of the project objectives "
               "in Chapter 2. The plan expected 30 / 40 / 30 / 15 / 5 defects across Review / UT / IT / ST / AT. Review "
               "found far more because documents and code were reviewed in pull requests before merging. System test "
               "includes 48 defects the team reported while using the running system.",
               italic=True),
    ])
    _fill(r, "1.3 Work Product’s Defects", [
        r.table(
            ["Work Product", "Review", "UT", "IT", "ST", "AT", "Total", "Note"],
            [
                ["Software Package (BE, FE, Speech)", "30", "2", "11", "49", "1", "93", "91 resolved, 2 open."],
                ["Project Introduction", "1", "-", "-", "-", "-", "1", "Resolved."],
                ["Project Management Plan", "1", "-", "-", "-", "-", "1", "Resolved."],
                ["Software Requirement Specification (SRS)", "80", "-", "-", "-", "-", "80", "Resolved. Includes use cases, business rules and wireframes."],
                ["Software Design Specification (SDS)", "11", "-", "-", "-", "-", "11", "Resolved. Includes the ERD, class and sequence diagrams."],
                ["Test Documentation & Workbooks", "37", "-", "-", "-", "-", "37", "Resolved. Includes test cases and recorded results."],
                ["Software User Guides", "0", "-", "-", "-", "-", "0", "No must-fix finding was raised."],
                ["Final Project Document", "7", "-", "-", "-", "-", "7", "Resolved."],
            ],
            widths_in=[1.85, 0.5, 0.35, 0.35, 0.35, 0.35, 0.45, 2.1], size=10),
        r.text("Review counts are the must-fix findings the reviewers raised on each work product. Comments from the supervisor and the council are handled separately and are not counted here.", italic=True),
    ])

    # 1.4 UAT ---------------------------------------------------------------
    _fill(r, "1.4 User Acceptance Tests (UAT)", [
        r.table(
            ["Script / Criterion", "Title", "Result / Status"],
            [
                ["UAT-01", "Administer user access", "Passed"],
                ["UAT-02", "Prepare a meeting", "Passed"],
                ["UAT-03", "Review meeting requests", "Passed"],
                ["UAT-04", "Receive correct invitation", "Passed"],
                ["UAT-05", "Understand schedule change", "Passed"],
                ["UAT-06", "Protect meeting information", "Passed"],
                ["UAT-07", "Reset forgotten password", "Passed"],
                ["UAT-08", "Use supported browsers", "Passed (Chrome and Edge, desktop, laptop and phone sizes)"],
                ["Criteria 9-14", "Reviewer feedback survey (2 reviewers)", "Business fit 5.0/5; Ease 4.5/5; Overall satisfaction 5.0/5"],
                ["Criterion 15", "Formal Acceptance Decision", "Accepted by the Product Owner (TrustSoft)"],
            ],
            widths_in=[1.1, 2.7, 2.5], size=10),
        r.text("One minor defect found during acceptance testing was fixed and redeployed before sign-off."),
    ])

    # 2 Source & build ------------------------------------------------------
    _fill(r, "2. Source & Build Artefacts", [
        r.table(
            ["Item", "Location / Format", "Notes"],
            [
                ["Application source code", f"Git repository {REPO}",
                 "backend/ (.NET 10, four projects: Domain, "
                 "Application, Infrastructure, Web), frontend/ (React 19 + Vite + TypeScript), workers/speech/ (speech worker)."],
                ["Release tag", "Git tag v1.0.0", "The release build that was tested and accepted."],
                ["Build", "Dockerfile (repository root)", "One image: frontend build + backend. SDK pinned by global.json (10.0.401)."],
                ["Continuous integration", ".github/workflows/ci.yml",
                 "Backend build with -warnaserror, backend tests on PostgreSQL, frontend lint/build/unit tests, speech worker tests."],
                ["Deployment", "deploy/ (docker-compose.yml, Caddyfile, livekit.yaml) and .github/workflows/deploy.yml",
                 "Shared test server on AWS Lightsail (4 vCPU), runs as Staging; migration is a deploy step after a pg_dump backup."],
                ["Test automation", "tests/TrustCabinet.Application.Tests, tests/TrustCabinet.Web.Tests, tests/qa, tests/load, tests/ai, tests/postman",
                 "Automated unit, integration and acceptance test suites."],
            ],
            widths_in=[1.4, 2.3, 2.6], size=10),
    ])

    # 3 Database ------------------------------------------------------------
    _fill(r, "3. Database Artefacts", [
        r.table(
            ["Item", "File", "Description"],
            [
                ["Schema (code-first)", "backend/TrustCabinet.Infrastructure/Migrations/",
                 "EF Core migrations with TrustCabinetDbContextModelSnapshot.cs. PostgreSQL; applied by dotnet TrustCabinet.Web.dll --migrate."],
                ["Entity mapping", "backend/TrustCabinet.Infrastructure/Configurations/",
                 "One IEntityTypeConfiguration per entity matching the database design."],
                ["Seed data", "backend/TrustCabinet.Infrastructure/Seed/",
                 "ReferenceDataSeeder (roles, capabilities) and the development data seeders (users, meetings, agenda, participants); "
                 "development seeds run only in Development."],
            ],
            widths_in=[1.3, 2.3, 2.7], size=10),
    ])

    # 4 Documentation -------------------------------------------------------
    _fill(r, "4.1 SDLC Documentation", [
        r.table(
            ["Document", "File", "Description"],
            [
                ["Project Introduction", "Report_1_Project_Introduction.docx", "Context, problem, solution, feature list FE-01..FE-15."],
                ["Project Planning", "Report_2_Project_Management_Plan.docx", "Iterative incremental plan, schedule, risks, RACI (with AI role), objective metrics."],
                ["Software Requirement Specification", "Report_3_Software_Requirement_Specification.docx", "83 use cases, 159 consolidated business rules, 454 system messages, 66 screens."],
                ["Software Design Specification", "Report-4_Software Design Specification.docx", "Architecture, database, class and 136+ sequence diagrams."],
                ["Test documentation", "Report5.0_Test_Documentation.docx", "Test plan and 6 test workbooks."],
                ["Software User Guides", "Report-6_Software User Guides.docx", "Installation and use per role with annotated screenshots."],
                ["Final Project Document", "Report-7_Final Project Document.docx", "This document."],
            ],
            widths_in=[1.7, 2.6, 2.0], size=10),
    ])
    _fill(r, "4.2 Test Artefacts", [
        r.table(
            ["Item", "File", "Description"],
            [
                ["Test documentation", "Report5.0_Test_Documentation.docx", "Scope, strategy, plan, test cases, coverage and test reports."],
                ["Unit Test", "Report5.1_Unit_Test.xlsx (v2.3)", "149 function sheets, 626 UTC (617 Passed, 9 Failed)."],
                ["Integration Test (UI)", "Report5.2_Integration_Test.xlsx (v2.4)", "561 UI cases across 15 feature sheets FE-01..FE-15 (560 Passed, 1 Failed)."],
                ["Integration Test (API)", "Report5.2.2_Integration_Test_API_Test.xlsx (v2.6)", "831 API cases across 15 feature sheets FE-01..FE-15 (827 Passed, 4 Failed)."],
                ["System Test (FRs)", "Report5.3_System_Test_FRs.xlsx (v1.4)", "10 workflows (WF-01..WF-10) covering BF-01..BF-05, 57 cases (57 Passed)."],
                ["System Test (NFRs)", "Report5.4_System_Test_NFRs.xlsx (v1.1)", "41 NFR cases across 5 quality attributes (32 Pass, 1 Fail, 4 Blocked, 4 Skip)."],
                ["Acceptance Test", "Report5.5_Acceptance_Test.xlsx (v1.3)", "8 UAT criteria (8 Passed), 2 reviewer feedbacks (5.0/5) and the Product Owner's acceptance."],
            ],
            widths_in=[1.5, 2.6, 2.2], size=10),
    ])

    # 5 Known issues --------------------------------------------------------
    _drop_section(r, "5.1 Open Defects Accepted for Release")
    h = _rename(r, ("5.2 Known Limitations", "5.1 Known Limitations"), "5.1 Known Limitations")
    r.replace_section(h, [
        r.table(
            ["Limitation", "Detail", "Mitigation"],
            [
                ["No digital signature on minutes", "Electronic and CA-issued digital signatures on minutes are out of scope in v1; "
                 "Chair approval formally issues the minutes.", "Approval and issuance are recorded in the immutable minutes history and audit log."],
                ["No personal dashboard or auto-lockout", "Personal dashboard, meeting workspace and automatic account lockout after wrong passwords "
                 "are out of scope in v1.", "Per-minute sign-in rate limiting (MSG414) protects authentication endpoints."],
                ["No task tracking", "Assignees, due dates and completion of action items are out of scope; TrustCabinet stops at the approved minutes.",
                 "Follow-up tasks are managed outside the system."],
                ["No HSM / eOffice / air-gapped", "Hardware security module (HSM) signing, external eOffice integration and air-gapped deployment are out of scope.", "-"],
                ["Single organisation, no org units", "No multi-tenancy and no organizational unit hierarchy.", "System roles and meeting roles scope access."],
                ["Speech recognition accuracy", "Vietnamese transcription, speaker separation and Voice ID run on in-house CPU models; "
                 "accuracy is bounded compared to large commercial cloud services.", "Transcripts and speaker labels are editable; manual edits are preserved."],
                ["Self-hosted AI for minutes", "The minutes draft runs solely on the team's self-hosted language model with a fallback node.",
                 "The Chair or Secretary reviews and edits every draft before approval."],
                ["Single server", "The system runs on one 4 vCPU server; capacity beyond it and failover to a second server were not verified.",
                 "Sized for demonstration and a pilot; the back end keeps no session state, so it can be scaled out later."],
            ],
            widths_in=[1.5, 3.0, 1.8], size=10),
    ])


# ------------------------------------------------------------------ Chapter 6
def fill_ch6(r: Report):
    _fill(r, "1. Business/Organizational Evaluation", [
        r.text("No multi-week pilot has yet been executed inside a live production organization, so before-and-after "
               "operational timings remain to be measured in production use. Initial stakeholder feedback was collected "
               "on the test deployment (2 reviewers), followed by acceptance testing and formal acceptance by the "
               "Product Owner:"),
        r.table(
            ["Criterion", "Measured Result", "Notes"],
            [
                ["Business needs fit (1-5)", "5.0 / 5 (both reviewers 5/5)", "Confirmed fit for internal meeting workflows."],
                ["Ease of use / UX (1-5)", "4.5 / 5 (ratings 5 and 4)", "Suggested clearer wording and less dense UI text."],
                ["Overall satisfaction (1-5)", "5.0 / 5 (both reviewers 5/5)", "UAT-01 to UAT-08 Passed; accepted by the Product Owner."],
                ["Most valued capabilities", "Meeting management, speaker-attributed transcription, AI minutes draft", "Selected by 2 of 2 reviewers."],
                ["Time to prepare / minutes turnaround", "Not measured in live pilot", "Deferred to post-capstone organizational pilot."],
            ],
            widths_in=[1.9, 2.0, 2.4], size=10),
    ])

    _fill(r, "2.1 Achievements", [
        r.text("The table below summarizes project achievements against planned objectives and quality metrics."),
        r.table(
            ["Objective", "Planned", "Actual / Status", "Evidence"],
            [
                ["Deliver the 15 core features (FE-01..FE-15)", "All", "Achieved",
                 "Full meeting lifecycle runs end to end up to issued minutes; 83 use cases implemented across FE-01..FE-15, including XLSX preview and document watermarking."],
                ["Requirement completeness", ">= 90%", "93% delivered",
                 "All 15 active features delivered and accepted by the Product Owner."],
                ["Unit test execution", "All UTC passed", "617 / 626 Passed (Round 1)", "The 9 failed cases come from one defect, since fixed."],
                ["Unit test code coverage", ">= 70%", "71.5% Application / 76.7% Domain lines", "Line coverage of the Application and Domain projects."],
                ["Integration tests (UI & API)", "All cases run", "UI 560 / 561 and API 827 / 831 Passed (Round 1)", "All 15 features; the 4 failed API cases come from the same defect as the unit tests."],
                ["System tests (FR & NFR)", "All cases run", "FR 57 / 57 and NFR 32 / 41 Passed (Round 1)", "All five business flows (BF-01 to BF-05) pass end to end; of the other NFR cases 1 failed, 4 were blocked and 4 skipped."],
                ["Acceptance & UAT", "8 UATs passed, PO acceptance", "8 / 8 Passed; accepted", "Accepted by the Product Owner; overall satisfaction 5.0/5 in the reviewer survey."],
                ["Defect control", "No Critical open", "0 Critical open", "91 of 93 software defects resolved; two non-critical items remain."],
                ["Effort & timeliness", "300 pds / 90%", "300 pds; 70% on time", "Effort fully used; several iterations finished after their planned dates."],
                ["Transcription quality threshold", "Agreed threshold", "Tuned and benchmarked",
                 "Vietnamese transcripts name each speaker, and the Secretary can correct them."],
            ],
            widths_in=[1.8, 0.9, 1.4, 2.2], size=10),
        r.text("The delivered system is packaged with EF Core database migrations, automated CI/CD pipelines "
               "and a staging environment deployed automatically with pre-migration database backups."),
    ])

    _fill(r, "2.2 Limitations", [
        r.text("Technical: the minutes carry no digital signature and action items are not tracked, both outside the scope "
               "of this version. Vietnamese transcription runs on in-house models on the CPU, so its accuracy is below that "
               "of large cloud services, and the Secretary reviews every transcript. The system has run on a single server, "
               "so capacity beyond it has not been verified."),
        r.text("Organizational: TrustCabinet has not yet been used over several weeks in live operation, so the time it "
               "saves in preparing meetings and issuing minutes is still to be measured."),
    ])

    _fill(r, "3. Future Work", [
        *r.bullets([
            "Pilot TrustCabinet in TrustSoft's live meetings and measure meeting preparation time, minutes turnaround time and user satisfaction.",
            "Support electronic and CA-issued digital signing of issued minutes (USB token / HSM).",
            "Add post-meeting action-item tracking (assignees, due dates, completion status).",
            "Integrate with corporate calendars and eOffice systems, add horizontal SignalR backplane scaling, and support GPU-accelerated Vietnamese ASR/diarization.",
        ]),
    ])

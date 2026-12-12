"""Chapter 5 (Delivery Package) and Chapter 6 (Conclusion and Future Work).

Facts come from docs/08-reports/test-reports (Report 5.0-5.5), Report 2 (objective metrics), AGENTS.md,
ADRs and git history of `app`. Where the repo holds no measured number, a TODO line is left instead of an estimate.
"""

from __future__ import annotations

from report7_lib import DOCS, Report

REPO = "https://github.com/callmehai/FU-FA26-G116.git"
FIG_R5 = DOCS / "08-reports" / "source" / "figures" / "report5"  # scripts/render_report5_figures.py


def _fill(r: Report, heading: str, elements):
    r.replace_section(r.find_heading(heading), elements)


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
        r.text("Testing covers Unit, Integration (UI and API), System (Functional and Non-Functional), and User Acceptance "
               "levels, each tracked in its own workbook. Round 1 is the first run of each case and followed the "
               "iterations from 02/10/2026; Round 2 on the release build v1.0.0 was completed on 07/12/2026. "
               "The repository also holds 3,168 automated xUnit test methods across the backend test projects."),
        r.table(
            ["Level", "Objective and technique", "Workbook"],
            [
                ["UT", "Developer-owned xUnit per production function, run on every push in CI. "
                 "Each function covers Normal / Abnormal / Boundary cases. 626 UTC across 149 functions. Round #1 (first run of "
                 "each UTC): 617 Passed, 9 Failed. Round #2 (07/12/2026, v1.0.0 build, all 626 re-run): 626 Passed, 0 Failed. Code coverage via coverlet 6.0.4 "
                 "over 1,022 TrustCabinet.Application.Tests methods: 71.5% Application lines, 76.7% Domain lines.",
                 "Report5.1_Unit_Test.xlsx (v2.3)"],
                ["IT (UI)", "Tester in Chrome/Edge on the staging build; frontend + backend + database exercised together "
                 "through the browser (Playwright / manual QA). 561 UI cases across 15 feature sheets (FE-01..FE-15). "
                 "Round #1: 560 Passed, 1 Failed (REC_FT02 phone tooltip). Round #2 (07/12/2026): the 3 cases touched by later changes re-run, 3 Passed.",
                 "Report5.2_Integration_Test.xlsx (v2.4)"],
                ["IT (API)", "Tester with xUnit TestServer / Postman / curl; one group per endpoint "
                 "covering happy path, validation MSGnn, 401/403/404, state rules and side effects. 831 API cases across "
                 "15 feature sheets (FE-01..FE-15). Round #1: 827 Passed, 4 Failed. Round #2 (07/12/2026, all 831 re-run): 831 Passed, 0 Failed.",
                 "Report5.2.2_Integration_Test_API_Test.xlsx (v2.6)"],
                ["ST (FR)", "Led by the Test Lead on staging, covering all five business flows (BF-01 to BF-05) "
                 "with 10 end-to-end workflows (WF-01..WF-10) and 57 cases. Round #1 (23-25/11/2026): 57 Passed, 0 Failed. "
                 "Round #2 (07/12/2026, v1.0.0 build): the 3 cases touched by later changes re-run, 3 Passed.",
                 "Report5.3_System_Test_FRs.xlsx (v1.4)"],
                ["ST (NFR)", "Verification of quality attributes across Security, Performance, Usability, "
                 "Reliability and Availability. 41 NFR cases; Round #1 executed (27/11/2026): 32 Pass, 1 Fail, 4 Blocked, 4 Skip.",
                 "Report5.4_System_Test_NFRs.xlsx (v1.1)"],
                ["AT", "Eight UAT scenarios (UAT-01..UAT-08) plus stakeholder feedback survey on staging. "
                 "All 8 UATs executed on staging and Passed on 09/12/2026 (including Gmail ICS invite, password reset, "
                 "Chrome 158 & Edge 158 across 3 screen sizes); 2 reviewer feedbacks (27/11/2026, 5.0/5 overall); "
                 "formally signed off Accepted by the Product Owner (Dinh Van Toi, TrustSoft) on 09/12/2026.",
                 "Report5.5_Acceptance_Test.xlsx (v1.3)"],
                ["Regression", "From Iteration 4 the integration suite and CI suite are re-run as regression checks over "
                 "earlier increments after every pull request and change.",
                 "CI + 5.1/5.2/5.3 workbooks"],
            ],
            widths_in=[0.7, 3.9, 1.7], size=10),
        r.text("Test environment: staging test server, developer/CI loop, load-test scripts and AI benchmarks."),
        r.table(
            ["Item", "Environment used for testing"],
            [
                ["Staging server", "AWS Lightsail (4 vCPU), Docker Compose (app, PostgreSQL, Redis, LiveKit, "
                 "SeaweedFS, Caddy); app runs as Staging, migrates as a deploy step after a pg_dump backup; "
                 "served at app.trustcabinet.workspace-hub.space."],
                ["Software stack", "Backend ASP.NET Core 10 (.NET SDK pinned by global.json 10.0.401), frontend React 19 + "
                 "Vite + TypeScript, PostgreSQL 17 + Redis 8 via EF Core code-first (67 migrations), SeaweedFS S3 store, "
                 "self-hosted CPU speech worker (sherpa-onnx & pyannote), team-machine AI model over Tailscale."],
                ["Test clients", "Chrome/Edge on the test build (UI); Postman / curl / TestServer (API); xUnit + "
                 "Microsoft.AspNetCore.Mvc.Testing in CI with real PostgreSQL/Redis services; Playwright QA runner."],
                ["Test data", "Seeded demo accounts and meetings (--seed-demo); seeded roles/capabilities; synthetic "
                 "Vietnamese audio fixtures. Only test data on the server; no real personal data."],
            ],
            widths_in=[1.2, 5.1], size=10),
        r.text("Round #1 is the first run of each case, on the build of its iteration; a case written later has its first run later. "
               "Round #2 ran on the release build v1.0.0 (07/12/2026): the whole unit and API suites, and the UI and system cases "
               "touched by later changes.", italic=True),
        r.text("Test milestones:"),
        r.table(
            ["Milestone", "Planned date", "Actual"],
            [
                ["Test planning (Iter. 2)", "18/10/2026", "Created 23/10/2026; updated 25-28/11 and 07/12/2026."],
                ["Unit tests, increments 1-5", "04/10 - 29/11/2026", "Round #1 (02/10 - 07/12): 617 Passed, 9 Failed of 626; Round #2 (07/12, v1.0.0, all re-run): 626 Passed; coverlet 71.5% / 76.7% lines."],
                ["Integration tests (UI & API)", "01/11, 15/11, 29/11/2026", "Round #1 (03/10 - 07/12): UI 560 Passed, 1 Failed of 561; API 827 Passed, 4 Failed of 831. Round #2 (07/12, v1.0.0): 3 UI cases and all 831 API cases re-run, all Passed."],
                ["System tests (FR & NFR)", "13/12/2026", "Round #1 (23-27/11): FR 57 Passed of 57, NFR 32 Pass / 1 Fail / 4 Blocked / 4 Skip of 41; Round #2 FR (07/12): 3 cases re-run, 3 Passed."],
                ["Acceptance session (deployment)", "20/12/2026", "UAT-01..UAT-08 Passed on staging 09/12/2026; 2 reviewer feedbacks 5.0/5 (27/11); PO sign-off Accepted (09/12/2026)."],
            ],
            widths_in=[2.5, 1.3, 2.5], size=10),
    ])

    # 1.1 Test results ------------------------------------------------------
    _fill(r, "1.1 Test Results", [
        r.text("Summary of test execution results across all testing levels (latest completed round):"),
        r.table(
            ["Test Suite", "Level", "Defined", "Passed", "Failed", "Other / Pending", "Notes"],
            [
                ["Unit Test", "UT", "626 UTC (149 functions)", "626", "0", "0",
                 "Round #1: 617 Passed, 9 Failed, all nine from one defect (erasing a room-microphone take kept or cut the wrong transcript words). Fixed; Round #2 re-ran all 626 on 07/12/2026. Coverlet 6.0.4 (1,022 Application tests): Application 71.5% lines (57.8% branches), Domain 76.7% lines (55.9% branches)."],
                ["Integration Test (UI)", "IT", "561 cases (15 modules)", "560", "1", "0",
                 "Open: REC_FT02 (mobile tooltip, minor), failed in Round #1. Round #2 re-ran the 3 cases touched by later changes."],
                ["Integration Test (API)", "IT", "831 cases (15 modules)", "831", "0", "0",
                 "Round #1: 827 Passed, 4 Failed (same defect as the unit tests). Round #2 re-ran all 831 on 07/12/2026."],
                ["System Test (FRs)", "ST", "57 cases (10 workflows)", "57", "0", "0",
                 "WF-01..WF-10 over BF-01..BF-05, Passed in Round #1. Round #2 re-ran the 3 cases touched by later changes."],
                ["System Test (NFRs)", "ST", "41 cases (5 attributes)", "32", "1", "4 Blocked, 4 Skip",
                 "Round #1 (27/11/2026): execution coverage 89.2%, pass rate 86.5%. 1 Fail (TC-SEC-009 off-host backup check); 4 Blocked above staging capacity."],
                ["Acceptance Test (UAT)", "AT", "8 scripts + survey + PO", "8", "0", "0",
                 "UAT-01..UAT-08 Passed on staging 09/12/2026; 2 reviewer feedbacks (Business fit 5/5, Ease 4.5/5, Overall 5.0/5); Accepted by PO."],
            ],
            widths_in=[0.95, 0.45, 0.9, 0.55, 0.5, 0.65, 2.3], size=10),
        r.text("Summary statistics from each test suite after the latest completed round:"),
        *r.figure(5, FIG_R5 / "fig5_1.png", "Unit Test Statistics (latest result: 626 of 626 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_2.png", "UI Integration Test Statistics (latest result: 560 of 561 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_2_2.png", "API Integration Test Statistics (latest result: 831 of 831 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_3.png", "System Test Statistics, Functional Requirements (latest result: 57 of 57 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_3_2.png", "System Test Statistics, Non-Functional Requirements (Round 1: 32 Pass, 1 Fail, 4 Blocked, 4 Skip)"),
        *r.figure(5, FIG_R5 / "fig5_4.png", "Acceptance Test Statistics (UAT-01 to UAT-08 Passed, Accepted by PO)"),
    ])

    # 1.2 / 1.3 defects -----------------------------------------------------
    _fill(r, "1.2 Test Levels’ Defects", [
        r.table(
            ["Metric", "Review", "UT", "IT", "ST", "AT", "Total", "Note"],
            [
                ["Total Defects", "6", "0", "7", "4", "1", "18",
                 "15 tracked product defects resolved and verified, 1 minor UAT defect fixed the same day (room-mic toast on page join), and 2 minor non-critical items recorded in Round 1 (REC_FT02, TC-SEC-009)."],
                ["Open Defects (Critical)", "0", "0", "0", "0", "0", "0", "0 Critical defects open."],
                ["Open Defects (Major/Minor)", "0", "0", "1", "1", "0", "2", "REC_FT02 (UI mobile tooltip) and TC-SEC-009 (off-host backup check) recorded in Round 1."],
            ],
            widths_in=[1.4, 0.55, 0.4, 0.4, 0.4, 0.4, 0.5, 2.25], size=10),
        r.text("Planned defect budgets were 30 / 40 / 30 / 15 / 5 across Review / UT / IT / ST / AT; "
               "additional defects found during code review were resolved prior to integration.",
               italic=True),
    ])
    _fill(r, "1.3 Work Product’s Defects", [
        r.table(
            ["Work Product", "Review", "UT", "IT", "ST", "AT", "Total", "Note"],
            [
                ["Software Package (BE, FE, Speech)", "6", "0", "7", "4", "1", "18", "15 resolved product defects + 1 UAT defect fixed same day + 2 minor Round 1 items."],
                ["Project Introduction", "2", "-", "-", "-", "-", "2", "Resolved during peer and supervisor review rounds."],
                ["Project Management Plan", "3", "-", "-", "-", "-", "3", "Resolved during supervisor and council review rounds."],
                ["Software Requirement Specification (SRS)", "7", "-", "-", "-", "-", "7", "Resolved during BA, supervisor and council review rounds."],
                ["Software Design Specification (SDS)", "6", "-", "-", "-", "-", "6", "Resolved during supervisor review and diagram audits."],
                ["Test Documentation & Workbooks", "5", "-", "-", "-", "-", "5", "Resolved during council review rounds."],
                ["Software User Guides", "2", "-", "-", "-", "-", "2", "Resolved during peer review and style synchronization."],
            ],
            widths_in=[1.85, 0.5, 0.35, 0.35, 0.35, 0.35, 0.45, 2.1], size=10),
        r.text("Document defect counts reflect review findings resolved across council, supervisor and peer reviews.", italic=True),
    ])

    # 1.4 UAT ---------------------------------------------------------------
    _fill(r, "1.4 User Acceptance Tests (UAT)", [
        r.table(
            ["Script / Criterion", "Title", "Result / Status"],
            [
                ["UAT-01", "Administer user access", "Passed (09/12/2026 on test server & local last-admin check)"],
                ["UAT-02", "Prepare a meeting", "Passed (09/12/2026 on test server)"],
                ["UAT-03", "Review meeting requests", "Passed (09/12/2026 on test server)"],
                ["UAT-04", "Receive correct invitation", "Passed (09/12/2026; real Gmail ICS invite verified)"],
                ["UAT-05", "Understand schedule change", "Passed (09/12/2026 on test server)"],
                ["UAT-06", "Protect meeting information", "Passed (09/12/2026; 404 isolation verified)"],
                ["UAT-07", "Reset forgotten password", "Passed (09/12/2026; real email & single-use link MSG93)"],
                ["UAT-08", "Use supported browsers", "Passed (09/12/2026; Chrome 158 & Edge 158 at 1920x1080, 1366x768, 390x844)"],
                ["Criteria 9-14", "Reviewer feedback survey (2 reviewers, 27/11/2026)", "Business fit 5.0/5; Ease 4.5/5; Overall satisfaction 5.0/5"],
                ["Criterion 15", "Formal Acceptance Decision", "Accepted — signed off by the Product Owner (Dinh Van Toi, TrustSoft) on 09/12/2026"],
            ],
            widths_in=[1.1, 2.7, 2.5], size=10),
        r.text("One minor defect found during UAT (a room-mic toast shown on page join and reconnect) was fixed and redeployed the same day."),
    ])

    # 2 Source & build ------------------------------------------------------
    _fill(r, "2. Source & Build Artefacts", [
        r.table(
            ["Item", "Location / Format", "Notes"],
            [
                ["Application source code", f"Git repository {REPO}",
                 "backend/ (.NET 10, four projects: Domain, "
                 "Application, Infrastructure, Web), frontend/ (React 19 + Vite + TypeScript), workers/speech/ (speech worker)."],
                ["Release tag", "Git tag v1.0.0 (03/12/2026)", "The release build used for Round #2 testing and acceptance."],
                ["Build", "Dockerfile (repository root)", "One image: frontend build + backend. SDK pinned by global.json (10.0.401)."],
                ["Continuous integration", ".github/workflows/ci.yml",
                 "Backend build with -warnaserror, backend tests on PostgreSQL, frontend lint/build/unit tests, speech worker tests."],
                ["Deployment", "deploy/ (docker-compose.yml, Caddyfile, livekit.yaml) and .github/workflows/deploy.yml",
                 "Shared test server on AWS Lightsail (4 vCPU), runs as Staging; migration is a deploy step after a pg_dump backup."],
                ["Test automation", "tests/TrustCabinet.Application.Tests, tests/TrustCabinet.Web.Tests, tests/qa, tests/load, tests/ai, tests/postman",
                 "3,168 xUnit test methods; browser QA runner (incl. the UAT plan); load, Postman and AI benchmark scripts."],
            ],
            widths_in=[1.4, 2.3, 2.6], size=10),
    ])

    # 3 Database ------------------------------------------------------------
    _fill(r, "3. Database Artefacts", [
        r.table(
            ["Item", "File", "Description"],
            [
                ["Schema (code-first)", "backend/TrustCabinet.Infrastructure/Migrations/",
                 "67 EF Core migrations from 20260919150718_InitialCreate to 20261211153030_EncryptMeetingDataAtRest, "
                 "with TrustCabinetDbContextModelSnapshot.cs. PostgreSQL; applied by dotnet TrustCabinet.Web.dll --migrate."],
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
                ["Software Requirement Specification", "Report_3_Software_Requirement_Specification.docx", "83 use cases, 157 consolidated business rules, 451 system messages, 66 screens."],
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
                ["Test documentation", "Report5.0_Test_Documentation.docx", "Scope, strategy, plan, test cases, coverlet coverage and Round 1/2 reports."],
                ["Unit Test", "Report5.1_Unit_Test.xlsx (v2.3)", "149 function sheets, 626 UTC (Round #2: 626/626 Passed)."],
                ["Integration Test (UI)", "Report5.2_Integration_Test.xlsx (v2.4)", "561 UI cases across 15 feature sheets FE-01..FE-15 (560 Passed, 1 Failed)."],
                ["Integration Test (API)", "Report5.2.2_Integration_Test_API_Test.xlsx (v2.6)", "831 API cases across 15 feature sheets FE-01..FE-15 (Round #2: 831/831 Passed)."],
                ["System Test (FRs)", "Report5.3_System_Test_FRs.xlsx (v1.4)", "10 workflows (WF-01..WF-10) covering BF-01..BF-05, 57 cases (57 Passed)."],
                ["System Test (NFRs)", "Report5.4_System_Test_NFRs.xlsx (v1.1)", "41 NFR cases across 5 quality attributes (32 Pass, 1 Fail, 4 Blocked, 4 Skip)."],
                ["Acceptance Test", "Report5.5_Acceptance_Test.xlsx (v1.3)", "8 UAT criteria (8/8 Passed on 09/12/2026) + 2 reviewer feedbacks (5.0/5) + PO Accepted sign-off (09/12/2026)."],
                ["Generation and evidence", "test-reports/manifest.json, inventory.json, cases/, round1-report/",
                 "Source fingerprint, inventory, TRX parser and Round #1/#2 test report scripts."],
            ],
            widths_in=[1.5, 2.6, 2.2], size=10),
    ])

    # 5 Known issues --------------------------------------------------------
    _fill(r, "5.1 Open Defects Accepted for Release", [
        r.text("Zero Critical defects remain open. All 15 earlier product defects have been resolved and verified. "
               "Two minor non-critical items remain documented from Round 1 testing: REC_FT02 (UI tooltip behavior on "
               "mobile viewports) and TC-SEC-009 (off-host backup verification)."),
    ])
    _fill(r, "5.2 Known Limitations", [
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
                ["Single staging server", "Deployed on one 4 vCPU Lightsail server behind Caddy; 4 NFR capacity/failover tests remain Blocked above staging hardware.",
                 "Sized for demonstration and pilot validation."],
            ],
            widths_in=[1.5, 3.0, 1.8], size=10),
    ])


# ------------------------------------------------------------------ Chapter 6
def fill_ch6(r: Report):
    _fill(r, "1. Business/Organizational Evaluation", [
        r.text("No multi-week pilot has yet been executed inside a live production organization, so before-and-after "
               "operational timings remain to be measured in production use. Initial stakeholder feedback was collected "
               "on the staging deployment (2 reviewers), followed by full UAT execution and formal Product Owner "
               "acceptance on 09/12/2026:"),
        r.table(
            ["Criterion", "Measured Result", "Notes"],
            [
                ["Business needs fit (1-5)", "5.0 / 5 (both reviewers 5/5)", "Confirmed fit for internal meeting workflows."],
                ["Ease of use / UX (1-5)", "4.5 / 5 (ratings 5 and 4)", "Suggested clearer wording and less dense UI text."],
                ["Overall satisfaction (1-5)", "5.0 / 5 (both reviewers 5/5)", "Positive evaluation; UAT-01..08 Passed and formally Accepted by PO."],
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
                ["Unit test execution", "All UTC passed", "626 / 626 Passed (0 Failed)", "9 UTC failed in Round #1 from one defect; all Passed after the fix. 3,168 automated xUnit test methods across backend test projects."],
                ["Unit test code coverage", ">= 70%", "71.5% Application / 76.7% Domain lines", "Measured via coverlet 6.0.4 over 1,022 Application tests."],
                ["Integration tests (UI & API)", "Run all increments", "UI: 560/561 Passed; API: 831/831 Passed", "Latest result across all 15 features; 4 API cases failed in Round #1 and Passed after the fix."],
                ["System tests (FR & NFR)", "Run staging E2E", "FR: 57/57 Passed; NFR: 32/41 Pass", "The FR workflows cover BF-01..BF-05; 4 NFR cases Blocked above staging hardware limits."],
                ["Acceptance & UAT", "PO sign-off & 8 UATs", "8/8 Passed; PO Accepted (5.0/5)", "UAT-01..08 Passed on staging; reviewer survey 5.0/5; PO signed off Accepted."],
                ["Defect control", "No Critical open", "0 Critical open", "All 15 product defects and 1 UAT defect resolved; 2 minor non-critical Round 1 items documented."],
                ["Effort & timeliness", "300 pds / 90%", "300 pds; 70% on time", "Effort fully used; several iterations finished after their planned dates."],
                ["Transcription quality threshold", "Agreed threshold", "Tuned and benchmarked",
                 "Speech and AI benchmarks verified; word-level pyannote diarization integrated."],
            ],
            widths_in=[1.8, 0.9, 1.4, 2.2], size=10),
        r.text("The delivered system is packaged with 67 EF Core database migrations, automated CI/CD pipelines, "
               "and a staging environment deployed automatically with pre-migration database backups."),
    ])

    _fill(r, "2.2 Limitations", [
        r.text("Technical: the known limitations summarized above apply (no digital signature on minutes, no task tracking, "
               "in-house CPU speech models of bounded accuracy, single 4 vCPU staging server with 4 NFR capacity/failover "
               "tests Blocked, and 2 minor open Round 1 items)."),
        r.text("Organizational: no multi-week pilot in a live enterprise has been completed yet, so before-and-after "
               "operational timings (meeting preparation and minutes turnaround) remain to be measured in production use."),
    ])

    _fill(r, "3. Future Work", [
        *r.bullets([
            "Close the two minor Round 1 items (REC_FT02 mobile tooltip, TC-SEC-009 off-host backup verification).",
            "Pilot TrustCabinet in TrustSoft's live meetings and measure meeting preparation time, minutes turnaround time and user satisfaction.",
            "Support electronic and CA-issued digital signing of issued minutes (USB token / HSM).",
            "Add post-meeting action-item tracking (assignees, due dates, completion status).",
            "Integrate with corporate calendars and eOffice systems, add horizontal SignalR backplane scaling, and support GPU-accelerated Vietnamese ASR/diarization.",
        ]),
    ])

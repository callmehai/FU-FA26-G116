"""Chapter 5 (Delivery Package) and Chapter 6 (Conclusion and Future Work).

Facts come from docs/08-reports/test-reports (Report 5.0-5.5), Report 2 (objective metrics), AGENTS.md,
ADRs and git history of `app`. Where the repo holds no measured number, a TODO line is left instead of an estimate.
"""

from __future__ import annotations

from report7_lib import DOCS, Report

REPO = "https://github.com/callmehai/FU-FA26-G116.git"
FIG_R5 = DOCS / "08-reports" / "source" / "figures" / "report5"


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
        r.text("Test strategy follows Report5.0_Test_Documentation.docx and the Report 2 test process "
               "(§§2.3–2.6). Each test level has its own workbook in docs/08-reports/test-reports/. Round 1 execution "
               "across Unit, Integration (UI and API), System (FR and NFR) was completed between 21/11 and 27/11/2026, "
               "and Round 2 targeted regression on the Defense 1.1 build (65a059e6) was completed on 07/12/2026; "
               "the repository also holds 3,168 automated xUnit test methods across the backend test projects."),
        r.table(
            ["Level", "Objective and technique (repo source)", "Workbook"],
            [
                ["UT", "Developer-owned xUnit per production function, run on every push in CI (Report 2 §2.3). "
                 "Each function covers Normal / Abnormal / Boundary cases. 626 UTC across 149 functions; Round #2 run "
                 "07/12/2026 on app 65a059e6 (626/626 Passed; Round #1 was 607/607). Code coverage via coverlet 6.0.4 "
                 "over 1,022 TrustCabinet.Application.Tests methods: 71.5% Application lines, 76.7% Domain lines.",
                 "Report5.1_Unit_Test.xlsx (v2.3)"],
                ["IT (UI)", "Tester in Chrome/Edge on the staging build; frontend + backend + database exercised together "
                 "through the browser (Playwright / manual QA). 561 UI cases across 15 feature sheets (FE-01..FE-15); "
                 "Round #2 (07/12/2026, +3 new cases & re-runs): 560 Passed, 1 Failed (REC_FT02 phone tooltip).",
                 "Report5.2_Integration_Test.xlsx (v2.4)"],
                ["IT (API)", "Tester with xUnit TestServer / Postman / curl (tests/postman/); one group per endpoint "
                 "covering happy path, validation MSGnn, 401/403/404, state rules and side effects. 831 API cases across "
                 "15 feature sheets (FE-01..FE-15); Round #2 (07/12/2026): 831 Passed, 0 Failed.",
                 "Report5.2.2_Integration_Test_API_Test.xlsx (v2.6)"],
                ["ST (FR)", "Led by the Test Lead on staging, covering 10 end-to-end workflows (WF-01..WF-10 across BF-01..BF-04). "
                 "57 functional system test cases; Round #2 on app 65a059e6 (07/12/2026): 57 Passed, 0 Failed (100%).",
                 "Report5.3_System_Test_FRs.xlsx (v1.3)"],
                ["ST (NFR)", "Verification of Report 3 §IV.2 quality attributes across Security, Performance, Usability, "
                 "Reliability and Availability. 41 NFR cases; Round #1 executed (27/11/2026): 32 Pass, 1 Fail, 4 Blocked, 4 Skip.",
                 "Report5.4_System_Test_NFRs.xlsx (v1.1)"],
                ["AT", "Eight UAT scenarios (UAT-01..UAT-08) plus stakeholder feedback survey on staging. "
                 "All 8 UATs executed on staging and Passed on 09/12/2026 (including Gmail ICS invite, password reset, "
                 "Chrome 158 & Edge 158 across 3 screen sizes); 2 reviewer feedbacks (27/11/2026, 5.0/5 overall); "
                 "formally signed off Accepted by PO (Trần Việt Hải) on 09/12/2026.",
                 "Report5.5_Acceptance_Test.xlsx (v1.3)"],
                ["Regression", "From Iteration 4 the integration suite and CI suite are re-run as regression checks over "
                 "earlier increments after every pull request and change.",
                 "CI + 5.1/5.2/5.3 workbooks"],
            ],
            widths_in=[0.7, 3.9, 1.7], size=8),
        r.text("Test environment: the staging test server and the developer/CI loop described in Report 2 "
               "(Section II.6.3), deploy/ and Report 5.0. Load tests live in tests/load/ and AI benchmarks in tests/ai/."),
        r.table(
            ["Item", "Environment used for testing (repo source)"],
            [
                ["Staging server", "AWS Lightsail (4 vCPU, ADR-0082), Docker Compose (app, PostgreSQL, Redis, LiveKit, "
                 "SeaweedFS, Caddy); app runs as Staging, migrates as a deploy step after a pg_dump backup (deploy/README.md, ADR-0047). "
                 "Branches: app -> app.trustcabinet.workspace-hub.space (main branch, ADR-0068)."],
                ["Software stack", "Backend ASP.NET Core 10 (.NET SDK pinned by global.json 10.0.401), frontend React 19 + "
                 "Vite + TypeScript, PostgreSQL 17 + Redis 8 via EF Core code-first (66 migrations), SeaweedFS S3 store, "
                 "self-hosted CPU speech worker (sherpa-onnx & pyannote), team-machine AI model over Tailscale."],
                ["Test clients", "Chrome/Edge on the test build (UI); Postman / curl / TestServer (API); xUnit + "
                 "Microsoft.AspNetCore.Mvc.Testing in CI with real PostgreSQL/Redis services; Playwright QA runner (tests/qa)."],
                ["Test data", "Seeded demo accounts and meetings (--seed-demo); seeded roles/capabilities; synthetic "
                 "Vietnamese audio fixtures in tests/qa/fixtures/. Only test data on the server; no real personal data."],
            ],
            widths_in=[1.2, 5.1], size=8),
        r.text("Round #1 recorded code under test commit 8c59d3cdbb2c (27/11/2026); Round #2 targeted regression ran on "
               "Defense 1.1 commit 65a059e6 (07/12/2026), leaving Round #3 columns empty for final pre-release checks.", italic=True),
        r.text("Test milestones from Report 2 (Section I.3) and Report 5.0 (Section 3.2):"),
        r.table(
            ["Milestone (Report 2 plan)", "Planned date", "Actual"],
            [
                ["Report 5.0 test planning (Iter. 2)", "18/10/2026", "Created 23/10/2026; updated 25-28/11 and 07/12/2026."],
                ["Report 5.1 unit tests, increments 1-5", "04/10 - 29/11/2026", "Round #1 (21-27/11): 607/607 Passed; Round #2 (07/12, 65a059e6): 626/626 Passed; coverlet 71.5% / 76.7% lines."],
                ["Report 5.2 / 5.2.2 integration (UI & API)", "01/11, 15/11, 29/11/2026", "Round #1 (27/11): UI 557/558, API 817/817; Round #2 (07/12, 65a059e6): UI 560/561 Passed (1 Failed), API 831/831 Passed."],
                ["Report 5.3 / 5.4 system tests (FR & NFR)", "13/12/2026", "Round #1 (27/11): FR 57/57, NFR 32 Pass / 1 Fail / 4 Blocked / 4 Skip; Round #2 FR (07/12): 57/57 Passed."],
                ["Acceptance session (deployment)", "20/12/2026", "UAT-01..UAT-08 Passed on staging 09/12/2026 (Report 5.5 v1.3); 2 reviewer feedbacks 5.0/5 (27/11); PO sign-off Accepted (09/12/2026)."],
            ],
            widths_in=[2.5, 1.3, 2.5], size=8),
    ])

    # 1.1 Test results ------------------------------------------------------
    _fill(r, "1.1 Test Results", [
        r.text("Latest results recorded in the Report 5 workbooks (docs/08-reports/test-reports, Round #2 updated 07/12/2026 and UAT updated 09/12/2026; Test Statistics counts each case's latest round)."),
        r.table(
            ["Document", "Level", "Defined", "Passed", "Failed", "Other / Pending", "Notes"],
            [
                ["Report 5.1 Unit Test (v2.3)", "UT", "626 UTC (149 functions)", "626", "0", "0",
                 "Round #2 Passed 100% (app 65a059e6, 07/12/2026; Round #1 was 607/607). Coverlet 6.0.4 (1,022 Application tests): Application 71.5% lines (57.8% branches), Domain 76.7% lines (55.9% branches)."],
                ["Report 5.2 Integration Test UI (v2.4)", "IT", "561 cases (15 sheets)", "560", "1", "0",
                 "FE-01..FE-15 Round #2 (07/12/2026, +3 cases & re-runs): 560 Passed, 1 Failed (REC_FT02 phone tooltip)."],
                ["Report 5.2.2 Integration Test API (v2.6)", "IT", "831 cases (15 sheets)", "831", "0", "0",
                 "FE-01..FE-15 Round #2 (07/12/2026, app 65a059e6): 831/831 Passed (100%)."],
                ["Report 5.3 System Test FRs (v1.3)", "ST", "57 cases (10 workflows)", "57", "0", "0",
                 "WF-01..WF-10 across BF-01..BF-04, Round #2 (07/12/2026): 57/57 Passed (100%)."],
                ["Report 5.4 System Test NFRs (v1.1)", "ST", "41 cases (5 attributes)", "32", "1", "4 Blocked, 4 Skip",
                 "Round #1 (27/11/2026): execution coverage 89.2%, pass rate 86.5%. 1 Fail (TC-SEC-009 off-host backup check); 4 Blocked above staging capacity or missing 60-min rehearsal."],
                ["Report 5.5 Acceptance Test (v1.3)", "AT", "8 scripts + survey + PO", "8", "0", "0",
                 "UAT-01..UAT-08 Passed on staging 09/12/2026; 2 reviewer feedbacks 27/11 (Business fit 5/5, Ease 4.5/5, Overall 5.0/5); Criterion 15 Accepted by PO (09/12/2026)."],
            ],
            widths_in=[1.35, 0.4, 1.15, 0.5, 0.45, 0.75, 1.7], size=8),
        r.text("Visual test report summary charts embedded in Report5.0_Test_Documentation.docx (Figures 5.1 to 5.6; charts capture Round 1 / pre-09/12 workbook snapshots while the table above reflects Round 2 and UAT 09/12/2026):"),
        *r.figure(5, FIG_R5 / "fig5_1.png", "Unit Test Report Summary (Report 5.1 v2.2 Round 1: 607/607; Round 2 v2.3: 626/626 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_2.png", "UI Integration Test Report Summary (Report 5.2 v2.3 Round 1: 557/558; Round 2 v2.4: 560/561 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_2_2.png", "API Integration Test Report Summary (Report 5.2.2 v2.5 Round 1: 817/817; Round 2 v2.6: 831/831 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_3.png", "System Test Functional Requirements Summary (Report 5.3 v1.2 / v1.3: 57/57 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_3_2.png", "System Test Non-Functional Requirements Summary (Report 5.4 v1.1: 32/41 Passed)"),
        *r.figure(5, FIG_R5 / "fig5_4.png", "User Acceptance Test Summary (Report 5.0 snapshot prior to 09/12 UAT sync; Report 5.5 v1.3 records 8/8 Passed and PO Accepted)"),
    ])

    # 1.2 / 1.3 defects -----------------------------------------------------
    _fill(r, "1.2 Test Levels’ Defects", [
        r.table(
            ["Metric", "Review", "UT", "IT", "ST", "AT", "Total", "Note"],
            [
                ["Total Defects", "6", "0", "7", "4", "0", "17",
                 "15 Jira bug tickets verified Done (Review 6: SCRUM-105, 133, 134, 210, 211, 212; IT 6: SCRUM-65, 66, 67, 147, 148, 150; ST 3: SCRUM-149, 151, 213) + 2 minor Round 1 items (IT REC_FT02, ST TC-SEC-009)."],
                ["Open Defects (Critical)", "0", "0", "0", "0", "0", "0", "0 Critical defects open."],
                ["Open Defects (Major/Minor)", "0", "0", "1", "1", "0", "2", "REC_FT02 (IT UI phone tooltip) and TC-SEC-009 (ST NFR backup check) recorded in Round 1 workbooks (27/11/2026)."],
            ],
            widths_in=[1.4, 0.55, 0.4, 0.4, 0.4, 0.4, 0.5, 2.25], size=8),
        r.text("Phase classification of the 15 Jira bug tickets is derived from their GitHub pull requests "
               "(PR #97, #122, #269, #285, #303, #304, #407, #412, #442: code/repo review vs E2E integration vs "
               "full-system/staging runs). Report 2 planned counts were 30 / 40 / 30 / 15 / 5 across review / UT / IT / ST / AT; "
               "216 pre-release fix/* PRs (including PR #621 fixing a false recording-active toast caught during 09/12 UAT) "
               "were also resolved during development before merge.",
               italic=True),
    ])
    _fill(r, "1.3 Work Product’s Defects", [
        r.table(
            ["Work Product", "Review", "UT", "IT", "ST", "AT", "Total", "Source / Note"],
            [
                ["Software Package (BE, FE, Speech)", "6", "0", "7", "4", "0", "17", "15 Jira bug tickets (Done) + 2 Round 1 items (REC_FT02, TC-SEC-009)."],
                ["Report 1 – Project Introduction", "2", "-", "-", "-", "-", "2", "2 merged review/fix PRs on origin/app."],
                ["Report 2 – Project Management Plan", "3", "-", "-", "-", "-", "3", "3 merged review/fix PRs (incl. council review & PR #618)."],
                ["Report 3 – SRS", "7", "-", "-", "-", "-", "7", "7 merged review/fix PRs (BA/council/UC-spec fixes)."],
                ["Report 4 – SDS", "6", "-", "-", "-", "-", "6", "6 merged review/fix PRs (Drive comments & diagram audits)."],
                ["Report 5 – Test Documentation & Workbooks", "5", "-", "-", "-", "-", "5", "5 merged review/fix PRs (council review fixes)."],
                ["Report 6 – Software User Guides", "2", "-", "-", "-", "-", "2", "2 merged review/fix PRs (PR #458 review rounds)."],
            ],
            widths_in=[1.85, 0.5, 0.35, 0.35, 0.35, 0.35, 0.45, 2.1], size=8),
        r.text("Report 1–6 counts reflect merged review/fix pull requests recorded on origin/app (git log --merges) "
               "across council, supervisor and peer reviews.", italic=True),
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
                ["Criterion 15", "Formal Acceptance Decision", "Accepted — signed off by PO (Trần Việt Hải) on 09/12/2026"],
            ],
            widths_in=[1.1, 2.7, 2.5], size=8.5),
        r.text("Full UAT scripts, execution logs (tests/qa/plans/uat.mjs) and PO sign-off are recorded in Report5.5_Acceptance_Test.xlsx (v1.3, updated 09/12/2026). "
               "One false recording-active toast discovered during UAT was fixed and merged in PR #621."),
    ])

    # 2 Source & build ------------------------------------------------------
    _fill(r, "2. Source & Build Artefacts", [
        r.table(
            ["Item", "Location / Format", "Notes"],
            [
                ["Application source code", f"Git repository {REPO}",
                 "Main branch is app (ADR-0068); main is the frozen three-project demo. backend/ (.NET 10, four projects: Domain, "
                 "Application, Infrastructure, Web), frontend/ (React 19 + Vite + TypeScript), workers/speech/ (speech worker)."],
                ["Release tag", "Git tag v1.0.0 (Defense 1.1 release, 03/12/2026, commit 65a059e6)", "Pushed to remote; supersedes prior tag demo-2026-11-18."],
                ["Build", "Dockerfile (repository root)", "One image: frontend build + backend. SDK pinned by global.json (10.0.401)."],
                ["Continuous integration", ".github/workflows/ci.yml",
                 "Backend build with -warnaserror, backend tests on PostgreSQL, frontend lint/build/unit tests, speech worker tests."],
                ["Deployment", "deploy/ (docker-compose.yml, Caddyfile, livekit.yaml) and .github/workflows/deploy.yml",
                 "Shared test server on AWS Lightsail (4 vCPU, ADR-0082), runs as Staging; migration is a deploy step after a pg_dump backup (ADR-0047)."],
                ["Test automation", "tests/TrustCabinet.Application.Tests, tests/TrustCabinet.Web.Tests, tests/qa, tests/load, tests/ai, tests/postman",
                 "3,168 xUnit test methods; browser QA runner (incl. uat.mjs); load, Postman and AI benchmark scripts."],
            ],
            widths_in=[1.4, 2.3, 2.6], size=8),
    ])

    # 3 Database ------------------------------------------------------------
    _fill(r, "3. Database Artefacts", [
        r.table(
            ["Item", "File", "Description"],
            [
                ["Schema (code-first)", "backend/TrustCabinet.Infrastructure/Migrations/",
                 "66 EF Core migrations from 20260919150718_InitialCreate to 20261203070213_MinutesLastEditor, "
                 "with TrustCabinetDbContextModelSnapshot.cs. PostgreSQL; applied by dotnet TrustCabinet.Web.dll --migrate."],
                ["Entity configuration", "backend/TrustCabinet.Infrastructure/Configurations/",
                 "One IEntityTypeConfiguration per entity; model described in docs/02-design/02-erd.md."],
                ["Seed data", "backend/TrustCabinet.Infrastructure/Seed/",
                 "ReferenceDataSeeder (roles, capabilities) and the development data seeders (users, meetings, agenda, participants); "
                 "development seeds run only in Development."],
            ],
            widths_in=[1.3, 2.3, 2.7], size=8),
    ])

    # 4 Documentation -------------------------------------------------------
    _fill(r, "4.1 SDLC Documentation", [
        r.table(
            ["Document", "File", "Description"],
            [
                ["Project Introduction", "Report_1_Project_Introduction.docx", "Context, problem, solution, feature list FE-01..FE-15."],
                ["Project Planning", "Report_2_Project_Management_Plan.docx", "Iterative incremental plan, schedule, risks, RACI (with AI role), objective metrics."],
                ["Software Requirement Specification", "Report_3_Software_Requirement_Specification.docx", "83 use cases, 157 consolidated business rules, 450 system messages, 66 screens."],
                ["Software Design Specification", "Report-4_Software Design Specification.docx", "Architecture, database, class and 136+ sequence diagrams."],
                ["Test documentation", "Report5.x (see 4.2)", "Test plan and 6 test workbooks."],
                ["Software User Guides", "Report-6_Software User Guides.docx", "Installation and use per role with annotated screenshots."],
                ["Final Project Document", "Report-7_Final Project Document.docx", "This document."],
                ["Decision records", "docs/05-decisions/ (103 ADRs)", "Technical decisions (ADR-0001 to ADR-0103), never edited once accepted."],
            ],
            widths_in=[1.7, 2.6, 2.0], size=8),
        r.text("All sources are in docs/08-reports/source/; the Markdown copies in docs/08-reports/ are generated and not edited by hand."),
    ])
    _fill(r, "4.2 Test Artefacts", [
        r.table(
            ["Item", "File", "Description"],
            [
                ["Test documentation", "Report5.0_Test_Documentation.docx", "Scope, strategy, plan, test cases, coverlet coverage and Round 1/2 reports."],
                ["Unit Test", "Report5.1_Unit_Test.xlsx (v2.3)", "149 function sheets, 626 UTC (Round #2: 626/626 Passed)."],
                ["Integration Test (UI)", "Report5.2_Integration_Test.xlsx (v2.4)", "561 UI cases across 15 feature sheets FE-01..FE-15 (Round #2: 560 Passed, 1 Failed)."],
                ["Integration Test (API)", "Report5.2.2_Integration_Test_API_Test.xlsx (v2.6)", "831 API cases across 15 feature sheets FE-01..FE-15 (Round #2: 831/831 Passed)."],
                ["System Test (FRs)", "Report5.3_System_Test_FRs.xlsx (v1.3)", "10 workflows (WF-01..WF-10), 57 cases (Round #2: 57/57 Passed)."],
                ["System Test (NFRs)", "Report5.4_System_Test_NFRs.xlsx (v1.1)", "41 NFR cases across 5 quality attributes (32 Pass, 1 Fail, 4 Blocked, 4 Skip)."],
                ["Acceptance Test", "Report5.5_Acceptance_Test.xlsx (v1.3)", "8 UAT criteria (8/8 Passed on 09/12/2026) + 2 reviewer feedbacks (5.0/5) + PO Accepted sign-off (09/12/2026)."],
                ["Generation and evidence", "test-reports/manifest.json, inventory.json, cases/, round1-report/",
                 "Source fingerprint, inventory, TRX parser and Round #1/#2 test report scripts."],
            ],
            widths_in=[1.5, 2.6, 2.2], size=8),
        r.text("Location: docs/08-reports/test-reports/."),
    ])

    # 5 Known issues --------------------------------------------------------
    _fill(r, "5.1 Open Defects Accepted for Release", [
        r.text("Zero Critical defects. All 15 earlier Jira product defects (SCRUM-65, 66, 67, 105, 133, 134, 147, 148, 149, "
               "150, 151, 210, 211, 212, 213) are Done. Round #1 testing recorded two open minor/non-critical items in the "
               "workbooks (27/11/2026): REC_FT02 (UI tooltip on phone in Report 5.2) and TC-SEC-009 (off-host backup verification "
               "in Report 5.4)."),
    ])
    _fill(r, "5.2 Known Limitations", [
        r.table(
            ["Limitation", "Detail", "Mitigation"],
            [
                ["Signing minutes dropped", "Signing the minutes, even simulated (former UC-62, UC-63), was dropped by the PO on 2026-11-14; "
                 "the Chair approval issues the minutes.", "Approval and issue are recorded in the history of the minutes."],
                ["Dashboard, workspace, account lock dropped", "Personal dashboard and meeting workspace (former UC-69) and locking an account "
                 "after wrong passwords (former UC-09) were dropped on 2026-11-15.", "The per-minute sign-in limit (MSG414) remains."],
                ["No task tracking", "Assignees, due dates and completion of action items are out of scope; TrustCabinet stops at the approved minutes.",
                 "Follow-up is done outside the system."],
                ["No real HSM / eOffice / air-gapped", "Real HSM signing, eOffice integration and air-gapped deployment are out of scope.", "-"],
                ["One organisation, no org units", "No multi-tenancy and no department hierarchy (ADR-0004).", "Roles and capabilities scope access."],
                ["Speech quality", "Vietnamese transcription, speaker separation and Voice ID run on in-house CPU models "
                 "(ADR-0026, ADR-0074, ADR-0095, ADR-0096); accuracy is below a commercial cloud service.", "Transcript is editable; manual edits are kept on re-run (ADR-0077)."],
                ["Local AI for minutes", "The minutes draft runs solely on the team's self-hosted language model (ADR-0054, ADR-0088) with a fallback machine (ADR-0063).",
                 "The Chair or Secretary reviews and edits every draft; numeric/speaker checks run in code (ADR-0097, ADR-0098)."],
                ["Test server only", "Deployed on one shared Lightsail test server (4 vCPU) behind Caddy CSP; 4 NFR capacity/failover tests remain Blocked above staging hardware.",
                 "Sized for demonstration and pilot validation."],
            ],
            widths_in=[1.5, 3.0, 1.8], size=8),
    ])


# ------------------------------------------------------------------ Chapter 6
def fill_ch6(r: Report):
    _fill(r, "1. Business/Organizational Evaluation", [
        r.text("No long-term pilot was run inside a live production organisation, so as-is versus to-be operational timings "
               "are not measured yet. However, an initial stakeholder feedback evaluation was collected on 27/11/2026 in "
               "Report5.5_Acceptance_Test.xlsx (2 reviewers via Google Forms) on the staging deployment, followed by full "
               "UAT execution and formal PO sign-off (Accepted) on 09/12/2026:"),
        r.table(
            ["Criterion", "Measured Result (Report 5.5 v1.3)", "Notes"],
            [
                ["Business needs fit (1-5)", "5.0 / 5 (both reviewers 5/5)", "Confirmed fit for real meeting workflows."],
                ["Ease of use / UX (1-5)", "4.5 / 5 (ratings 5 and 4)", "Suggested clearer wording and less dense UI text."],
                ["Overall satisfaction (1-5)", "5.0 / 5 (both reviewers 5/5)", "Positive evaluation; UAT-01..08 Passed (09/12/2026) and PO signed off Accepted."],
                ["Most valued capabilities", "Meeting management, speaker-attributed transcription, AI minutes draft", "Selected by 2 of 2 reviewers."],
                ["Time to prepare / minutes turnaround", "Not measured in live pilot", "Deferred to post-capstone live organisation pilot; PO confirmed acceptance on 09/12/2026."],
            ],
            widths_in=[1.9, 2.0, 2.4], size=8.5),
    ])

    _fill(r, "2.1 Achievements", [
        r.text("Objectives are the project metrics committed in Report 2 (Section I.5) and the fifteen features baselined in Report 1. "
               "Actuals below are verified from Reports 5.0–5.5 and the git repository as of 09/12/2026."),
        r.table(
            ["Objective (Report 2)", "Planned", "Actual / Status", "Evidence"],
            [
                ["Deliver the 15 baselined features (FE-01..FE-15)", "All", "Achieved with PO scope updates",
                 "Full meeting loop runs end to end up to issued minutes (AGENTS.md); 83 UCs implemented across FE-01..FE-15, plus XLSX support (ADR-0102) and document watermarking (ADR-0103)."],
                ["Requirement completeness", ">= 90%", "Delivered per Report 3 baseline",
                 "All 15 active features in Report 3 delivered; dropped items (signing, UC-69, UC-09, AI config) removed by PO/ADR."],
                ["Unit test execution", "607 UTC", "626 / 626 Passed (0 Failed)", "Report 5.1 (v2.3, Round #2 on app 65a059e6, 07/12/2026); 3,168 total xUnit methods across repo."],
                ["Unit test code coverage", ">= 70%", "71.5% Application / 76.7% Domain lines", "Measured via coverlet 6.0.4 over 1,022 Application tests (Report 5.0)."],
                ["Integration tests (UI & API)", "Run all increments", "UI: 560/561 Passed; API: 831/831 Passed", "Report 5.2 (v2.4) & Report 5.2.2 (v2.6), Round #2 executed 07/12/2026."],
                ["System tests (FR & NFR)", "Run staging E2E", "FR: 57/57 Passed; NFR: 32/41 Pass", "Report 5.3 (v1.3, Round #2 07/12/2026) & Report 5.4 (v1.1); 4 Blocked above staging limits."],
                ["Acceptance & UAT", "PO sign-off & 8 UATs", "8/8 Passed; PO Accepted (5.0/5)", "UAT-01..08 Passed on staging 09/12/2026; 2 reviewer feedbacks (27/11); PO signed off Accepted 09/12/2026 (Report 5.5 v1.3)."],
                ["Defect control", "No Critical open", "0 Critical open (15 Jira Done + 2 minor R1)", "Jira verified Done 23/11/2026; 2 minor Round 1 items logged; UAT toast bug fixed (PR #621)."],
                ["Effort & timeliness", "300 pds / 90%", "W1-W6 logged; W7-W14: 156 pds, 93.9% on-time (93/99)", "Final GitHub-based count as of 09/12/2026 (93/99 sprint tickets merged/delivered on time, meeting the >= 90% target; 156 active commit person-days across W7-W14; W15 14-20/12 not yet started)."],
                ["Transcription quality threshold", "Threshold in Report 3", "Tuned and benchmarked",
                 "Benchmarks in tests/ai & workers/speech/eval; word-level pyannote diarization added (ADR-0095/0096)."],
            ],
            widths_in=[1.8, 0.9, 1.4, 2.2], size=8),
        r.text("The repository holds over 2,120 commits on `app` since 2026-09-18 (tagged v1.0.0 at Defense 1.1 commit 65a059e6), "
               "66 EF migrations and 103 ADRs; the staging server deploys automatically from branch `app`."),
    ])

    _fill(r, "2.2 Limitations", [
        r.text("Technical: the limitations of Chapter 5, section 5.2 apply (dropped signing, no task tracking, in-house CPU speech "
               "models of bounded accuracy, single 4 vCPU test server with 4 NFR capacity/failover tests Blocked, and 2 minor open Round 1 items)."),
        r.text("Organisational: no multi-week pilot in a live enterprise has been completed yet, so before-and-after operational "
               "timings (meeting preparation and minutes turnaround) remain to be measured in production use."),
    ])

    _fill(r, "3. Future Work", [
        *r.bullets([
            "Close the two minor Round 1 items (REC_FT02 phone tooltip, TC-SEC-009 off-host backup verification).",
            "Pilot TrustCabinet in TrustSoft's live meetings and measure meeting preparation time, minutes turnaround time and user satisfaction.",
            "Real digital signing of issued minutes with an HSM or certificate authority (dropped from capstone scope, SCRUM-37).",
            "Action-item tracking after the minutes (assignees, due dates, completion), deliberately excluded from this version.",
            "Integration with corporate calendars/eOffice, horizontal SignalR backplane scaling, and GPU-accelerated Vietnamese ASR/diarization.",
        ]),
    ])

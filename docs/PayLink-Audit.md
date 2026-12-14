# PayLink | Review of corrections to the existing project

13 December 2026 · Before and after review · Advanced Software Engineering

## 1. Executive summary

**The starter files were corrected. The evidence available at review time was insufficient to close Phase 1.** A fresh installation now generates a local SQL password, and the smoke check validates response content. The diagrams distinguish duplicate callbacks from new outcomes and clarify how payment holds are handled. The traceability matrix links user stories to hard cases and identifies owners. Running the stack and verifying the pipeline still required a suitable environment at the time of this review.

The review used sections 2.4–2.7, 3, 4, 5, 6 and 7 of the Student Brief. The baseline was version 1 of `PayLink-Start.zip`, which contained 60 files. The older `Software-Project` folder contained some files missing from the archive. The correction retained the original WeatherForecast example and applied the starter changes at the project root. Earlier fixes were counted only once.

**Scope and timing.** This report covers the correction pass on existing work. The full payment system remains a separate implementation task. The correction pass added no payment engine and made no commits, pushes or tag changes. The snapshot available for that review had no verifiable Git history. Later GitHub activity cannot establish the state of the November submission. The results below record the original review and do not track subsequent CI runs.

## 2. Completion before and after corrections

The earlier assessment gave no numeric percentage. The same checklist was applied retrospectively to both snapshots. Each item earned one point only when the stated evidence was available. Incomplete, blocked and unverified items earned zero. File inspection established presence and design. Runtime criteria required observed execution results.

| Scope | Before | After | Change |
|---|---|---|---|
| Phase 1 checklist | 11/20 = 55% | 15/20 = 75% | +20 percentage points |
| Complete Phase 2 deliverables | 0/10 | 0/10 | No complete deliverable verified |
| Combined checklists | 11/30 = 36.7% | 15/30 = 50% | +13.3 percentage points |

These percentages measure verified checklist items. They do not predict grades or the proportion of code written. The assignment allocates 30 marks to Phase 1, 60 to the final submission and 10 to the individual discussion. The discussion is assessed separately and was excluded from this calculation.

| ID | Evidence required | Before | After |
|---|---|---|---|
| 01 | Readable requirements in Markdown and PDF | 1 | 1 |
| 02 | Problem statement, stakeholders and roles | 1 | 1 |
| 03 | 28 stories with the assigned priorities and 84 Given/When/Then scenarios | 1 | 1 |
| 04 | Six measurable NFR targets and measurement methods | 1 | 1 |
| 05 | Six measured results under §3.3 | 0 | 0 |
| 06 | 14 decisions with rationales consistent with the decision log | 1 | 1 |
| 07 | Use cases showing the system boundary, human actors and external actors | 1 | 1 |
| 08 | Domain classes and ERD agree on quote-to-agent and history-to-actor links | 0 | 1 |
| 09 | Pay Bill sequence handles duplicates separately before recording a new outcome | 0 | 1 |
| 10 | Refund sequence explicitly closes the transaction on every branch | 0 | 1 |
| 11 | Payment state diagram with 8 states, 9 transitions and 3 valid terminal states | 1 | 1 |
| 12 | ERD requires an audit actor and avoids an unsupported default agent limit | 0 | 1 |
| 13 | Documented design errors and corrections with editable sources | 1 | 1 |
| 14 | API and SQL start from a clean clone and pass the runtime checks | 0 | 0 |
| 15 | Workflow defines build, formatting checks and tests on every push | 1 | 1 |
| 16 | Evidence of repository privacy, instructor access, protected main and PR review | 0 | 0 |
| 17 | Evidence of the phase-1 tag and a successful CI run for the same commit | 0 | 0 |
| 18 | Evidence of the original PDF upload to the course page | 0 | 0 |
| 19 | At least five AI log entries with the required fields | 1 | 1 |
| 20 | At least two incorrect answers corrected through distinct follow-up attempts | 1 | 1 |

## 3. Issue resolution

P0 covers startup, misleading results and the integrity of money movements. P1 covers design consistency and submission evidence. P2 covers team instructions. Each status applies only to the problem in that row.

| Issue ID | Original Problem | Root Cause | Applied Correction | Modified Files | Validation Result | Final Status |
|---|---|---|---|---|---|---|
| P0-01 | The older workspace contained conflicting settings and an empty test. | Code and documentation were separate. The app targeted .NET 8 and tests targeted .NET 10. | Aligned both projects on .NET 8, moved the context, replaced the empty test and preserved WeatherForecast. | PayLink/, tests/, Dockerfile and root configuration | One context definition and valid project references. See P0-05 for build status. | RESOLVED |
| P0-02 | A fresh Compose start required an existing .env file. The older workspace contained a fixed password. | Setup depended on a manual host step. | Run the same initialization script in a one-off container. Store a random password in a dedicated volume with read-only access for SQL and the API. | compose.yaml, scripts/init-env.sh, PayLink/Program.cs | Eight local script checks passed. Docker image integration and volume permissions remained unverified. | PARTIALLY RESOLVED |
| P0-03 | The smoke check accepted redirects and incorrect JSON. | curl checked only for HTTP failure. | Require HTTP 200, expected health and readiness values, and both GET routes in OpenAPI. | scripts/smoke.sh | Simulation accepted the valid response and rejected six invalid responses. | RESOLVED |
| P0-04 | Duplicate callbacks could reach the recording step and the refund investigation branch lacked an explicit transaction end. | Sequential steps allowed both paths to continue. | Separate first delivery and duplicate paths, recheck the status under lock and close the investigation transaction. | sequence-pay-bill.puml, sequence-refund-failed-payment.puml and previews | Reviewed the branches and rendered with PlantUML. This verifies the design only. | RESOLVED |
| P0-05 | No execution evidence for the build, xUnit or the stack. | The SDK and Compose were unavailable and Docker daemon access was denied. | Configure CI to run the commands and document runtime verification. | .github/workflows/ci.yml and README.md | Local attempts stopped before test execution. No xUnit result was counted. | BLOCKED |
| P1-01 | CI could accept zero discovered tests or an empty coverage file. | No TRX or measurable-line checks. Lint covered whitespace only. | Add analyzer checks and require passing tests and coverage with measurable lines. | .github/workflows/ci.yml | Four XML fixture checks passed. The GitHub run was unverified at review time. | PARTIALLY RESOLVED |
| P1-02 | Document checks missed conflicting content. | Counts alone missed changed meanings and unnumbered transitions. | Compare priorities against the Word brief and validate each scenario, the matrix, decisions, enum and diagrams. | scripts/check-phase1.py | Detection improved from 3 to 11 of the same 11 deliberate changes. | RESOLVED |
| P1-03 | Domain classes, ERD and audit rules disagreed. | Missing links, an entirely optional actor and an unsupported default of 50,000. | Clarify inquiryId, agentAccountId, paymentId and actor links. Remove the fixed default for optional agent credit and require an actor identity or system role. | domain-class.puml, er-diagram.puml, previews and reviews | Checked the fields, 23 design entities and rendering. SQL tables were outside this check. | RESOLVED |
| P1-04 | The matrix covered design without owners or runtime evidence. | Specification and execution status were combined. | Add an owner and status to each FR, six measurement dependencies and owners for eight hard cases. | docs/requirements-traceability.md | All 28 rows linked. 26 awaited implementation and two were optional. | RESOLVED |
| P1-05 | Actual NFR measurements were missing. | The ledger, payment engine, mocks and domain tests were missing. | Record each measure's owner and required evidence. | docs/requirements-traceability.md | 0 of 6 measurements available. That count says nothing about actual performance. | BLOCKED |
| P1-06 | GitHub settings, the phase-1 tag, historical CI and the course submission lacked proof. | The supplied snapshot had no remote, history or submission receipt. | List required evidence and leave permissions and tags unchanged. | docs/phase1-review.md | Requires the original repository and course records. | UNVERIFIED |
| P1-07 | Three DevOps entries were reconstructed. | The original conversations were unavailable. | Keep them separate from the seven counted entries. | No changes to prompt-log.md or phase1-devops-notes.md | The original three conversations remain unavailable. The seven recorded entries include three correction pairs. | UNVERIFIED |
| P2-01 | Team instructions assumed an outdated setup step. | SQL initialization had changed. | Align startup and verification commands across the README and team files. | README.md, docs/team/ and docs/phase1-review.md | Reviewed paths and commands in all four assignments. | RESOLVED |

## 4. Tests and independent review

- An independent comparison against the Word tables confirmed the priorities and payment transitions in both snapshots. There were 19 Must, 7 Should and 2 Could requirements. The requirements PDF and Markdown were unchanged.
- The review ran `python3 scripts/check-phase1.py` on the original valid inputs and tested isolated copies of both versions with the same eleven mutations. These changed a scenario name in the matrix, altered Given/When/Then clauses in three cases, added a Completed-to-Failed transition, removed HC1 from FR-9 and changed key retention, the hold requirement, the key constraint, final inquiry timing and an AI correction classification. The altered copies were excluded from delivery.
- PlantUML ran in check-only mode. All six diagrams were regenerated separately and matched the stored SVG previews byte for byte.
- The review checked YAML, JSON, XML, project references and Bash syntax for scripts and workflow steps. Password checks covered generation, persistence, conflicting values, a supplied value, reuse, an empty file, a newline and a symbolic link. They used the local user's group instead of Docker group 20001. Actual container permissions still required a live run.
- A simulated curl tested `smoke.sh` because local sockets were unavailable. The earlier check accepted a valid response and five invalid responses. The corrected check rejected unhealthy status, unavailable SQL, incomplete OpenAPI, HTTP 302, HTML and HTTP 503. The CI checks accepted a passing TRX with coverage and rejected zero passing tests, missing coverage and zero measurable lines. These simulations exercised the checks themselves.
- During this review, `dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release` stopped because dotnet was unavailable. Neither `docker compose config --quiet` nor `docker compose up -d --build` ran because Compose was unavailable. `docker info` returned access denied. Restore, build, live lint, runtime and GitHub Actions therefore remained unverified in this snapshot.
- The four starter tests cover allowed state names and quote calculations. Actual money movements and state transitions still need tests. The current `/ready` probe runs `SELECT 1` against `master` and verifies server connectivity only. Checking PayLinkDB depends on migrations.

## 5. Updated requirements traceability matrix

The [full traceability matrix](requirements-traceability.md) names the three scenarios for every requirement. The summary below records implementation status at review time. Deferred items are optional.

| FR | Priority | Story | Module | Hard cases | Owner | Runtime |
|---|---|---|---|---|---|---|
| FR-1 | Must | US-01 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-2 | Should | US-02 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-3 | Must | US-03 | Accounts and Wallet | HC4 | M1 | BLOCKED |
| FR-4 | Must | US-04 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-5 | Must | US-05 | Accounts and Wallet | HC4 | M1 | BLOCKED |
| FR-6 | Must | US-06 | Biller Catalog | HC8 | M3 | BLOCKED |
| FR-7 | Must | US-07 | Biller Catalog | — | M3 | BLOCKED |
| FR-8 | Must | US-08 | Payment Processing | — | M2 + M3 | BLOCKED |
| FR-9 | Must | US-09 | Payment Processing | HC1, HC4 | M2 + M1 | BLOCKED |
| FR-10 | Must | US-10 | Payment Processing | HC1 | M2 | BLOCKED |
| FR-11 | Must | US-11 | Payment Processing | HC2, HC3, HC6 | M2 | BLOCKED |
| FR-12 | Must | US-12 | Payment Processing | HC2, HC3, HC4 | M2 + M1 | BLOCKED |
| FR-13 | Must | US-13 | Payment Processing | HC2 | M2 + M3 | BLOCKED |
| FR-14 | Must | US-14 | Biller Integration | HC6 | M3 + M2 | BLOCKED |
| FR-15 | Must | US-15 | Biller Integration | HC3, HC8 | M3 | BLOCKED |
| FR-16 | Must | US-16 | Fees and Commissions | — | M2 | BLOCKED |
| FR-17 | Should | US-17 | Fees and Commissions | HC6 | M2 + M1 | BLOCKED |
| FR-18 | Must | US-18 | Fraud Checks | — | M1 + M2 | BLOCKED |
| FR-19 | Should | US-19 | Fraud Checks | — | M1 | BLOCKED |
| FR-20 | Must | US-20 | Payment Processing | — | M2 | BLOCKED |
| FR-21 | Should | US-21 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-22 | Must | US-22 | Notifications | HC3, HC5 | M4 | BLOCKED |
| FR-23 | Should | US-23 | Notifications | HC5 | M4 | BLOCKED |
| FR-24 | Should | US-24 | Fees and Fraud Checks | — | M2 + M1 | BLOCKED |
| FR-25 | Must | US-25 | Accounts and Wallet | HC7 | M1 + all | BLOCKED |
| FR-26 | Should | US-26 | Reconciliation | HC7 | M4 + M2 | BLOCKED |
| FR-27 | Could | US-27 | Payment Processing | — | Optional | Deferred |
| FR-28 | Could | US-28 | Payment Processing | — | Optional | Deferred |

## 6. Remaining work in priority order

1. **P0 — M4 and the repository owner.** Start from a clean clone on a machine with Docker Compose and .NET 8. Run from the directory containing compose.yaml. Verify GitHub settings, PR review, the original phase-1 history and the PDF receipt. Preserve the tag. Rotate any previously exposed credentials wherever they were used.
2. **P0 — M1, M2 and M3.** Implement accounts, ledger, holds, fraud checks, fees, payments, catalog and three mock billers. M1 generates migrations after merging the entity mappings. Keep separate red, green and refactor commits for at least three features. Record a working system before changing the architecture.
3. **P1 — All members.** Demonstrate at least six modules, ten migrated tables, twenty documented REST operations and a simple CLI. M2 owns HC1, HC2 and HC3. M1 owns HC4. M4 owns HC5 and HC7. M3 owns HC6 and HC8. Measure the six NFRs and demonstrate domain line coverage above 70% for the final submission.
4. **P1 — M4 and M3.** Once the monolith works, move Notifications and Reconciliation to the broker. Isolate ElectroCo v2 in the integration layer and list the files actually affected. Complete local deployment from main, health checks and rollback.
5. **P2 — Documentation and submission.** Collect evidence continuously. Document five patterns with before and after examples, AI critiques, three ADRs, quality analysis and a deployment comparison. Record five new prompt entries and five genuine rejected or corrected suggestions. Check role rotation and test the README from a fresh clone. Prepare a report of at most 15 pages, an eight-minute video and a reviewed final tag. Submission is due on 18 December. Individual discussions begin on 19 December.

The ten outstanding §4 deliverables were the working system, tests and TDD evidence, five patterns, architecture evolution, v2 change, deployment, deployment comparison, final report, video, and Phase 2 log with a verified README. This correction audit is separate from the final course report. NetCo batch processing, FR-27 and FR-28 are optional.

## 7. File inventory for the correction pass

Paths are relative to the project root. The ZIP column compares content with the initial starter archive. Workspace compares content with the older Software-Project folder. Unchanged files are shown to distinguish carried-over work. The 12 files in the older external docs folder were synchronized and linked to the project. The archive contains a single project root.

Compared with the starter archive, the correction pass changed 26 files, added 4 and retained 34 unchanged, for a total of 64. The table uses the current English file names. Counts describe the original correction pass and exclude the later translation.

| File | ZIP | Workspace |
|---|---|---|
| `.config/dotnet-tools.json` | Same | Added |
| `.dockerignore` | Same | Added |
| `.editorconfig` | Same | Added |
| `.gitattributes` | Same | Added |
| `.github/pull_request_template.md` | Same | Added |
| `.github/workflows/ci.yml` | Changed | Changed |
| `.gitignore` | Same | Changed |
| `Dockerfile` | Same | Changed |
| `PayLink/Contracts/Ports.cs` | Same | Added |
| `PayLink/Controllers/WeatherForecastController.cs` | Added | Same |
| `PayLink/Data/PayLinkDbContext.cs` | Same | Added |
| `PayLink/Modules/Accounts/Registration.cs` | Same | Added |
| `PayLink/Modules/Billers/Registration.cs` | Same | Added |
| `PayLink/Modules/Checkout/Registration.cs` | Same | Added |
| `PayLink/Modules/Messaging/Registration.cs` | Same | Added |
| `PayLink/PayLink.csproj` | Same | Changed |
| `PayLink/PayLink.http` | Changed | Changed |
| `PayLink/Program.cs` | Changed | Changed |
| `PayLink/Properties/launchSettings.json` | Same | Changed |
| `PayLink/WeatherForecast.cs` | Added | Same |
| `PayLink/data/PayLinkContent.cs` | — | Moved |
| `README.md` | Changed | Added |
| `compose.yaml` | Changed | Changed |
| `docs/PayLink-Audit.md` | Added | Added |
| `docs/adr/README.md` | Same | Added |
| `docs/brief/PayLink Year Work Project - Student Brief.docx` | Same | Added |
| `docs/design/README.md` | Changed | Added |
| `docs/design/diagram-review.md` | Changed | Added |
| `docs/design/domain-class.puml` | Changed | Added |
| `docs/design/er-diagram.puml` | Changed | Added |
| `docs/design/payment-state.puml` | Same | Added |
| `docs/design/preview/domain-class.svg` | Changed | Added |
| `docs/design/preview/er-diagram.svg` | Changed | Added |
| `docs/design/preview/payment-state.svg` | Same | Added |
| `docs/design/preview/sequence-pay-bill.svg` | Changed | Added |
| `docs/design/preview/sequence-refund-failed-payment.svg` | Changed | Added |
| `docs/design/preview/use-case.svg` | Same | Added |
| `docs/design/sequence-pay-bill.puml` | Changed | Added |
| `docs/design/sequence-refund-failed-payment.puml` | Changed | Added |
| `docs/design/use-case.puml` | Same | Added |
| `docs/evidence/M1.md` | Same | Added |
| `docs/evidence/M2.md` | Same | Added |
| `docs/evidence/M3.md` | Same | Added |
| `docs/evidence/M4.md` | Same | Added |
| `docs/phase1-devops-notes.md` | Same | Added |
| `docs/phase1-review.md` | Changed | Added |
| `docs/prompt-log.md` | Same | Added |
| `docs/requirements-decisions.md` | Same | Added |
| `docs/requirements-traceability.md` | Changed | Added |
| `docs/requirements.md` | Same | Added |
| `docs/requirements.pdf` | Same | Added |
| `docs/team/EVIDENCE.md` | Same | Added |
| `docs/team/M1-Wallet.md` | Changed | Added |
| `docs/team/M2-Payments.md` | Changed | Added |
| `docs/team/M3-Billers.md` | Changed | Added |
| `docs/team/M4-DevOps.md` | Changed | Added |
| `docs/team/START-HERE.md` | Changed | Added |
| `scripts/check-phase1.py` | Changed | Added |
| `scripts/init-env.sh` | Changed | Added |
| `scripts/smoke.sh` | Changed | Added |
| `tests/PayLink.Tests/PayLink.Tests.csproj` | Same | Changed |
| `tests/PayLink.Tests/QuoteTests.cs` | Added | Added |
| `tests/PayLink.Tests/StarterTests.cs` | Changed | Added |
| `tests/PayLink.Tests/UnitTest1.cs` | — | Moved |

The old paths `PayLink/data/PayLinkContent.cs` and `tests/PayLink.Tests/UnitTest1.cs` moved to `PayLink/Data/PayLinkDbContext.cs` and `tests/PayLink.Tests/QuoteTests.cs`, respectively. All 60 starter files were retained. Both WeatherForecast files from the original project were preserved unchanged.

The separate traceability matrix matched the copy inside the project. The original review also included a standalone HTML version of this report.

**Baseline archive SHA-256**

`9f63db529b21fe40f95f3624fac99700a7692389be8c272a8f711a533c425885`

# Phase 2 evidence and release checks

Use one evidence file per person in `docs/evidence/`. M1 integrates the final report and prompt log. Other owners supply measured facts and links. Keep one private repository, protect main, track issues and require review by a different teammate. Record the real names of the requirements/product, quality/DevOps and architecture leads in both phases. Rotate the three roles based on your actual Phase 1 assignments. Member numbers here identify code ownership only.

## Coverage of the eight hard cases

| Case | Test owner | Proof required from the integrated system |
|---|---|---|
| HC1 | M2 | One payment, dispatch and debit for a repeated key, original response replayed |
| HC2 | M2 | At 10 s of a 12 s call, Unknown, processing notice, hold retained, bounded queries |
| HC3 | M2 | AquaCo fault, Failed then Refunded, full release and explanatory SMS |
| HC4 | M1 | Two simultaneous payments, one success and one rejection, no negative balance |
| HC5 | M4 | SMS outage, four attempts, Undelivered, payment remains Completed |
| HC6 | M3 | Two TopUpNet successes, one capture and commission, duplicate logged and acknowledged |
| HC7 | M4 | Settlement contradicts Failed, discrepancy visible to support, no blind ledger edit |
| HC8 | M3 | New adapter and configuration only, other modules unchanged and passing |

## Release gates

- [ ] M1 maps the 19 Must requirements, all covered Should cases, and explicit optional deferrals. Count at least 6 separately testable modules, 10 migrated relational tables, 20 documented REST operations, 3 working HTTP biller mocks, an asynchronous flow and a small web or CLI client.
- [ ] Test all eight cases above, API and real database integration. Preserve real red, green and refactor commit sets for at least 3 features. Report domain line coverage **above** 70% from CI with the measured scope. Measure zero duplicate charges and zero negative balances, 100 successful payments/s for 60 seconds, provider isolation, add-a-biller change scope, 100% audit coverage and test coverage. Mark missed targets honestly.
- [ ] Show five actual patterns with folder mapping. M1 covers Chain of Responsibility, M2 State and Strategy, M3 Adapter, M4 Observer. Each note includes problem, code before, AI refactoring prompt and answer, human critique and final code.
- [ ] Three ADRs under docs/adr each compare at least two options with trade-offs. M2 owns style and the one-page quality analysis. M4 owns communication and broker evolution. M1 owns data. Record running monolith before and both event consumers after.
- [ ] M3 documents actual ElectroCo v2 changed files, signed requests, renamed fields and piaster conversion, with unchanged-module proof. Include this list in the final PDF.
- [ ] M4 proves each push builds, lints, tests, reports coverage and builds all images. A push to main deploys to a team machine. Record health, rollback, fresh-clone startup in two commands and one page comparing local, VM and managed containers for cost, scaling and risk.
- [ ] M1 integrates at least 5 new prompt-log entries and at least 5 genuine AI suggestions rejected or fixed with reasons. No invented responses or results. Use AI on design, code, tests, refactoring, ADRs and CI. Attribute the AI tool in commits where it wrote over half of the change.
- [ ] M1 exports a single final PDF of at most 15 pages. Suggested allocation is one page for team and scope, two for architecture and quality, four for the pattern catalogue, three for testing and measured NFRs, one for v2, two for deployment and comparison, one for prompt-log numbers and lessons, and one for traceability. Link complete source evidence in the tagged private repo.
- [ ] M3 coordinates an eight-minute demo. Allow 0–1 min startup, 1–3 min successful bill, 3–5 min refusal and refund, 5–8 min actual pipeline deploying and health. Include a playable video or permitted accessible course link in the tagged materials.
- [ ] Verify a clean clone of the reviewed release commit. A human maintainer creates and pushes the final tag and uploads the report by Friday 18 December. Each student practises one timed 20-minute change with a test plus 10 minutes of explanation for discussion from Saturday 19 December.

The rubric allocates 60 points to the Phase 2 system and evidence and 10 separately to individual discussion. This checklist is a plan. Only check items supported by run results or reviewed artifacts.

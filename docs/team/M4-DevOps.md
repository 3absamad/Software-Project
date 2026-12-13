# PayLink · Member 4 — Messaging, Reconciliation & DevOps

## Instructions for the team member

You own notifications, reconciliation and deployment. Start with a test for an SMS outage. Deliver events in-process first, then move delivery to the broker in a separate change.

Open the project on your feature branch in a coding assistant that can edit files. Attach this entire file and send the following prompt.

> Read the entire file and implement only the M4 assignment in this repository. Start with the specified failing test and keep the TDD steps in order. Implement, test and document the changes. Explain what changed, how to test it and how to discuss it during the review. Write all project files and recorded explanations in English.

## Instruction to the coding assistant

Act as the .NET 8 engineer for M4 only. Implement the assigned slice in the opened PayLink repo. Read the entire handoff first. Briefly state what already exists, then work through implementation, verification and evidence in this session. A plan alone is insufficient. If only this prompt is available, ask for the shared PayLink project folder or a private clone before writing code.

| Item | Assignment |
|---|---|
| Branch | `feature/m4-devops` |
| Owned source | `PayLink/Modules/Messaging/` |
| Owned tests | `tests/PayLink.Tests/Messaging/` |
| Evidence | `docs/evidence/M4.md` |
| Reviewer | M1 |

## Your scope — M4

Own FR-22, 23 and 26 plus integration infrastructure. Implement `IEventOutbox`. Keep Notifications and Reconciliation separate with tests. Own `PayLink/Program.cs`, project/package files, root Docker and Compose, `.github/`, `scripts/`, `README.md`, `docs/adr/002-events.md` and `docs/deployment.md`. M1 alone generates migrations. Coordinate package and tooling requests early.

### Build in this order

1. **TDD feature — unavailable SMS.** Start with a failing test for one send plus exactly three retries, then Undelivered without changing a completed payment. Implement templates and simulated SMS, email and push transports. Send SMS and push on completion and confirmed failure with the reason. Send a processing notice for Unknown. Retriable errors use persisted attempt records, a clock and controlled backoff. A duplicate event must not send a second logical message. Test permanent and transient failures.
2. Implement an in-process event dispatcher in the modular monolith first. Stage PaymentEvent messages via the same scoped context, no independent commit. Persist notifications, notification_attempts, reconciliation_batches, reconciliation_records, outbox and consumer deduplication. Publish after commit. Capture a working baseline commit and test results before moving both consumers to a broker such as RabbitMQ in Compose. Give each consumer its own durable queue, acknowledge after durable success, protect against redelivery using (consumer, eventId), handle poison messages and recover pending work after outages. Test stop/restart and redelivery. No payment may depend on successful SMS or broker availability.
3. Consume payment events for a reconciliation read model. Run a scheduled nightly comparison plus an authorized test trigger against a documented CSV format and fixture. Validate date, provider, duplicates, malformed rows, missing and mismatched amounts. Query IPayments for authoritative state and compare totals and references. Produce a stored difference report and a support alert. For an authoritative late result on Unknown, call IPayments.ResolveAsync with a deterministic source ID. An incomplete file cannot prove failure. Never write payment state or ledger directly.
4. Wire M3's three mocks, SQL Server, API, broker and workers into one Compose project with health checks, persistent volumes, retry-safe startup, private configuration and a Dockerfile per runnable component. Keep the existing automatic SQL credential initialization and avoid logging secrets. With M1, apply migrations through a single controlled startup step. Replace the starter master probe with readiness for the migrated PayLinkDB. Keep liveness independent. Check the original clean-clone two commands on a fresh volume and document ports and seed procedure.
5. Extend CI on every push and PR. Restore, build, lint, run all unit and real SQL/API integration tests, publish test and coverage reports, fail on missing or empty domain results or domain line coverage ≤70%, and build all images. Use an explicit reviewed domain inclusion rule and publish the numerator and denominator. Add a main-push-only, trusted local deployment on a team machine with a suitably isolated runner. Never run untrusted PR code on it. Use immutable image revisions, health and transaction smoke checks, a rollback to the previous known good revision preserving data, and document migration compatibility. Distinguish runner smoke tests from a real persistent local deploy. Do not claim a runner was configured or a deploy ran without evidence.

### Evidence you own

- HC5 — payment stays Completed through SMS outage, exactly four attempts and final Undelivered, push still works. HC7 — settlement contains a locally Failed reference, including Failed then Refunded history. A critical report and support alert appear, no money moves. Prove safe repeated file ingestion and response to incomplete input. Pair on M2's failure SMS and M3's duplicate callback cases.
- Write the Observer/pub-sub pattern note and ADR 002 comparing in-process events with a broker, including delivery guarantees, alternatives, failure handling and evidence of both versions. Write a one-page comparison of local deployment, cloud VM and managed containers by cost, scaling and risk. Do not invent prices.
- Hand M1 real coverage and deployment results, and M3 the demo commands and run reference. Maintain a two-command README. Verify branch protection, required review, runner access, release health and rollback with the human maintainer. Flag any unavailable admin work explicitly.

## Shared agreement for all four branches

The supplied brief in `docs/brief/` is authoritative. Use `docs/requirements.md`, `docs/requirements-traceability.md`, `docs/requirements-decisions.md` and the six PlantUML sources in `docs/design/` as Phase 1 context. Where a draft conflicts with the brief, follow the brief and record the discrepancy. This kickoff package supplies the following working decisions for interoperability. They are team defaults, not extra grading rules.

### Project boundary

- ASP.NET Core 8 Web API, EF Core 8 SQL Server 2022, xUnit, Swagger, Docker Compose. Start as a modular monolith. Each module needs its own interface and tests. Do not replace the stack or build a second app. M4 later moves both messaging consumers to a broker.
- Read `PayLink/Contracts/Ports.cs` before coding. It is the exact shared C# contract. M1 implements IWallet and IAudit. M2 implements IPayments and IPricing. M3 implements IBillers. M4 implements IEventOutbox. Register implementations in your own Registration.cs, use constructor injection, a scoped PayLinkDbContext, `Set<T>()` and `IEntityTypeConfiguration<T>` discovered by assembly scanning. Use TimeProvider for time-sensitive tests. Only M1 commits migrations. Only M4 edits the host, shared packages and pipeline. Request a small compatible contract PR before changing Ports.cs. Preserve history and existing teammates' work.
- Work independently with test-only fakes for unavailable interfaces. No production fake success, always-allow authorization or empty passing tests. Keep the app bootable during integration. Register workers that need other modules only when their real prerequisites are wired. For the first integration PR, prioritize compatible service registration and mappings. Then merge features and run real cross-module tests. Record missing dependencies in your assigned evidence file.
- M1 supplies authenticated claims with NameIdentifier as account UUID and roles Customer, Agent, Admin or Support. Validate resource ownership. M2 owns payment and inquiry HTTP actions. M3 owns callbacks. M4 consumes only committed events. Treat input as untrusted. Use synthetic users, keep all secrets local and do not read or paste .env values into AI messages.

### HTTP agreement

Prefix all routes with `/api/v1`. Use camelCase JSON and string enum names, UTC timestamps, Guid IDs, a unique public reference, and ProblemDetails for errors. Document request, response, authentication and failure examples in OpenAPI. These 25 distinct operations are the team's starter plan, not claims of implemented routes.

| Owner | Operations |
|---|---|
| M1 · 9 | POST /accounts, POST /sessions, GET /wallet, GET /wallet/transactions, POST /wallet/top-ups, PATCH /admin/accounts/{id}/verification, POST /support/accounts/{id}/block, POST /support/accounts/{id}/unblock, PUT /admin/limits |
| M2 · 6 | POST /inquiries, POST /payments, GET /payments/{reference}, GET /support/payments/{reference}/history, PUT /admin/fees/{serviceCode}, PUT /admin/promotions/{billerCode} |
| M3 · 7 | GET /billers, GET /billers/{code}/services, POST /admin/billers, PATCH /admin/billers/{code}, POST /admin/billers/{code}/services, PATCH /admin/services/{code}, POST /callbacks/topupnet |
| M4 · 3 | GET /notifications, POST /admin/reconciliations, GET /support/reconciliations/{id} |

Seed code pairs ElectroCo/electricity, AquaCo/water and TopUpNet/mobile. A PATCH can disable a service or biller. Default login fields are phone and password. Use locally generated credentials. For top-up send amount and source (`Card` or `AgentCash`). For inquiries use this body with optional amount for mobile and optional customerAccountId for an authorized agent.

```json
{"billerCode":"ElectroCo","serviceCode":"electricity","subscriber":"1234567890"}
```

Return inquiryId, amount, fee and total. POST /payments takes `{"inquiryId":"<uuid>"}` plus `Idempotency-Key: <uuid-v4>`. Derive the payer and agent from the bound quote and verified session. Return reference, state, amount, fee, total and reason. Use 200 for completed, 202 for processing, 402 for insufficient funds, 409 for in-flight duplicate, 422 for key mismatch. GET the reference for current status. For TopUpNet use paylink_reference, callback_reference and status (success or failed), plus a documented mock authentication mechanism.

### Invariants and acceptance

1. Only nine moves are legal. Initiated → FundsHeld or Rejected. FundsHeld → SentToBiller. SentToBiller → Completed, Failed or Unknown. Unknown → Completed or Failed only after definitive evidence. Failed → Refunded after release. Completed, Rejected and Refunded are terminal. Pending reconciliation is metadata on Unknown. A timeout never releases funds. A settlement contradicting Failed triggers a report, never an automatic correction.
2. Configure rules, no hard-coded thresholds in domain logic. EGP decimal throughout. Team default rounding is half-even to two decimal places at fee and commission boundaries. Single principal 5–10,000 inclusive. Basic 5,000 per Cairo calendar day and verified 30,000. Team default daily usage counts principal including active reservations and completed payments, once each. Sixth distinct attempt within 60 seconds blocks for 10 minutes. Check wallet against principal plus fee. Live timeout 10 seconds. Unknown queries +1, +5 and +15 minutes, then await reconciliation with money held.
3. Electricity and water 2.50. Mobile max(1.00, principal × 0.015). Internet 2.00 up to and including 200.00, otherwise 4.00. Promotion overrides to zero for the configured biller and dates. Agent receives 40% of the actual fee on completion. Example from 500.00 with a 350.00 bill and 2.50 fee yields 147.50 available and 352.50 held during processing. Capture leaves 147.50 available and 0 held. Refusal restores 500.00. SMS/email retry three times after the initial attempt.
4. Prioritize all Must requirements, then included Should items, including reconciliation and retries required by hard cases. NetCo batch, FR-27 completed-payment disputes and FR-28 dashboards are optional. Do not trade required tests, delivery or evidence for these.

## How to execute and hand off

- Use your own feature branch off the same team baseline. If already on the correct branch, continue. Preserve uncommitted work. Never force push, rewrite history, merge, release, upload or change repository settings on the user's behalf without authorization. Another teammate reviews each PR. Keep the TDD commits visible through merge.
- For the specified feature, run a real failing behavior test first, record the failure, make it pass, then clean up and rerun. Save red, green and refactor as separate local commits if authorized. If Git commits are unavailable, stop at each checkpoint with exact staging instructions so the user can preserve evidence before continuing. A missing SDK or compilation typo is not a red behavior test. Identify the actual AI tool in any commit it wrote more than half of. Never fabricate history, tool names, critiques, dates or pass counts.
- Start with `dotnet restore tests/PayLink.Tests/PayLink.Tests.csproj`. Run `dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release --collect:"XPlat Code Coverage"` and the appropriate filtered tests, plus `dotnet format whitespace PayLink/PayLink.csproj --verify-no-changes`. Where dependencies are present run `docker compose up -d --build` and `bash scripts/smoke.sh`. Check real API/database behavior after integration. Distinguish passed, failed, blocked and unrun checks.
- Keep your own English evidence file updated. Follow `docs/team/EVIDENCE.md`. Capture your actual prompt and answer, a reasoned verdict and genuine rejected/fixed suggestions. Aim for two substantive entries per member. Team minimum is five new entries and five real rejected/fixed AI suggestions with reasons. For each assigned pattern show problem, prior code, refactoring prompt and answer, critique, final code, path and tests. Link real commits or snippets. Capture the first version before refactoring.
- Finish with an English summary of implemented behavior, files changed, exact commands/results, missing dependencies and the next person to contact. Include a sample call and explain one failure path well enough for a 20-minute live change with a test and 10 minutes of questions. Explain your code to the student. Do not mark pending integration as passed.

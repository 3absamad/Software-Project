# PayLink · Member 3 — Billers, Mocks & ElectroCo v2

## Instructions for the team member

You own the biller catalog, mock providers and integration adapters. Get ElectroCo v1 working and tested before implementing v2. Keep the v2 change separate so reviewers can see exactly what changed.

Open the project on your feature branch in a coding assistant that can edit files. Attach this entire file and send the following prompt.

> Read the entire file and implement only the M3 assignment in this repository. Start with the specified failing test and keep the TDD steps in order. Implement, test and document the changes. Explain what changed, how to test it and how to discuss it during the review. Write all project files and recorded explanations in English.

## Instruction to the coding assistant

Act as the .NET 8 engineer for M3 only. Implement the assigned slice in the opened PayLink repo. Read the entire handoff first. Briefly state what already exists, then work through implementation, verification and evidence in this session. A plan alone is insufficient. If only this prompt is available, ask for the shared PayLink project folder or a private clone before writing code.

| Item | Assignment |
|---|---|
| Branch | `feature/m3-billers` |
| Owned source | `PayLink/Modules/Billers/` |
| Owned tests | `tests/PayLink.Tests/Billers/` |
| Evidence | `docs/evidence/M3.md` |
| Reviewer | M4 |

## Your scope — M3

Own FR-6, 7, 14 and 15 and transport for FR-8/13. Implement `IBillers`. Keep Catalog and Integration separate, each with tests. Own `mocks/`, `client/`, `benchmarks/`, `docs/electroco-v2.md` and demo materials in `docs/demo/`. Provide a Dockerfile for each runnable mock. M4 owns the root Compose file. M2 alone changes payment states.

### Build in this order

1. **TDD feature — adapter mapping.** Begin with a failing test for an AquaCo XML refusal mapped to Refused with a useful reason. Add the minimum parsing and then extract the Adapter pattern. Build a configuration-driven factory or registry keyed by biller code. Keep wire DTOs and protocol errors inside adapters. Add billers, biller_services, service_input_fields and biller_callbacks mappings. Seed the three services in the shared map. Validate active flags, subscriber fields and min/max on inquiry and before dispatch. Audit admin mutations through IAudit.
2. Implement three real local HTTP mocks. Send M4 their exact build contexts, health routes and environment settings early. Use Compose DNS electroco, aquaco, topupnet on internal port 8080 and API callback host api:8080. Provide deterministic test scenarios via local-only mock controls, never public production payment fields. Implement separate inquiry, payment and query routes using a stable reference. Return the saved result for a duplicate mock payment reference. Use isolated HTTP clients, 10 s live timeout, no automatic payment resends. Normalize confirmed, refused, accepted and inconclusive outcomes. If the external result is uncertain, never turn it into a definitive refusal.
3. ElectroCo v1 uses JSON, a meter number, EGP and immediate confirmation under one second, plus a configurable 12-second payment delay. AquaCo uses SOAP-style HTTP XML, 2–4 seconds latency, different fields and faults, and rejects overpayment. Provide a deterministic post-inquiry refusal for the demo. TopUpNet accepts JSON immediately then sends a success or failed callback after a configurable delay. Include duplicate delivery and status lookup. Authenticate callbacks, validate biller and reference, use a durable unique delivery key, and pass a stable sourceId into IPayments.ResolveAsync. Log and acknowledge duplicates with 200. Ensure an interrupted first attempt can resume safely. Do not inject IPayments into the gateway itself.
4. Prove v1 works and record its real commit. Prearrange the v2 mock contract and signing secret injection with M4 before the measured change. Then implement **ElectroCo v2 in an isolated commit** confined to its integration folder, including its integration-specific configuration as needed. Rename wire fields, convert exact EGP to checked integer piasters, and sign every inquiry, payment and query. If unspecified, document a local HMAC-SHA256 canonical format, verify signatures at the mock, and test altered or unsigned payloads. Prove 350.00 becomes 35000, keep the 2.50 fee inside PayLink. Put test harness, dual-version mock preparation and later report edits in separate commits. Record real before/after SHAs, `git diff --name-only BEFORE AFTER` and unchanged module tests. Report any scope leak honestly.
5. Make a minimal working CLI using HTTP with safe local configuration. Demonstrate login, top-up, inquiry, payment, history and a refusal/refund. Run it against the integrated stack. Write a reproducible load driver using sufficient synthetic accounts, unique inquiries and keys to respect velocity and daily limits. Measure 100 successful payments/s sustained for 60 s, show per-second successes, latency, errors, environment and attained throughput. A lower result must be reported honestly. Verify another provider can succeed during one outage.

### Evidence you own

- HC6 — send the same TopUpNet success twice, including overlap. Verify one capture, one commission, one completion notification set, logged duplicate and HTTP 200. Also test a failed callback and inconsistent reference. HC8 — add a test-only GasCo adapter plus config, run existing biller regressions and show the changed-file list. Keep payment, wallet, fraud and catalog logic untouched. Provide M2 deterministic HC2/3 modes.
- Write the Adapter note and send M1 exact v2 evidence and NFR measurements. Prepare the 8-minute recording with the team. Show a real successful payment, a refused payment and restored balance, then M4's genuine main deployment and health check. Supply a timed script, commands and synthetic data, and label any unrecorded video as pending.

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

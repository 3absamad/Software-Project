# PayLink · Member 2 — Payments, Fees & State

## Instructions for the team member

You own the payment flow from inquiry to final outcome, including fees. Start by testing payment state transitions. Use test doubles for the wallet, billers and notifications until the other modules are ready.

Open the project on your feature branch in a coding assistant that can edit files. Attach this entire file and send the following prompt.

> Read the entire file and implement only the M2 assignment in this repository. Start with the specified failing test and keep the TDD steps in order. Implement, test and document the changes. Explain what changed, how to test it and how to discuss it during the review. Write all project files and recorded explanations in English.

## Instruction to the coding assistant

Act as the .NET 8 engineer for M2 only. Implement the assigned slice in the opened PayLink repo. Read the entire handoff first. Briefly state what already exists, then work through implementation, verification and evidence in this session. A plan alone is insufficient. If only this prompt is available, ask for the shared PayLink project folder or a private clone before writing code.

| Item | Assignment |
|---|---|
| Branch | `feature/m2-payments` |
| Owned source | `PayLink/Modules/Checkout/` |
| Owned tests | `tests/PayLink.Tests/Checkout/` |
| Evidence | `docs/evidence/M2.md` |
| Reviewer | M3 |

## Your scope — M2

Own FR-8–13, 16–18 and 20, the fee side of FR-24, and state handling for FR-14. Implement `IPayments` and `IPricing`. Separate Payments and Fees into distinct subpackages, each with tests and a public interface. Own `docs/adr/001-style.md` and the one-page quality analysis in `docs/architecture-quality.md`. No direct SQL against wallet, catalog or messaging tables.

### Build in this order

1. **TDD feature — State pattern.** Start with a failing transition test that forbids Unknown → Refunded. Implement only the nine allowed transitions. Parameterize all 64 ordered pairs including self-transitions. Persist a chronological history with reasons and timestamps. A late or repeated terminal event is logged and ignored before entering the state machine. The state machine itself rejects illegal moves.
2. Implement Strategy for fixed, percentage/minimum, tiered and promotion pricing. Price on the server. Commission is a fraction of the charged fee only if an authorized agent is involved. Use audited, reloadable fee/promotion settings. For inquiry, call M3's InquireAsync, validate enabled service and bounds, calculate price, persist a short-lived account-bound quote and return an inquiryId, amount, fee and total. Do not allow a client to change the quoted price, subscriber or payer. Require fresh confirmation after expiry or a material price change.
3. Map payments, payment history, idempotency_records, inquiries, fee_rules, promotions, agent_commissions and retry jobs. Claim (debited account, Idempotency-Key) with a unique index, canonical request hash and response cache. Check for replay before consuming a quote or calling a biller. Identical completed request returns the same HTTP code and body. For an in-flight copy return 409, for key reuse with changed payload 422. Preserve replay for at least 48 hours. Reject a consumed inquiry under a different key. Keep a stable unique payment reference across every call.
4. In one short transaction create Initiated, ask IWallet.TryHoldAsync, persist Rejected with reason or FundsHeld, and commit. Ensure the held state can recover after a crash. Record dispatch intent and SentToBiller before the external send. Never hold a SQL transaction across HTTP. Never blindly replay an ambiguous send. A confirmed dispatch calls CaptureAsync exactly once and marks Completed. A definitive refusal records Failed, releases once and records Refunded. Save payment, financial mutations, response, audit and outbox changes transactionally on resolution. Use a concurrency token plus a unique external source key to serialize callback, status and settlement races. Use a fresh scope for background work.
5. For an inconclusive send store Unknown and a processing event. Schedule status queries with M3 at +1/+5/+15 minutes from entering Unknown. No second payment request. A timely Accepted stays SentToBiller pending callback. Recover missing callbacks with a documented deadline into Unknown. Stop retries after resolution or exhaustion. Implement FindAsync, ListAsync and ResolveAsync for M3/M4 and support history. Include failed history even after Refunded. Publish one outcome event per change through IEventOutbox, with one reason-bearing failure notification for the Failed → Refunded sequence. Avoid constructor cycles with the gateway.

### Evidence you own

- HC1 — identical sequential and concurrent requests yield a single payment, one hold, one dispatch and one capture. Assert cached results and payload conflict. HC2 — ElectroCo takes 12 s, client times out at 10 s, state Unknown with 352.50 still held, processing visible. Verify simulated +1/+5/+15 queries, no fourth attempt and no automatic refund. HC3 — AquaCo refuses, history includes Failed then Refunded, 500.00 restored, zero held, failure SMS with reason. Pair with M3 and M4 for real integration assertions.
- Verify exact fee boundaries, 200.00 versus 200.01 internet pricing, minimum mobile fee, date edges, zero-fee commission, insufficient funds, support-only history, and callback versus retry races. Show M1 the exact IWallet transaction contract and M4 the emitted events.
- Write two pattern notes, State and Strategy. ADR 001 compares a layered/hexagonal modular monolith with independently deployed services. Include an actual one-page performance, availability and modifiability analysis informed by M3's measured numbers, transaction boundaries, recovery behavior and change diff. Send M1 your report material.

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

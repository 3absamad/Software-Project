# PayLink · Member 1 — Accounts, Wallet & Fraud

## Instructions for the team member

You own accounts and wallet transactions. Start with a test that proves two concurrent requests cannot spend the same balance twice. Once the team has merged its entity mappings, you alone generate the EF migrations.

Open the project on your feature branch in a coding assistant that can edit files. Attach this entire file and send the following prompt.

> Read the entire file and implement only the M1 assignment in this repository. Start with the specified failing test and keep the TDD steps in order. Implement, test and document the changes. Explain what changed, how to test it and how to discuss it during the review. Write all project files and recorded explanations in English.

## Instruction to the coding assistant

Act as the .NET 8 engineer for M1 only. Implement the assigned slice in the opened PayLink repo. Read the entire handoff first. Briefly state what already exists, then work through implementation, verification and evidence in this session. A plan alone is insufficient. If only this prompt is available, ask for the shared PayLink project folder or a private clone before writing code.

| Item | Assignment |
|---|---|
| Branch | `feature/m1-wallet` |
| Owned source | `PayLink/Modules/Accounts/` |
| Owned tests | `tests/PayLink.Tests/Accounts/` |
| Evidence | `docs/evidence/M1.md` |
| Reviewer | M2 |

## Your scope — M1

Own FR-1–5, 21 and 25, the limit and blocking rules of FR-18/19/24, and the ledger side of FR-12/17. Implement `IWallet` and `IAudit`. M2 calls your interfaces and alone changes payment states. Keep Accounts, Wallet and Fraud in distinct subpackages with separate tests. You also own `PayLink/Data/`, `PayLink/Migrations/`, and `docs/adr/003-data.md`.

### Build in this order

1. **TDD feature — conditional hold.** Start with a wallet funded by a ledger credit of 500.00 EGP. For different payment IDs and a total of 400.00 each, only one can reserve funds. Test the invariant first, then implement it, then extract the rules. Exercise an actual race with separate SQL Server contexts and a start barrier. A process-local lock or an EF in-memory test cannot prove the SQL property.
2. Register basic customers and authenticate them. Use the existing ASP.NET Core authentication hook, password hashing and server-verified claims. For the local demo, use a cookie scheme with CSRF protection on browser mutations or a documented bearer scheme. Provide M3 with the login example, role values and local-only synthetic seed procedure. Keep secrets out of Git. Enforce customer/agent ownership, support block/unblock, admin verification and operator authorization. A public signup must never choose a privileged role.
3. Map one Account with CustomerProfile or AgentProfile and Wallet, immutable ledger_transactions and ledger_entries, holds, audit_logs, plus rule settings and attempt history as needed. Store UTC instants as SQL Server datetimeoffset, IDs as uniqueidentifier and money as decimal(18,2). Derive available and held from balanced postings. Top-ups use simulated card or authorized agent cash. Capture settles the principal, books fee income and transfers commission from fee income to the agent exactly once. A refusal releases the entire hold once. Audit all top-ups, reservations, releases, captures, commission and admin changes with actor, UTC time, reference, reason and ledger link in the same transaction.
4. Implement Chain of Responsibility for blocked status, per-payment and daily limits, velocity and available funds. Under M2's current SQL transaction serialize the account check and reservation with SQL Server-compatible locking or a tested optimistic retry. Don't use PostgreSQL FOR UPDATE. Track usage by payment ID under your own module, including active holds and captures, excluding releases. Persist the sixth attempt's block even when the payment is rejected. Return a Decision with a stable reason. Replays must never reserve twice. Enforce unique payment/operation keys and unambiguous capture versus release.
5. Implement the M1 HTTP rows in the shared map. Add a configurable, audited limits update without restart. Grant the agent only authorized access. Publish example synthetic fixtures and a reproducible login sequence early. Review the data mappings from M2–M4 after merge. You alone generate and commit the EF migration plus snapshot. Use `dotnet tool restore`, then `dotnet ef migrations add InitialPayLink --project PayLink --startup-project PayLink` only if no baseline exists. Add incremental migrations for later merges. Verify an empty SQL database migrates and a second run is safe. Coordinate the startup migration step with M4. Never reset a teammate's database.

### Evidence you own

- HC4 — run two real API payments with distinct keys on 500.00 and totals of 400.00. Expect one Completed, one Rejected, one dispatch, available 100.00 and held 0.00. Also test the same hold, release and capture twice, failed authentication, audit completeness, 5/10,000 boundaries, daily tiers, sixth attempt, unblock and Cairo midnight.
- Cross-check an agent electricity payment from 500.00. Customer ends at 147.50, biller receives 350.00, agent receives 1.00, platform retains 1.50. During a promotion both fee and commission are zero. Prove zero double charges, zero negative balances and 100% money-to-audit linkage with recorded queries and actual counts.
- Write the Chain of Responsibility note. ADR 003 compares one shared database with module-owned mappings against separate stores and explains transaction ownership, locking and future extraction. Produce the schema-to-ERD mapping including discrepancies and at least 10 migrated relational tables.
- After integration collect all four evidence files, merge real Phase 2 rows into `docs/prompt-log.md` without altering Phase 1 and assemble the final English report in `docs/final/` using the team checklist. Do not publish placeholders as results. If evidence is pending, produce the sections you can substantiate and list missing items by owner.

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

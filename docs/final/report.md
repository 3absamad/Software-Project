# PayLink  /  Bill payment and wallet

Phase 2 engineering report   /   Integration baseline 07dd67a   /   18 December 2026

## What the integrated system demonstrated

A customer funded a wallet with EGP 1,000 and paid a simulated electricity bill. ElectroCo returned a principal of EGP 350 and a fee of EGP 2.50. A retry with the same key returned the original payment reference. AquaCo then refused a second bill. The API returned Refunded. The wallet kept EGP 647.50 available with zero held. The local inbox recorded SMS and push delivery for both outcomes.

|Area|Observed result|Evidence boundary|
|---|---|---|
|Integration|28 commits merged in PR #9|57 files changed. Main CI #57 passed in 5m01s.|
|Concurrency|One dispatch for two competing requests|EGP 500 opening funds, two EGP 400 requests, EGP 100 closing balance.|
|Upgrade|Historical rows preserved|Disposable database from 3811364 to 6f528b0.|
|Coverage|80.38% on f23b72a|Earlier measurement. Retrieve the release artifact for the final figure.|

## Delivery responsibilities

|Owner|Component and review focus|
|---|---|
|M1 / Abdelrahman Yasser|Accounts, wallet, fraud, SQL migrations, audit and evidence integration.|
|M2|Payment lifecycle, retries, fees, commissions and transaction scope.|
|M3|Provider catalogue, HTTP adapters, mock services, CLI and demo.|
|M4|Outbox, broker, notifications, reconciliation and delivery pipeline.|

The local trial on 6189274 averaged 16.567 completed payments per second and missed the sustained target of 100. Electricity and water payments succeeded while TopUpNet was offline. Deployment, review and video evidence remain separate release items.

# Architecture and ownership

A modular .NET 8 API uses SQL Server for atomic money movements and RabbitMQ for independent follow-up work.

|Boundary|Owns|Integration rule|
|---|---|---|
|Accounts / Wallet|Identity, wallets, limits, ledger, audit|Reserve, capture or release funds through the wallet port.|
|Biller Catalog|Services and input fields|Expose active services and provider-specific requirements.|
|Payment Processing|Inquiries, payments, history, retries|Use one reference per payment and persist progress before external calls.|
|Biller Integration|Transport, signing, callbacks|Convert wire data to the shared outcome model.|
|Fees / Commissions|Fee rules, promotions, agent rewards|Quote before authorization and preserve the accepted amounts.|
|Notifications|Delivery and attempt history|Handle events independently of payment completion.|
|Reconciliation|Batches, records and discrepancies|Route conflicts to support without rewriting the ledger.|

## One payment through the system

The CLI obtains a quote and posts its inquiry ID with an idempotency key. Checkout starts a SQL transaction for the hold and payment state. It commits before calling the provider so a slow HTTP response does not retain the wallet lock.

On confirmation, checkout captures the hold. A definite refusal releases it. An uncertain outcome keeps the hold until resolution. The same transaction records the outcome and outbox event. Consumers track their own receipts so retries can be handled independently.

## Architecture decisions

ADR 001 compares a shared deployment with service separation. ADR 002 covers durable event delivery. ADR 003 describes data ownership. A shared transaction simplifies settlement but makes schema coordination and SQL availability common concerns. See docs/adr/001-style.md, 002-events.md and 003-data.md.

# Quality attributes and trade-offs

The main design constraint is preserving a correct balance while network calls, callbacks and retries happen independently.

## Performance  /  shorten the lock window

Two payments against one wallet must serialize the balance decision. The wallet lock protects the check and posting in one transaction. Provider HTTP runs after commit. Different wallets can proceed independently, though contention on a busy account still limits throughput.

The local driver scheduled 120 attempts per second for 60 seconds after two seconds of warmup. With 1,488 wallets and 64 workers, 6,122 attempts waited over one second in the driver queue and were excluded before inquiry. Another 84 completions arrived outside the window. These counters cannot identify the bottleneck.

## Availability  /  keep uncertainty explicit

A provider timeout leaves funds held and records Unknown. A bounded query can establish the eventual outcome without repeating the charge. An outbox decouples payment commits from SMS availability. Delayed consumers increase notification lag and require monitoring.

ElectroCo and AquaCo each completed one payment before TopUpNet stopped and one while it was offline. Four charges of EGP 352.50 took the wallet from EGP 2,000 to EGP 590, with zero held. The test covers a single provider outage. A shared SQL outage could still affect the entire API.

## Modifiability  /  isolate provider changes

An adapter maps provider units, status codes and authentication to shared contracts. The v2 production diff touched one file. Registration and configuration determine which adapter is active. This separation still requires contract tests for wire formats and credentials.

The GasCo exercise passed 86 existing and six fixture cases in a test overlay. A fresh deployed-provider run would also verify discovery, settings and the live HTTP path.

# Schema and access controls

The model contains 30 relational tables and 16 explicit foreign-key associations. Application checks cover additional references.

|Domain|Tables|Representative storage|
|---|---|---|
|Accounts and wallet|10|accounts, wallets, ledger_entries, ledger_transactions, audit_logs, profiles, limits, attempts and top-ups.|
|Billers|4|billers, biller_services, service_input_fields, biller_callbacks.|
|Checkout and pricing|9|Inquiries, keys, payments, history, retry jobs, resolution sources, rules, commissions and promotions.|
|Messaging|7|Events, consumer receipts, notification attempts and deliveries, reconciliation batches, records and payment events.|

## How the records connect

A wallet shares its account key. A ledger entry points to a wallet and a ledger transaction. Audit rows can reference a ledger group. Payment history belongs to a payment. Because the model does not enforce every cross-module reference, integrity queries check for missing accounts, inquiries and payment links.

## Preserving history while reducing privileges

ProtectAuditLog adds a nullable Role field. Historical rows keep their original information. New actions record the role at the time of the action. EF rejects edits and removals, and a database trigger raised 51025 on direct modification attempts in the isolated test.

Commit 6f528b0 moved provisioning into a separate migration service. The API uses paylink_runtime. Repeated setup and restricted audit access passed locally. Keeping the elevated credential outside the API reduces the impact of a compromised request handler. Database administrators still control the instance.

Companion diagram and key inventory: docs/design/phase2-schema.md. Runtime setup: docs/runtime-sql.md.

# Pattern catalogue  /  money movement

The patterns separate decisions that change for different reasons. Paths below are relative to PayLink/Modules.

|Pattern|Implementation folder|Responsibility|
|---|---|---|
|Chain of Responsibility|Accounts/Wallet and Accounts/Fraud|Order checks before a hold.|
|State|Checkout/Payments|Reject illegal transitions.|
|Strategy|Checkout/Pricing|Choose the fee algorithm.|
|Adapter|Billers/Integration|Translate provider contracts.|
|Observer|Messaging|Deliver events to subscribers.|

## Chain of Responsibility  /  guard a hold

A retry must not count as a new fraud attempt. A competing request must see the latest available funds. The earlier WalletService.cs at eb99b7c kept hold logic in the service. Commit 9793c44 extracted HoldHandlers.cs.

The original AI interaction is unavailable. The repository shows the resulting handler chain. A reviewer should compare the two revisions and verify the exact prompt with M1 before attributing any suggestion.

WalletService composes the chain. WalletLockHandler precedes the balance decision. IdempotencyHandler runs before counting attempts. LedgerHoldHandler posts after validation. Moving a rule across the replay check could penalize an innocent retry. ConditionalHoldTests exercises the race.

## State  /  enforce legal outcomes

At 068875d a tuple switch listed nine transitions. The M2 handoff requested the illegal Unknown to Refunded case and all ordered pairs. The assistant grouped outgoing edges under IPaymentLifecycleState. This adds classes, so a single transition matrix remains the clearest review aid. The 73 tests stayed green after extraction at 62222ab.

# Pattern catalogue  /  integration

The provider boundary, pricing rules and downstream consumers each have a separate reason to change.

## Strategy  /  compute the quote

The original design put fee selection inline. M2 asked for fixed, percentage with a minimum, tiered and promotional fees. The response introduced IFeeCalculationStrategy and FeeStrategyResolver. Separate IPricingStore access keeps SQL dependencies out of fee tests.

A blanket rejection of zero principal blocked an already-settled inquiry. InquiryService now allows a zero quote. Tests cover rounding, tier boundaries and promotion windows. A successful zero quote must not be confused with a positive payment authorization.

## Adapter  /  interpret provider evidence

AquaCo sends SOAP responses. At 7fdfd10 an explicit refusal returned Inconclusive. The minimal implementation at 77cd37a coupled XML interpretation to the decision.

The recorded M3 request asked for step-by-step guidance. Codex divided the work into a refusal test, minimal implementation and parser extraction. At 56321bf the parser was separated from the adapter decision.

AquaCoPaymentResponse.Parse reads the wire format. AquaCoAdapter.MapPaymentResponse maps it to a shared outcome. Missing or conflicting evidence stays inconclusive. Treating malformed data as a refusal could release a valid hold. All 21 cases in the refactor run passed.

## Observer  /  isolate delivery failures

The original outbox port had no registered consumers. The M4 handoff requested an SMS outage test and a later broker step. The proposed in-process dispatcher persisted events and receipts. RabbitMQ now separates notification and reconciliation delivery. Receipts and retry tests matter because a consumer can see the same event after restart.

Detailed notes in docs/patterns cover chain, state, strategy, adapter and observer. The evidence log identifies the source of each recorded interaction.

# Testing and change history

Three documented test-first cycles show failure, implementation and refactoring. The runs below have different scopes.

|Cycle|Red|Green|Refactor|
|---|---|---|---|
|M2 / state|d84d65b. 48 of 73 failed, including Unknown to Refunded.|068875d. Nine allowed edges. All 73 passed.|62222ab. State classes extracted. All 73 passed.|
|M3 / AquaCo|7fdfd10. Four passed, one failed. Refusal classified as uncertain.|77cd37a. Correct refusal and reason. Five passed.|56321bf. Parser extracted and cases expanded. All 21 passed.|
|M4 / amounts|b1767fb. Two passed, one failed. Input 102.500 was accepted.|88ab26e. Validate decimal text before parsing. Three passed.|d2d3130. Extracted TryParseSettlementAmount. Three passed.|

## M1 history and SQL tests

1f68ed8 introduced conditional hold tests and scaffolding. eb99b7c changed the service. 9793c44 extracted handlers. ce8bf6b added settlement tests before capture and release at 5928095. Commit order is visible. The original failing output is unavailable, so this sequence is excluded from the three measured cycles.

The isolated Accounts run passed 25 of 25 tests in 43 seconds with zero skips. Four administrative actions matched distinct audit records for verification, block, unblock and limits. This fixture does not cover administrative actions owned by the other modules.

## Domain coverage

|CI run|Domain lines|Result|
|---|---|---|
|#47 / f23b72a|1,708 covered of 2,125 executable|80.38% against a threshold above 70%.|
|#57 / 07dd67a|Successful workflow observed|Exact percentage requires the run artifact.|

Reproduce the gate with python3 scripts/domain-coverage.py artifacts/tests after collecting the CI coverage files. Do not sum test totals from overlapping runs.

# Eight hard cases

Evidence strength varies by scenario. A passing unit or contract test establishes only the behavior exercised in that fixture.

|Case / owner|Expected behavior|Evidence and remaining check|
|---|---|---|
|HC1 / M2|Replay one key without a second payment or debit.|Same reference and balance after HTTP replay. Confirm provider dispatch count with the matching trace.|
|HC2 / M2|At 10 seconds of a 12-second response, retain the hold and show processing.|Checkout tests use fakes. Capture the timer, bounded queries and processing notification together.|
|HC3 / M2|AquaCo refusal leads to Failed then Refunded and a full release.|Local run showed Refunded, full release and explanatory SMS and push. Check the intermediate Failed state in history.|
|HC4 / M1|Competing payments cannot overspend.|Integrated SQL and HTTP check passed. One 200, one 402 and one ElectroCo dispatch.|
|HC5 / M4|SMS exhausts four attempts while payment stays Completed.|Delivery tests cover retry policy. Retain broker evidence for four attempts and Undelivered.|
|HC6 / M3|Two success callbacks produce one capture and commission.|Duplicate acknowledgement tested with an inbox fixture. Verify SQL effects under concurrent delivery and restart.|
|HC7 / M4|Contradictory settlement produces a support discrepancy.|Parser validation tested. Collect the authenticated alert and unchanged ledger for the conflict.|
|HC8 / M3|Introduce GasCo without unrelated changes.|Prepared overlay passed 92 Billers cases. Retain the two-file diff and deployed contract evidence.|

## HC4  /  money trail in EGP

|Step|Available|Held|Evidence|
|---|---|---|---|
|Top-up|500|0|Two separate requests of 400 each.|
|Hold|100|400|350 principal plus a test fee of 50.|
|Capture|100|0|One completion. Other request rejected for insufficient funds.|

Repeat with python scripts/check-hc4.py on the integrated checkout. The test fee differs from the normal electricity fee.

# Non-functional verification

Local Compose run on 6189274, 18 December 2026. The throughput window counts unique ElectroCo completions received by the driver.

|Requirement|Observation|Decision or next measurement|
|---|---|---|
|01 / Correctness|Concurrent payment ended at EGP 100 with zero held. Replaying a normal payment left EGP 647.50.|No double debit in these runs. Check duplicate callback settlement separately.|
|02 / Throughput|994 of 7,200 scheduled attempts completed in 60 seconds. Mean 16.567/s, minimum 0/s.|Missed the 100/s target. 6,122 driver delays and 84 late completions explain the exclusions.|
|03 / Resilience|ElectroCo and AquaCo completed 2/2 before and 2/2 during a TopUpNet outage.|Passed this local scenario. Closing balance EGP 590, zero held.|
|04 / Change scope|GasCo overlay passed 92 cases. ElectroCo production change affected one adapter.|Keep preparation and deployment changes separate from the measured adapter diff.|
|05 / Auditability|Three of three ledger groups had a financial audit. No unbalanced groups or negative steps found.|Sample contained zero admin actions. Separate M1 fixture covered four of four. Validate remaining modules.|
|06 / Testability|Earlier domain coverage exceeded 70%. CI on main passed.|Archive coverage numerator, denominator and percentage for the reviewed revision.|

## Upgrade rehearsal

An isolated database received a successful payment on 3811364. After upgrading the same data to 6f528b0, login worked and historical rows were preserved. The original request replayed without moving funds. A new audited EGP 10 top-up raised the balance from EGP 647.50 to EGP 657.50.

Repeat using scripts/check-paylink-upgrade.py with both commits available locally. This exercise used disposable data. A production restore or rollback was outside its scope.

# ElectroCo v2 change record

The production comparison isolates the adapter change from the mock, contract harness and subsequent deployment configuration.

|Operation|Previous contract|Version 2|
|---|---|---|
|Inquiry|GET with a meter and decimal EGP.|Signed POST with meterId and integer duePiasters.|
|Payment|reference, meter, amount|paymentRef, meterId, amountPiasters|
|Status|GET by reference|Signed POST to /v2/status|
|Response|reference, status, confirmation, reason|paymentRef, result, receiptId, error|

## Measured production change

bec0340 to e5e2a47 changed one file with 72 insertions and six deletions. The exact path is PayLink/Modules/Billers/Integration/ElectroCo/ElectroCoAdapter.cs. No other module changed in this comparison. Run git diff --stat bec0340 e5e2a47 to reproduce it.

The adapter converts only the bill principal to piasters. For the measured EGP 350 bill the wire amount is 35,000. The EGP 2.50 fee stays in PayLink. HMAC-SHA256 covers the method, path and exact serialized body. A reference check ties the response to the request.

## Preparation and integration work

|Revision|Files outside the measured comparison|
|---|---|
|435a11c to bec0340|mocks/electroco/Program.cs, mocks/electroco/README.md, scripts/check-electroco.sh, tests/PayLink.BillerSmoke/ElectroContract.cs and tests/PayLink.BillerSmoke/Program.cs|
|3811364|compose.yaml supplies the API and mock with a shared signing credential.|

The biller catalogue was readable while an actual inquiry returned 503. After sharing the secret, a quote, payment and replay succeeded. The health probe alone could not detect the configuration gap.

# Pipeline and local delivery

A successful build establishes that the configured checks passed. Deployment requires its own job evidence.

|Stage|Workflow behavior and proof|
|---|---|
|Source|On pushes and pull requests, validate documentation, restore dependencies and verify formatting and analyzers.|
|Test|Build and run tests with SQL Server. Collect coverage, reject empty reports and enforce the domain threshold. Retain the artifact.|
|Containers|Validate Compose configuration, build images, wait for health and run the integration service.|
|Deployment|On a main push with PAYLINK_DEPLOY_ENABLED set to true, use the self-hosted Linux runner labelled paylink-deploy. Inspect deploy-local for the revision and smoke result.|

## Clean checkout on a team machine

Use Docker Compose v2, Bash, curl and Python 3. From the repository root run the two commands below. The API binds to loopback on port 8080 by default. For the asynchronous demonstration enable PAYLINK_MESSAGING=true before startup.

1.   docker compose up -d --build --wait --wait-timeout 240
2.   bash scripts/smoke.sh

Inspect /health and /ready. In Development open /swagger/v1/swagger.json, count method and path pairs and retain the generated contract. Use only synthetic customers for a recording.

## Rollback procedure

Record the previous 40-character Git SHA and retain its API image. Confirm schema compatibility and a restorable backup. On the deployment machine run bash scripts/deploy.sh OLD_SHA --rollback with the real SHA. Verify readiness and a known wallet balance. The script replaces the API image only. An incompatible schema requires a separate recovery plan.

Run #57 on main was green. The supplied summary does not show whether deploy-local ran. Preserve the job log, deployed SHA and health response for the video.

# Deployment comparison

The comparison assumes a short course demonstration with SQL Server, RabbitMQ and three simulated billers. Costs are qualitative.

|Option|Cost drivers|Scaling|Risks and controls|
|---|---|---|---|
|Team laptop with Compose|Existing hardware, disk, power and team time. No separate hosting invoice.|One host limits CPU, memory and storage. Cache images before the demo.|Sleep, port collisions or a stopped runner interrupt delivery. Keep an isolated runner and rehearse startup.|
|Cloud virtual machine|Compute uptime, disks, snapshots, traffic and possible SQL licensing.|Resize the VM first. Additional hosts require load balancing and shared data services.|The team owns patching, firewall rules and restores. Restrict ingress and test backups.|
|Managed containers|Per-instance compute, minimum replicas, logs, managed data stores and network costs.|Scale API and worker replicas separately. Cap concurrent SQL connections and broker consumers.|Cold starts and transient storage can interrupt work. Externalize SQL, secrets, broker state and shared keys.|

## Recommendation for the course

Use Compose on the team machine for the recording. It reproduces the mock protocols and permits a direct view of migration, health and rollback. Allocate memory for SQL Server and avoid running the throughput benchmark during recording.

## When the choice would change

A VM is a reasonable next step for a shared demonstration outside the lab if the team can maintain the host. Managed containers become attractive when API traffic and notification backlog require different scaling policies. Keep state outside replicas and verify idempotency before scaling workers.

Compare the alternatives using the same workload, retention period and recovery objective. No provider price or measured production capacity is implied.

# AI review and engineering lessons

The seven M2-M4 log entries cover two tools. Five entries describe a correction or rejection. Each interaction counts once.

|Source|Suggestion or gap|Review decision|
|---|---|---|
|M2 / Gemini|Pricing depended on SQL and refused zero debt.|Extract a pricing store and allow an already-settled quote.|
|M2 / Gemini|Lock query included history. A Refunded event could be ignored.|Lock the row first, load history separately and publish Failed with a reason for notification.|
|M3 / Codex|Split AquaCo refusal into a test, mapping and parser extraction.|Accepted. Separate XML parsing from financial classification.|
|M3 / Codex|The first HTTP host missed callback routing.|Map controllers and verify duplicates through the actual HTTP endpoint.|
|M3 / Codex|Use focused tests between full runs.|Applied. Re-run the full suite at the review boundary.|
|M4 / Codex|Reconciliation registered before its payments dependency existed.|Correct registration to handle missing dependencies explicitly.|
|M4 / Codex|Settlement checks covered only reference, amount and status.|Reject incomplete validation. Wrong date and provider reached resolution in two failing tests.|

## What changed in verification

The most useful feedback came from counterexamples. A valid-looking settlement row can identify the wrong provider. A green health check can conceal a missing signature. Test the decision that moves money and observe its downstream effect.

M1 used ChatGPT for configuration, audit controls, verification scripts and this report. The 503 investigation and runtime privilege checks are documented separately. They are excluded from the seven-entry count. The original M1 chain refactoring prompt still needs author confirmation.

Sources include docs/prompt-log.md and the individual files under docs/evidence. The seven entries are a consolidated subset, not seven additional interactions beyond those files.

# Requirements and evidence index

The 28 requirements comprise 19 Must, seven Should and two Could items. This map identifies where to inspect behavior.

|FR IDs|Scope|Review source|
|---|---|---|
|1, 3-5, 18, 25|Must. Registration, wallet history, funding, ledger, limits and audit.|M1 Accounts tests and wallet verification.|
|6-7, 14-15|Must. Catalogue, service inputs, callback and adapter mapping.|M3 provider contracts, HC6 and HC8.|
|8-13, 16, 20|Must. Inquiry, payment, replay, transitions, holds, timeout, fees and lookup.|M2 Checkout tests plus M1 settlement and M3 provider evidence.|
|22|Must. Outcome notification.|Four local deliveries in the demo. See docs/final/demo-evidence.md.|
|2, 19, 21|Should. Verification, velocity and support blocking.|M1 AdminSupportTests and FraudTests.|
|17, 23, 24, 26|Should. Commission, retries, configuration and reconciliation.|M2 pricing, M1 limits and M4 delivery and settlement tests.|
|27-28|Could. Customer refund workflow and analytics.|Deferred from this evidence scope. Automatic release after refusal is separate.|

## Review package

Open docs/final/traceability.md for the item-level matrix and docs/requirements-traceability.md for original scenarios. The schema diagram accompanies the source report. A review request was visible on PR #9. An approval was not visible in the supplied record.

PR #9 and 28 commits

Coverage source / run #47

Merged source / 07dd67a

# Relational model  /  key paths

Arrows point from a dependent table to the referenced table. The diagram covers all 16 foreign keys in the EF model.

## Accounts, wallet and audit

## Catalogue, payment and delivery history

Tables without mapped foreign keys appear in the complete schema inventory in docs/design/phase2-schema.md. Business references such as payment IDs also require integrity checks.

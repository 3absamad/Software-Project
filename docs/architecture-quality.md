# PayLink Architecture Quality Analysis

- **Owner:** M2 (Checkout & Architecture Style)
- **Date:** 2026-12-17
- **Related ADR:** `docs/adr/001-style.md`, `docs/adr/002-events.md`

## 1. Performance

PayLink's NFR-02 target requires sustaining 100 payments per second for 60 seconds without double charges or negative balances. In the modular monolith, the primary bottleneck risk is holding SQL Server row locks on `wallets` and `payments` across external biller HTTP latency (up to 4 s for AquaCo SOAP and 10 s timeout for stalled billers).

`PaymentOrchestrator` eliminates lock contention across network I/O by splitting checkout into three short database transactions:
1. **Tx 1 (`Initiated -> FundsHeld` or `Rejected`)**: Claims `(AccountId, IdempotencyKey)`, consumes `BillInquiry`, calls `IWallet.TryHoldAsync`, and commits the hold immediately.
2. **Tx 2 (`FundsHeld -> SentToBiller`)**: Records dispatch intent and `DispatchedAt` before any network call.
3. **External HTTP (`IBillers.SendAsync`)**: Runs with zero active SQL transaction or wallet lock, under M3's 10 s timeout budget.
4. **Tx 3 (Resolution)**: Commits `Completed` (with `CaptureAsync` and `AgentCommission`), `Failed -> Refunded` (with `ReleaseAsync`), `Accepted`, or `Unknown`, and stages one `PaymentEvent` via `IEventOutbox.Enqueue` without waiting for SMS/push transports.

**Measured and pending evidence:** M4's outbox/notification isolation keeps SMS outage overhead completely off the payment request thread. M3 has created the `benchmarks/payments.py` load driver; full integrated 100 payments/s sustained load testing against SQL Server and all three mock containers remains pending until M1 and M3 merge into `main`.

## 2. Availability and Failure Recovery

External biller outages, slow responses, or SMS provider downtime must not break healthy billers or lose customer funds (NFR-03):
- **Provider isolation:** Each biller adapter in M3 uses isolated HTTP clients and configuration, while `PaymentOrchestrator` treats `TimeoutException`, `HttpRequestException`, and non-caller `OperationCanceledException` as `BillerOutcome.Inconclusive`, transitioning only that payment to `Unknown` while leaving healthy providers unaffected.
- **Crash and ambiguous-send recovery:** Because `FundsHeld` and `SentToBiller` commit before `IBillers.SendAsync`, a process crash never leaves an untracked hold. `Unknown` payments keep funds held and are queried (never re-paid) by `PaymentRetryWorker` at `+1`, `+5`, and `+15` minutes from `Unknown` entry before stopping in `Exhausted` to await nightly reconciliation. Missing async TopUpNet callbacks expire via `CallbackDeadlineAt` into `Unknown`.
- **Race serialization:** Concurrent callback, retry, and settlement resolutions serialize via `Payment.Version` (`ROWVERSION`), SQL `UPDLOCK/HOLDLOCK`, terminal-state short-circuiting, and unique `(PaymentId, SourceId)` rows in `payment_resolution_sources`.
- **Notification decoupling:** SMS/email/push retries (up to 3 retries in M4) execute after commit through the transactional outbox and RabbitMQ queues.

## 3. Modifiability

The brief requires absorbing ElectroCo's API v2 change (renamed fields, EGP-to-piaster conversion, and HMAC request signing) and adding new billers without modifying core payment, fee, or wallet logic (NFR-04):
- **Biller isolation (verified by M3 diff):** In M3's measured v2 change (`bec0340` to `e5e2a47`), only `PayLink/Modules/Billers/Integration/ElectroCo/ElectroCoAdapter.cs` (+72/-6 lines) changed in production source; `Checkout`, `Accounts`, and `Messaging` remained completely untouched (`git diff --exit-code` verified zero leaks outside the ElectroCo folder).
- **Pricing and state extensibility:** New fee structures implement `IFeeCalculationStrategy` and register in `CheckoutRegistration` without altering `PricingService` or `PaymentOrchestrator`. Runtime tariff and promotion changes (`FR-24`) update `fee_rules` and `promotions` via audited `PricingAdminController` endpoints without redeploying containers.
- **Boundary trade-off:** Sharing `PayLinkDbContext` inside one modular monolith requires strict adherence to `PayLink/Contracts/Ports.cs` (zero cross-module SQL queries) so modules remain independently testable and extractable later.

# ADR 001: Modular monolith before service extraction

- **Status:** Accepted
- **Date:** 2026-12-17
- **Owners:** M2 (architecture style), reviewed by M3 (pending PR review)

## Context

PayLink must keep customer wallet balances, payment state transitions, biller integrations, notifications, and nightly reconciliation strictly consistent while supporting four parallel student contributors and evolving Notifications and Reconciliation toward asynchronous event delivery in Phase 2. The system starts under tight delivery deadlines, requires at least 20 REST endpoints over a relational database, and demands atomic money reservations (`IWallet`) and outbox staging (`IEventOutbox`) within short database transactions.

## Options considered

| Option | Benefits | Costs and risks |
|---|---|---|
| Layered / Hexagonal Modular Monolith | Single deployable process and shared `PayLinkDbContext` transaction boundary for holds, captures, releases, payment state, audit, and outbox staging; simple local Docker Compose startup; strict compile-time contracts in `PayLink/Contracts/Ports.cs` | Modules share a process and runtime memory; disciplined package boundaries (`Registration.cs`, no cross-module SQL) are required to prevent accidental coupling |
| Independently deployed microservices from day one | Independent scaling and deployment per domain | Requires distributed sagas/2PC across wallet holds, payments, and outbox; adds network hops inside hot payment paths, extra Dockerfiles, service discovery, and higher operational complexity for a 4-person student team |
| Unstructured N-tier monolith (shared services without module boundaries) | Fast initial prototyping | Controllers and services reach directly into wallet, catalog, and messaging tables, making ElectroCo v2 isolation and broker extraction difficult |

## Decision

Adopt a **layered/hexagonal modular monolith** as the core Phase 2 baseline (`PayLink/Modules/Accounts`, `Checkout`, `Billers`, `Messaging`), communicating exclusively through the C# interfaces in `PayLink/Contracts/Ports.cs` (`IWallet`, `IAudit`, `IPricing`, `IPayments`, `IBillers`, `IEventOutbox`) and each module's own `Registration.cs` and `IEntityTypeConfiguration<T>` mappings. Keep external biller adapters (`IBillers`) behind ports so HTTP I/O never holds SQL locks, and evolve Notifications and Reconciliation to consume committed `PaymentEvent` records asynchronously via an outbox and RabbitMQ (`docs/adr/002-events.md`).

## Consequences

- `PaymentOrchestrator` can commit `Payment`, `PaymentHistoryEntry`, `IWallet.TryHoldAsync`/`CaptureAsync`/`ReleaseAsync`, `IAudit`, and `IEventOutbox.Enqueue` in one atomic SQL Server transaction without distributed 2PC.
- Swapping or upgrading an external biller (such as ElectroCo v2) stays confined to `PayLink/Modules/Billers/Integration/`.
- Future extraction of `Checkout` or `Messaging` into standalone services remains straightforward because cross-module SQL joins are forbidden and asynchronous consumers already communicate through `PaymentEvent`.

## Implementation paths

- Shared module contracts: `PayLink/Contracts/Ports.cs`
- Checkout module wiring: `PayLink/Modules/Checkout/Registration.cs`
- Payment orchestrator and state machine: `PayLink/Modules/Checkout/Payments/`
- Pricing strategies: `PayLink/Modules/Checkout/Pricing/`
- Quality evaluation: `docs/architecture-quality.md`

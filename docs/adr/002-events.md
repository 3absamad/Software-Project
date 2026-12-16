# ADR 002: Transactional outbox and consumer delivery

- **Status:** Accepted for the first integrated version; broker evolution remains pending.
- **Date:** 2026-12-16
- **Owners:** M4 (events and consumers), M1 (database migrations)

## Context

Payment updates need to trigger notifications and reconciliation. A payment must not depend on an SMS provider or a consumer being available. Publishing only in memory can lose an event if the process stops after the payment commits. Publishing to a broker before the database commits can expose an event for a transaction that later rolls back.

## Options considered

| Option | Benefits | Costs and risks |
|---|---|---|
| Direct in-process callbacks | Simple and fast | A crash can lose work; payment code becomes coupled to each consumer |
| Publish directly to a broker during the payment transaction | Consumers are separate processes | The SQL transaction and broker publish cannot commit atomically; either side can get ahead |
| Store an outbox row in the payment transaction, then dispatch after commit | Payment and event intent commit together; consumers can retry and deduplicate | Adds database tables, a polling worker, and at-least-once delivery handling |

## Decision

Implement `IEventOutbox.Enqueue` as an insert into the caller's `PayLinkDbContext`; it does not save or commit independently. A background worker polls committed rows, claims each row with a short lease, invokes consumers, and records a receipt per consumer and event. Repeated delivery is expected, so consumers must be idempotent. After a tested in-process baseline is reviewed and committed, move Notifications and Reconciliation to a broker in a separate change.

## Consequences

- Payment remains independent of notification delivery.
- Pending work survives API restarts once the outbox schema is migrated.
- Consumers may receive the same event more than once; receipts and event-specific idempotency keys prevent duplicate logical effects.
- The worker is configuration-gated until the migration exists. The broker version, broker health checks, restart/redelivery behavior, and production transport adapters are not implemented yet.

## Implementation and evidence

- Outbox contract and worker: `PayLink/Modules/Messaging/Outbox/OutboxProcessing.cs`.
- Notification consumer: `PayLink/Modules/Messaging/Notifications/PaymentNotificationHandler.cs`.
- Reconciliation consumer: `PayLink/Modules/Messaging/Reconciliation/ReconciliationService.cs`.
- Unit test verifies `Enqueue` only stages the row in the caller's change tracker: `tests/PayLink.Tests/Messaging/EventOutboxTests.cs`.
- API build and all 12 unit tests passed locally on 2026-12-16. Database integration is pending the M1 migration; no broker test or deployment run is claimed.

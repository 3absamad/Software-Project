# ADR 002: Transactional outbox and consumer delivery

- **Status:** Accepted for the first integrated version; broker implementation added, runtime validation pending.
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

Implement `IEventOutbox.Enqueue` as an insert into the caller's `PayLinkDbContext`; it does not save or commit independently. A background worker polls committed rows, claims each row with a short lease, invokes consumers, and records a receipt per consumer and event. Repeated delivery is expected, so consumers must be idempotent. Commit aef2b76 stores the in-process baseline. Compose now uses RabbitMQ.Client and a durable fanout exchange with separate quorum queues for notifications and reconciliation.

## Consequences

- Payment remains independent of notification delivery.
- Pending work survives API restarts once the outbox schema is migrated.
- Consumers may receive the same event more than once; receipts and event-specific idempotency keys prevent duplicate logical effects.
- Compose enables workers after the migration service succeeds. The publisher waits for confirmation before marking an event processed. An outage leaves it pending. Consumers acknowledge after persistence. Invalid payloads go to a dead-letter queue. Quorum queues limit repeated deliveries to ten. A crash after a real provider accepts a message and before SQL records it still requires provider idempotency.

## Implementation and evidence

- Outbox contract and worker: `PayLink/Modules/Messaging/Outbox/OutboxProcessing.cs`.
- Notification consumer: `PayLink/Modules/Messaging/Notifications/PaymentNotificationHandler.cs`.
- Reconciliation consumer: `PayLink/Modules/Messaging/Reconciliation/ReconciliationService.cs`.
- Unit test verifies `Enqueue` only stages the row in the caller's change tracker: `tests/PayLink.Tests/Messaging/EventOutboxTests.cs`.
- See docs/evidence/M4.md for measurements. BrokerIntegrationTests uses a disposable CI database and simulated SMS. The isolated test republishes a duplicate with consumers stopped and checks receipt and delivery counts after restarting them. Capture the CI result separately from deployment evidence.

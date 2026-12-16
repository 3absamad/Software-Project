# Observer pattern: payment event consumers

## Problem

A completed, failed, or unknown payment needs follow-up work. Calling notification and reconciliation code directly from payment processing would tie M2 to M4 and could make an SMS outage affect the payment response.

## Before

`IEventOutbox` was only a shared interface and `MessagingRegistration` had no consumers. There was no persisted delivery boundary to review.

## AI prompt and result

The M4 handoff asks the coding assistant to implement M4 only, start with the SMS-outage test, and move from in-process events to a broker in a separate change. The implementation adds an outbox consumer interface, notification and reconciliation consumers, per-consumer receipts, and a database-backed in-process dispatcher.

## Technical review pending author confirmation

The design is useful for separating payment outcomes from follow-up work, but it is not ready to claim end-to-end delivery. The migrations have not been generated, the worker stays disabled until configured, the recipient resolver currently uses a simulated account identifier, and the transports log simulated deliveries. The broker change must be separate and tested for redelivery before the final report claims event-driven deployment.

## Final code and tests

- Outbox and dispatcher: `PayLink/Modules/Messaging/Outbox/OutboxProcessing.cs`.
- Notification and reconciliation consumers: `PayLink/Modules/Messaging/Notifications/` and `PayLink/Modules/Messaging/Reconciliation/`.
- Evidence: `tests/PayLink.Tests/Messaging/NotificationDeliveryTests.cs`, `EventOutboxTests.cs`, and `ReconciliationTests.cs`.
- Compare aef2b76 with RabbitDelivery.cs. The original dispatcher enumerated consumers inline. The new implementation shares EventDispatch between in-process and broker modes. See docs/evidence/M4.md for results. No separate historical refactoring prompt is claimed.

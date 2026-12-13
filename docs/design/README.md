# PayLink design pack

The six editable sources below describe the corrected design. Select a preview and zoom in for the class model or ER diagram. The [requirements](../requirements.md) govern the expected behavior. [Design review](diagram-review.md) documents the differences from the previous drafts.

| Diagram | Editable PlantUML | Vector preview | What to check |
|---|---|---|---|
| Use cases | [Source](use-case.puml) | [SVG](preview/use-case.svg) | Four human roles, two external actors and separate support decisions |
| Domain classes | [Source](domain-class.puml) | [SVG](preview/domain-class.svg) | Unified accounts, optional profiles and holds, immutable postings, callback and history |
| Pay a bill | [Source](sequence-pay-bill.puml) | [SVG](preview/sequence-pay-bill.svg) | Quote, duplicate and rejection exits, funds reservation, dispatch, uncertainty and delivery |
| Release a failed payment | [Source](sequence-refund-failed-payment.puml) | [SVG](preview/sequence-refund-failed-payment.svg) | Atomic release, duplicate protection, refusal reason and post-commit delivery |
| Payment states | [Source](payment-state.puml) | [SVG](preview/payment-state.svg) | Eight states, nine legal transitions and three terminal states |
| Relational model | [Source](er-diagram.puml) | [SVG](preview/er-diagram.svg) | 23 designed tables, SQL Server data types, provider callbacks, histories and audit links |

## Architecture

PayLink starts as a modular monolith. Controllers authenticate callers and translate requests. Application services coordinate the use cases through [shared interfaces](../../PayLink/Contracts/Ports.cs). Domain logic controls state changes, limits, fees and ledger invariants. EF Core and biller adapters handle persistence and external protocols. Split the initial in-process event delivery into broker-backed Notifications and Reconciliation in Phase 2. Capture the working baseline before that change.

## Data ownership and constraints

| Area | Designed tables |
|---|---|
| Identity and wallet | accounts, customer_profiles, agent_profiles, wallets, holds, ledger_transactions, ledger_entries, audit_logs |
| Catalogue and integration | billers, biller_services, service_input_fields, biller_callbacks |
| Checkout and pricing | bill_inquiries, payments, payment_history, idempotency_records, fee_rules, promotions, agent_commissions |
| Delivery and settlement | notifications, notification_attempts, reconciliation_batches, reconciliation_records |

These 23 tables are a design baseline. Migrations, durable scheduling, attempt counters, configuration storage, an outbox and consumer deduplication are implementation work. A diagram cannot prove that a database constraint or transaction has run.

- Keep ledger postings append-only, with at least two entries per transaction and equal sums of positive debit and credit amounts. Available and held balances are separate account heads. Any cached value must be rebuilt from the ledger and updated in the same transaction.
- A rejected payment has no hold. A funded payment has exactly one. Capture and release are mutually exclusive. During Unknown, keep the active reservation. A verified failure must release the reservation once.
- For SQL Server use a unique index on payer and idempotency key, a filtered unique index on the nullable payment_id in idempotency records, and uniqueness on provider and callback reference. Record duplicate deliveries in the audit trail. A transition requires concurrency protection even for two different callbacks.
- Each history row has a unique payment and sequence pair. Keep both Failed and Refunded in history even when committed together. A completed payment never changes state when support reviews an optional separate dispute.
- Store timestamps in UTC using datetimeoffset. Evaluate business days in Africa/Cairo. Store exact EGP amounts at decimal(18,2), with higher precision for rate fields. Validate serialized JSON text in nvarchar(max) as appropriate. Map conceptual UUIDs to uniqueidentifier.
- Use channels independently for one logical outcome. Count a first send plus up to three retries. Accept a complete settlement file as evidence for Unknown only when it is authoritative for that biller and period.

## Reproduce the previews

With a local PlantUML JAR and Graphviz installed, set PLANTUML_JAR to that JAR and run from the repository root.

```bash
java -Djava.awt.headless=true -jar "$PLANTUML_JAR" -checkonly docs/design/*.puml
java -Djava.awt.headless=true -DPLANTUML_LIMIT_SIZE=10000 -jar "$PLANTUML_JAR" -tsvg -o "$PWD/docs/design/preview" docs/design/*.puml
```

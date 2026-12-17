# ADR 003 — Shared SQL database with module-owned mappings

Status: implemented for M1; integrated validation pending.

## Context and decision

Use SQL Server 2022 and EF Core 8 with one scoped PayLinkDbContext, assembly-discovered entity mappings and module ownership. M2 owns payment transaction boundaries; M1 wallet hold/capture/release require an existing transaction and stage changes in that context. Top-up owns its own transaction. SQL Server UPDLOCK/HOLDLOCK serializes wallet checks and postings. Ledger entries are the balance source; unique payment/operation keys and top-up request IDs support replay safety. Audit linkage is staged with financial changes. Money uses decimal(18,2); IDs are GUIDs; time is UTC with Cairo calendar-day limits.

## Alternatives and consequences

Separate module databases offer independent scaling and isolation but cannot provide the same local atomic payment/ledger transaction without distributed coordination or compensating workflows. A shared database simplifies correctness and migrations but couples schema releases and requires consistent lock ordering. Future extraction requires explicit ownership, durable events/outbox, idempotent consumers and reconciliation; do not claim distributed atomicity.

## Schema mapping

InitialCreate creates ten application tables: accounts, customer_profiles, agent_profiles, wallets, ledger_transactions, ledger_entries, audit_logs, fraud_limits, fraud_attempts, wallet_top_ups. The first seven match named Phase 1 ERD entities. The latter three are implementation additions. The ERD's separate holds and agent_commissions tables are not in this baseline; hold and commission are represented by ledger operations/postings. Other payment, biller and messaging entities await team mappings. WalletIntegrity adds principal tracking, foreign keys and indexes. Final integrated ERD reconciliation is pending.

Migrations: `20261215124655_InitialCreate`, `20261215133617_WalletIntegrity` under `PayLink/Data/Migrations/`. Local application and repeat migration were reported successful. M1 alone generates final incremental migrations after entity mappings merge; M4 coordinates startup/deployment. Never reset a teammate database.

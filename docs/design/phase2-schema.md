# Phase 2 | SQL Server schema

EF snapshot with ProtectAuditLog applied. Property names and CLR types are shown. Arrows represent mapped foreign keys only. Verify nullability, indexes and SQL defaults in the migrations.

~~~mermaid
flowchart LR
  accounts["accounts"]
  agent_profiles["agent_profiles"]
  audit_logs["audit_logs"]
  customer_profiles["customer_profiles"]
  fraud_attempts["fraud_attempts"]
  fraud_limits["fraud_limits"]
  ledger_entries["ledger_entries"]
  ledger_transactions["ledger_transactions"]
  wallet_top_ups["wallet_top_ups"]
  wallets["wallets"]
  billers["billers"]
  biller_services["biller_services"]
  service_input_fields["service_input_fields"]
  biller_callbacks["biller_callbacks"]
  bill_inquiries["bill_inquiries"]
  idempotency_records["idempotency_records"]
  payments["payments"]
  payment_history["payment_history"]
  payment_resolution_sources["payment_resolution_sources"]
  payment_retry_jobs["payment_retry_jobs"]
  agent_commissions["agent_commissions"]
  fee_rules["fee_rules"]
  promotions["promotions"]
  notification_attempts["notification_attempts"]
  notification_deliveries["notification_deliveries"]
  outbox_consumer_receipts["outbox_consumer_receipts"]
  event_outbox["event_outbox"]
  reconciliation_batches["reconciliation_batches"]
  reconciliation_records["reconciliation_records"]
  reconciliation_payment_events["reconciliation_payment_events"]
  agent_profiles -->|AccountId| accounts
  audit_logs -->|LedgerId| ledger_transactions
  customer_profiles -->|AccountId| accounts
  fraud_attempts -->|AccountId| accounts
  ledger_entries -->|AccountId| wallets
  ledger_entries -->|TransactionId| ledger_transactions
  wallet_top_ups -->|AccountId| wallets
  wallet_top_ups -->|ActorId| accounts
  wallet_top_ups -->|LedgerId| ledger_transactions
  wallets -->|Id| accounts
  biller_services -->|BillerId| billers
  service_input_fields -->|ServiceId| biller_services
  biller_callbacks -->|BillerId| billers
  payment_history -->|PaymentId| payments
  notification_attempts -->|DeliveryId| notification_deliveries
  reconciliation_records -->|BatchId| reconciliation_batches
~~~

## accounts

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| BlockedUntil | DateTimeOffset? |  |
| CreatedAt | DateTimeOffset |  |
| IsBlocked | bool |  |
| PasswordHash | string |  |
| Phone | string |  |
| Role | string |  |
| VelocityResetAt | DateTimeOffset? |  |

## agent_profiles

Primary key AccountId

| Property | CLR type | Key |
|---|---|---|
| AccountId | Guid | PK, FK to accounts |
| IsAuthorized | bool |  |

## audit_logs

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| Action | string |  |
| Actor | string |  |
| At | DateTimeOffset |  |
| LedgerId | Guid? | FK to ledger_transactions |
| Reason | string |  |
| Reference | string |  |
| Role | string |  |

## customer_profiles

Primary key AccountId

| Property | CLR type | Key |
|---|---|---|
| AccountId | Guid | PK, FK to accounts |
| IsVerified | bool |  |

## fraud_attempts

Primary key PaymentId

| Property | CLR type | Key |
|---|---|---|
| PaymentId | Guid | PK |
| AccountId | Guid | FK to accounts |
| At | DateTimeOffset |  |
| RejectionReason | string |  |

## fraud_limits

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | int | PK |
| Id | int | PK |
| BasicDaily | decimal |  |
| BlockMinutes | int |  |
| MaxAttempts | int |  |
| Maximum | decimal |  |
| Minimum | decimal |  |
| VerifiedDaily | decimal |  |
| WindowSeconds | int |  |

## ledger_entries

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AccountId | Guid? | FK to wallets |
| Amount | decimal |  |
| Bucket | string |  |
| TransactionId | Guid | FK to ledger_transactions |

## ledger_transactions

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| At | DateTimeOffset |  |
| Operation | string |  |
| PaymentId | Guid? |  |
| Principal | decimal? |  |

## wallet_top_ups

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AccountId | Guid | FK to wallets |
| ActorId | Guid | FK to accounts |
| Amount | decimal |  |
| At | DateTimeOffset |  |
| LedgerId | Guid | FK to ledger_transactions |
| Source | string |  |

## wallets

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK, FK to accounts |

## billers

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| Code | string |  |
| CreatedAt | DateTimeOffset |  |
| Name | string |  |
| Protocol | string |  |
| Status | string |  |
| TimeoutSeconds | int |  |

## biller_services

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| BillerId | Guid | FK to billers |
| Code | string |  |
| CreatedAt | DateTimeOffset |  |
| MaxAmount | decimal |  |
| MinAmount | decimal |  |
| Name | string |  |
| Status | string |  |

## service_input_fields

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| FieldLabel | string |  |
| FieldName | string |  |
| FieldType | string |  |
| IsRequired | bool |  |
| ServiceId | Guid | FK to biller_services |
| ValidationRegex | string |  |

## biller_callbacks

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| BillerId | Guid | FK to billers |
| CallbackReference | string |  |
| PayloadSnapshot | string |  |
| PaymentId | Guid? |  |
| ReceivedAt | DateTimeOffset |  |
| Status | string |  |

## bill_inquiries

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AgentAccountId | Guid? |  |
| Amount | decimal |  |
| BillerCode | string |  |
| Commission | decimal |  |
| ConsumedByPaymentId | Guid? |  |
| CreatedAt | DateTimeOffset |  |
| CustomerAccountId | Guid |  |
| ExpiresAt | DateTimeOffset |  |
| Fee | decimal |  |
| ServiceCode | string |  |
| Subscriber | string |  |

## idempotency_records

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AccountId | Guid |  |
| CreatedAt | DateTimeOffset |  |
| ExpiresAt | DateTimeOffset |  |
| IdempotencyKey | string |  |
| PaymentId | Guid? |  |
| RequestHash | string |  |
| ResponseBody | string |  |
| ResponseStatusCode | int? |  |
| Status | string |  |

## payments

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AgentAccountId | Guid? |  |
| AgentCommission | decimal |  |
| BillAmount | decimal |  |
| BillerCode | string |  |
| BillerReference | string |  |
| CallbackDeadlineAt | DateTimeOffset? |  |
| CompletedAt | DateTimeOffset? |  |
| CreatedAt | DateTimeOffset |  |
| CustomerAccountId | Guid |  |
| DispatchedAt | DateTimeOffset? |  |
| FailureReason | string |  |
| InquiryId | Guid |  |
| Reference | string |  |
| RetryCount | int |  |
| ServiceCode | string |  |
| ServiceFee | decimal |  |
| State | string |  |
| Subscriber | string |  |
| TotalAmount | decimal |  |
| UpdatedAt | DateTimeOffset |  |
| Version | byte[] |  |

## payment_history

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| Actor | string |  |
| OccurredAt | DateTimeOffset |  |
| PaymentId | Guid | FK to payments |
| Reason | string |  |
| SequenceNo | int |  |
| State | string |  |

## payment_resolution_sources

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| PaymentId | Guid |  |
| RecordedAt | DateTimeOffset |  |
| SourceId | string |  |

## payment_retry_jobs

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AttemptCount | int |  |
| BillerCode | string |  |
| LastAttemptAt | DateTimeOffset? |  |
| LastError | string |  |
| NextAttemptAt | DateTimeOffset |  |
| PaymentId | Guid |  |
| Reference | string |  |
| Status | string |  |
| UnknownEnteredAt | DateTimeOffset |  |

## agent_commissions

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AgentAccountId | Guid |  |
| CommissionAmount | decimal |  |
| CommissionRate | decimal |  |
| CreatedAt | DateTimeOffset |  |
| IsCredited | bool |  |
| PaymentId | Guid |  |

## fee_rules

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| FeeType | string |  |
| FixedAmount | decimal |  |
| MinFee | decimal |  |
| PercentageRate | decimal |  |
| ServiceCode | string |  |
| TieredHighFee | decimal |  |
| TieredLowFee | decimal |  |
| TieredThreshold | decimal |  |
| UpdatedAt | DateTimeOffset |  |

## promotions

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| BillerCode | string |  |
| EndDate | DateTimeOffset |  |
| IsActive | bool |  |
| PromotionalFee | decimal |  |
| StartDate | DateTimeOffset |  |
| UpdatedAt | DateTimeOffset |  |

## notification_attempts

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| AttemptNumber | int |  |
| AttemptedAt | DateTimeOffset |  |
| DeliveryId | Guid | FK to notification_deliveries |
| ErrorCode | string |  |
| Succeeded | bool |  |

## notification_deliveries

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| Attempts | int |  |
| Body | string |  |
| Channel | string |  |
| CompletedAt | DateTimeOffset? |  |
| CreatedAt | DateTimeOffset |  |
| EventId | Guid |  |
| PaymentId | Guid |  |
| Recipient | string |  |
| Status | string |  |

## outbox_consumer_receipts

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| CompletedAt | DateTimeOffset |  |
| Consumer | string |  |
| EventId | Guid |  |

## event_outbox

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| Attempts | int |  |
| CreatedAt | DateTimeOffset |  |
| DeadLetteredAt | DateTimeOffset? |  |
| EventId | Guid |  |
| LastErrorCode | string |  |
| LockExpiresAt | DateTimeOffset? |  |
| LockToken | Guid? |  |
| Payload | string |  |
| ProcessedAt | DateTimeOffset? |  |

## reconciliation_batches

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| BillerCode | string |  |
| CreatedAt | DateTimeOffset |  |
| FileHash | string |  |
| IsComplete | bool |  |
| SettlementDate | DateOnly |  |
| Status | string |  |

## reconciliation_records

Primary key Id

| Property | CLR type | Key |
|---|---|---|
| Id | Guid | PK |
| BatchId | Guid | FK to reconciliation_batches |
| Details | string |  |
| Reference | string |  |
| RowNumber | int? |  |
| Type | string |  |

## reconciliation_payment_events

Primary key EventId

| Property | CLR type | Key |
|---|---|---|
| EventId | Guid | PK |
| Amount | decimal |  |
| BillerCode | string |  |
| Fee | decimal |  |
| OccurredAt | DateTimeOffset |  |
| PaymentDate | DateOnly |  |
| PaymentId | Guid |  |
| Reference | string |  |
| ServiceCode | string |  |
| State | string |  |

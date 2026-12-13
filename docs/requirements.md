# PayLink | Requirements and acceptance criteria

Phase 1 · Revised baseline · 13 December 2026

## 1. Problem and scope

PayLink lets customers in Egypt check and pay utility bills from a digital wallet, directly or through a retail agent. A biller can respond at once, refuse, accept a request for later processing or fail to reply. The customer needs to know what is available, what remains reserved and why. The same request must never spend the money twice.

Before payment, PayLink identifies the payer, validates the service and shows the bill, fee and total. The customer confirms a quote. PayLink checks for duplicates, applies limits and reserves the total before contacting the biller. Only confirmation turns that reservation into a charge. A refusal releases it. An uncertain outcome leaves the money held while PayLink seeks evidence. Nightly reconciliation exposes discrepancies for support.

The implementation baseline is an ASP.NET Core 8 modular monolith with EF Core 8, SQL Server 2022 and xUnit. The API uses OpenAPI. Docker Compose runs the local stack and GitHub Actions checks changes. Notifications and reconciliation first handle in-process events and later consume broker messages. Runtime acceptance requires at least six tested modules, ten migrated tables, twenty REST operations, three biller mocks, an asynchronous flow and a small CLI or web client.

## 2. Stakeholders

| Stakeholder | Need |
| --- | --- |
| Customers | Check the amount, authorize a single charge, see wallet history and receive receipts or a failure reason. |
| Retail agents | Take cash top-ups and pay on a customer’s behalf with authorization. Earn commission only after confirmation. |
| Support staff | Find the full history by reference, manage account blocks and investigate missing or conflicting settlement evidence. |
| Administrators | Manage services, input fields, fees, promotions and limits. Every change must be attributable. |
| Billers | Receive a stable payment reference and return a final outcome or asynchronous acknowledgment. Supply settlement evidence. |
| Delivery providers | Attempt SMS, push and email delivery independently from the financial transaction. |
| Finance and operations | Reconcile funds, trace audit records, verify availability and recover from a failed deployment. |

## 3. Functional scope

The 28 requirements retain their original priorities. There are 19 Must, 7 Should and 2 Could items. Each FR maps to the same numbered story. Scenarios define expected behavior, not historical test results.

| ID | Requirement | Priority | Primary module |
| --- | --- | --- | --- |
| FR-1 | A customer can register and has a basic verification level | Must | Accounts and Wallet |
| FR-2 | A customer can be upgraded to verified, which raises limits | Should | Accounts and Wallet |
| FR-3 | A customer can view wallet balance (available and held) and transaction history | Must | Accounts and Wallet |
| FR-4 | A customer can top up the wallet (simulated card or agent cash) | Must | Accounts and Wallet |
| FR-5 | Every balance change creates a ledger entry; balances are computed from the ledger | Must | Accounts and Wallet |
| FR-6 | An admin can add, edit and disable billers and services | Must | Biller Catalog |
| FR-7 | A customer can see the list of billers and the input fields each requires | Must | Biller Catalog |
| FR-8 | A customer can run a bill inquiry and see the amount, fee and total before paying | Must | Payment Processing |
| FR-9 | A customer can pay a bill from the wallet | Must | Payment Processing |
| FR-10 | A repeated request with the same idempotency key returns the original result | Must | Payment Processing |
| FR-11 | A payment follows the life cycle in section 2.5 and no other transitions | Must | Payment Processing |
| FR-12 | Funds are held before the biller is called and released if the payment fails | Must | Payment Processing |
| FR-13 | A payment that times out becomes Unknown and is re-queried by the retry rules | Must | Payment Processing |
| FR-14 | The system accepts asynchronous callbacks from TopUpNet and ignores duplicates | Must | Biller Integration |
| FR-15 | The system supports at least 3 billers with different formats (ElectroCo, AquaCo, TopUpNet); NetCo batch is optional | Must | Biller Integration |
| FR-16 | Fees follow the rules in section 2.6, including the promotion period | Must | Fees and Commissions |
| FR-17 | An agent can pay on behalf of a customer and earns commission | Should | Fees and Commissions |
| FR-18 | Payments above the single-payment limit or the daily limit are rejected with a clear reason | Must | Fraud Checks |
| FR-19 | More than 5 payments in 60 seconds blocks the account for 10 minutes | Should | Fraud Checks |
| FR-20 | A support employee can search a payment by reference and see its full history | Must | Payment Processing |
| FR-21 | A support employee can block and unblock an account | Should | Accounts and Wallet |
| FR-22 | A customer receives an SMS and a push message on completion and on failure | Must | Notifications |
| FR-23 | Failed notifications are retried 3 times then marked undelivered | Should | Notifications |
| FR-24 | An admin can edit fee and limit values without redeploying | Should | Fees and Fraud Checks |
| FR-25 | Every money movement and admin action is written to an audit log | Must | Accounts and Wallet |
| FR-26 | The system produces a daily reconciliation report from a settlement file | Should | Reconciliation |
| FR-27 | A customer can request a refund of a completed payment; support approves it | Could | Payment Processing |
| FR-28 | An admin can view daily totals: payments, fees earned, commissions paid, failures per biller | Could | Payment Processing |

### User stories and acceptance criteria

### US-01: Customer Registration with Basic Verification
* **Related Requirement:** `FR-1`
* **Priority:** **Must**
* **User story** — As a new user, I want to register for a PayLink account using my mobile phone number, name and password, so that I can immediately obtain a digital wallet with a Basic verification status and begin paying utility bills.

#### Acceptance Criteria
* **Scenario 1 (Successful Registration):**
  * **Given** a new customer provides a valid, unique 11-digit Egyptian mobile phone number, legal full name, and secure password,
  * **When** the registration request is submitted to the Accounts module,
  * **Then** an account is created with `verification_level = BASIC`, an associated wallet is initialized with `0.00 EGP` available balance and `0.00 EGP` held balance, and an initial audit record is generated.
* **Scenario 2 (Duplicate Account Rejection):**
  * **Given** a mobile phone number that already exists in the system,
  * **When** a registration request is submitted using that phone number,
  * **Then** the registration is rejected with an `HTTP 409 Conflict` error indicating the phone number is already registered, and no secondary wallet or account is created.
* **Scenario 3 (Enforcement of Basic Daily Cap):**
  * **Given** a newly registered customer with `BASIC` status,
  * **When** their daily cumulative spending ceiling is evaluated,
  * **Then** the system strictly enforces the Basic daily payment limit of `5,000.00 EGP`.

---

### US-02: Customer Verification Status Upgrade
* **Related Requirement:** `FR-2`
* **Priority:** **Should**
* **User story** — As a basic customer, I want to submit my verified National Identity Number and documentation, so that I can upgrade my wallet to Verified status and expand my daily transaction ceiling to 30,000 EGP.

#### Acceptance Criteria
* **Scenario 1 (Submission and Verification Upgrade):**
  * **Given** an authenticated customer with `BASIC` status,
  * **When** the customer submits a valid 14-digit National Identity Number and documentation which an administrator approves,
  * **Then** the customer verification level changes to `VERIFIED`, and the daily cumulative payment limit is dynamically increased to `30,000.00 EGP`.
* **Scenario 2 (Invalid National ID Rejection):**
  * **Given** an authenticated customer with `BASIC` status,
  * **When** the customer submits an invalid National ID format (less than 14 digits or non-numeric),
  * **Then** the submission is rejected with an `HTTP 422 Unprocessable Entity` error, and the verification status remains `BASIC`.
* **Scenario 3 (Immediate Boundary Expansion):**
  * **Given** a customer who has already spent `4,500.00 EGP` today and successfully upgrades to `VERIFIED`,
  * **When** the customer attempts a new payment of `10,000.00 EGP` on the same calendar day,
  * **Then** the transaction passes the daily limit check against the new `30,000.00 EGP` threshold.

---

### US-03: Wallet Balance and Transaction Ledger Inspection
* **Related Requirement:** `FR-3`
* **Priority:** **Must**
* **User story** — As an authenticated customer, I want to view my current available balance, my held balance, and historical ledger transactions, so that I have complete transparency over my active funds and past utility payments.

#### Acceptance Criteria
* **Scenario 1 (Distinction Between Available and Held Balances):**
  * **Given** a customer wallet with `1,000.00 EGP` total funds, of which `352.50 EGP` is reserved for an in-flight utility payment,
  * **When** the customer requests their wallet balance,
  * **Then** the system returns `available_balance = 647.50 EGP` and `held_balance = 352.50 EGP`.
* **Scenario 2 (Paginated Transaction History):**
  * **Given** a customer with 50 completed ledger entries,
  * **When** the customer requests their transaction statement with `page=1` and `limit=20`,
  * **Then** the system returns the 20 most recent ledger entries sorted by timestamp descending, including entry type, gross amount, fee, reference ID, and resulting balance.
* **Scenario 3 (Mathematical Ledger Invariant):**
  * **Given** any wallet balance query,
  * **When** the balance is evaluated by the system,
  * **Then** each reported balance equals credits minus debits for its own account head. Available plus held equals total wallet funds.

---

### US-04: Digital Wallet Top-Up
* **Related Requirement:** `FR-4`
* **Priority:** **Must**
* **User story** — As an account holder, I want to top up my digital wallet using a simulated debit/credit card or physical cash deposited with an authorized agent, so that I can maintain sufficient available balance to pay my bills.

#### Acceptance Criteria
* **Scenario 1 (Simulated Payment Card Top-Up):**
  * **Given** an active customer wallet with `100.00 EGP` available balance,
  * **When** the customer submits a top-up request of `500.00 EGP` using simulated payment card credentials,
  * **Then** the simulated gateway approves the deposit, an immutable ledger `CREDIT` entry of `500.00 EGP` is recorded, and the available balance increases to `600.00 EGP`.
* **Scenario 2 (Agent Physical Cash Top-Up):**
  * **Given** a customer visiting a retail agent shop with physical cash,
  * **When** the agent initiates a cash deposit of `200.00 EGP` to the customer's phone number,
  * **Then** the agent's cash float wallet is debited `200.00 EGP`, the customer's wallet is credited `200.00 EGP`, and an audit log link connects both ledger entries.
* **Scenario 3 (Invalid Negative or Zero Top-Up):**
  * **Given** any top-up request with an amount of `0.00 EGP` or `-50.00 EGP`,
  * **When** the request is submitted,
  * **Then** the system rejects the transaction with `HTTP 400 Bad Request`, and no ledger entry is created.

---

### US-05: Double-Entry Immutable Ledger Recording
* **Related Requirement:** `FR-5`
* **Priority:** **Must**
* **User story** — As a chief financial officer and platform architect, I want every balance change to generate an immutable, append-only double-entry ledger record, so that wallet balances are mathematically derived and fully auditable with zero risk of arbitrary overwrite.

#### Acceptance Criteria
* **Scenario 1 (Ledger Creation on Every Money Movement):**
  * **Given** any financial transaction (top-up, hold reservation, settlement, fee deduction, commission credit, or refund),
  * **When** the transaction executes,
  * **Then** the system appends at least two balanced postings under one transaction ID. Each posting identifies its wallet, account head, debit or credit direction, positive amount and timestamp.
* **Scenario 2 (Strict Immutability Guarantee):**
  * **Given** an existing ledger entry in the database,
  * **When** an application thread or direct update attempts to execute an `UPDATE` or `DELETE` operation on that row,
  * **Then** the operation is rejected by database constraints/triggers or application layer policies.
* **Scenario 3 (Balance Derivation from Ledger Lines):**
  * **Given** a customer wallet,
  * **When** an audit verification script computes total credits and debits from the ledger history,
  * **Then** the computed sum matches the wallet's current balance to the exact piastre.

---

### US-06: Biller and Service Catalog Administration
* **Related Requirement:** `FR-6`
* **Priority:** **Must**
* **User story** — As an authorized System Administrator, I want to add, configure, update, and disable utility billers and specific services, so that the service catalog remains current without requiring backend code changes or service redeployment.

#### Acceptance Criteria
* **Scenario 1 (Admin Adds New Biller Service):**
  * **Given** an authenticated administrator and a registered GasCo adapter,
  * **When** they submit a request to add biller `GasCo` with service `Natural Gas Bill` requiring parameter `meter_code`,
  * **Then** the biller and service are stored in the catalog database with status `ACTIVE` and immediately become visible to clients.
* **Scenario 2 (Admin Disables Existing Service):**
  * **Given** an active service in the catalog,
  * **When** an administrator updates the service status to `DISABLED`,
  * **Then** subsequent customer bill inquiry or payment attempts for that service are rejected with an informative error stating the service is temporarily unavailable.
* **Scenario 3 (Unauthorized User Rejection):**
  * **Given** a user with role `CUSTOMER` or `AGENT`,
  * **When** they attempt to modify the biller catalog,
  * **Then** the system returns an `HTTP 403 Forbidden` response and generates a security alert in the audit log.

---

### US-07: Catalog Discovery and Input Schema Inspection
* **Related Requirement:** `FR-7`
* **Priority:** **Must**
* **User story** — As a customer, I want to view all active billers and inspect the required input parameters for each service, so that I know exactly which billing identifiers (meter number, phone number, landline code) to enter.

#### Acceptance Criteria
* **Scenario 1 (Fetch Active Biller Directory):**
  * **Given** active services across ElectroCo, AquaCo, and TopUpNet,
  * **When** a customer requests `GET /api/v1/billers`,
  * **Then** the system returns a list of all active billers and their associated services, omitting any disabled billers.
* **Scenario 2 (Dynamic Parameter Schema Retrieval):**
  * **Given** ElectroCo requires a 10-digit numeric `meter_number` while TopUpNet requires an 11-digit `phone_number`,
  * **When** a client queries service details,
  * **Then** the response includes a machine-readable validation schema defining required field names, types, regex patterns, and display labels.
* **Scenario 3 (Client Input Validation):**
  * **Given** a customer attempting an inquiry with missing or malformed required fields,
  * **When** client-side or gateway validation executes against the schema,
  * **Then** the request is halted before invoking the external biller adapter.

---

### US-08: Pre-Payment Bill Inquiry and Transparent Fee Display
* **Related Requirement:** `FR-8`
* **Priority:** **Must**
* **User story** — As a customer, I want to perform a bill inquiry and review the principal bill amount, the exact service fee, and the total charge, so that I can authorize payment with full transparency of all charges.

#### Acceptance Criteria
* **Scenario 1 (Successful Inquiry with Fee Breakdown):**
  * **Given** a customer entering meter number `1234567890` for ElectroCo,
  * **When** an inquiry request is submitted,
  * **Then** PayLink queries ElectroCo, retrieves outstanding bill `350.00 EGP`, computes the fixed fee `2.50 EGP`, and returns gross amount `352.50 EGP` alongside an inquiry token.
* **Scenario 2 (Biller Inquiry Failure):**
  * **Given** an invalid meter number or downstream biller network failure,
  * **When** the inquiry is submitted,
  * **Then** PayLink returns an error specifying whether the billing account was not found or the biller service is temporarily unreachable, leaving wallet balances unaffected.
* **Scenario 3 (Zero Debt Bill Inquiry):**
  * **Given** a customer whose utility invoice is already settled,
  * **When** the biller returns an outstanding balance of `0.00 EGP`,
  * **Then** PayLink displays `Amount Due: 0.00 EGP` and disables the payment trigger.

---

### US-09: Wallet-Funded Utility Bill Payment
* **Related Requirement:** `FR-9`
* **Priority:** **Must**
* **User story** — As an authenticated customer, I want to execute a utility payment using my available wallet balance, so that my utility invoice is paid immediately and my available balance is debited accurately.

#### Acceptance Criteria
* **Scenario 1 (Successful Bill Settlement):**
  * **Given** a customer with `500.00 EGP` available balance paying an electricity bill of `350.00 EGP` plus `2.50 EGP` fee,
  * **When** the customer submits payment authorization,
  * **Then** `352.50 EGP` is debited from the wallet via double-entry ledger lines, only after the biller confirms settlement. The payment transitions to `Completed`, and an external confirmation reference is issued.
* **Scenario 2 (Insufficient Available Balance Rejection):**
  * **Given** a customer with `100.00 EGP` available balance attempting a `352.50 EGP` total payment,
  * **When** the payment request is evaluated,
  * **Then** the payment immediately transitions from `Initiated` to `Rejected`, no funds are held or debited, and the customer receives an `HTTP 402 Payment Required` notification.
* **Scenario 3 (Single Payment Boundary Enforcement):**
  * **Given** a payment request with a principal amount of `3.00 EGP` (below 5 EGP minimum) or `12,000.00 EGP` (above 10,000 EGP maximum),
  * **When** the payment is validated,
  * **Then** the payment is rejected before fund holding with an explicit error detailing the single-payment threshold limits.

---

### US-10: Idempotent Payment Request Handling
* **Related Requirement:** `FR-10`
* **Priority:** **Must**
* **User story** — As a platform architect and customer, I want repeated payment requests carrying an identical idempotency key to return the original cached response, so that network retries or double taps never cause duplicate wallet debits or duplicate utility settlements.

#### Acceptance Criteria
* **Scenario 1 (Identical Completed Retry Returns Cached Response — Hard Case 1):**
  * **Given** a completed payment for the same payer and request with idempotency key `45391852-3351-4094-b066-822f969378d3`,
  * **When** a client resends an identical payment request carrying key `45391852-3351-4094-b066-822f969378d3` within 48 hours,
  * **Then** the system does not re-execute payment processing or ledger updates, but returns the identical HTTP status code and response payload from the initial completed transaction.
* **Scenario 2 (In-Flight Concurrent Duplicate Rejection):**
  * **Given** a payment transaction currently in processing (`IN_PROGRESS`) for key `45391852-3351-4094-b066-822f969378d3`,
  * **When** a duplicate request with the identical key arrives concurrently,
  * **Then** the system rejects the second request with `HTTP 409 Conflict`, preventing concurrent execution.
* **Scenario 3 (Payload Mismatch with Same Key):**
  * **Given** an existing idempotency record for key `45391852-3351-4094-b066-822f969378d3` with a specific payload hash,
  * **When** the same key is sent with a different inquiryId,
  * **Then** the system rejects the request with `HTTP 422 Unprocessable Entity` due to an idempotency conflict.

---

### US-11: Strict Payment State Machine Adherence
* **Related Requirement:** `FR-11`
* **Priority:** **Must**
* **User story** — As a financial systems auditor, I want every payment transaction to progress exclusively through the 8 defined states and 9 permitted transitions, so that invalid states, illegal skips, and unverified transitions are physically impossible.

#### Acceptance Criteria
* **Scenario 1 (Valid Linear Payment Progression):**
  * **Given** a new payment starting in `Initiated`,
  * **When** fraud and funds checks pass, PayLink sends the payment and the biller confirms,
  * **Then** the allowed sequence is `Initiated` → `FundsHeld` → `SentToBiller` → `Completed`.
* **Scenario 2 (Rejection of Illegal State Transition):**
  * **Given** a payment currently in `Initiated` state,
  * **When** an erroneous internal event attempts to transition it directly to `Completed` or `Refunded`,
  * **Then** the state machine throws an `IllegalStateTransitionException`, the transaction aborts, and an alert is logged.
* **Scenario 3 (Terminal State Immutability):**
  * **Given** a payment in a terminal state (`Completed`, `Rejected`, or `Refunded`),
  * **When** any subsequent event (timeout, late biller refusal, or callback) is received,
  * **Then** the payment remains in its terminal state, and the event is ignored and logged.

---

### US-12: Fund Reservation and Automated Failure Release
* **Related Requirement:** `FR-12`
* **Priority:** **Must**
* **User story** — As a customer, I want my funds to be held securely during processing and automatically released back to my available balance if the biller refuses the payment, so that my money is never permanently lost when an external provider fails.

#### Acceptance Criteria
* **Scenario 1 (Hold Placement Decrements Available Balance):**
  * **Given** a customer with `1,000.00 EGP` available balance,
  * **When** a payment of `352.50 EGP` gross amount enters `FundsHeld` state,
  * **Then** `available_balance` becomes `647.50 EGP`, `held_balance` becomes `352.50 EGP`, and total wallet funds remain `1,000.00 EGP`.
* **Scenario 2 (Automated Hold Release on Biller Refusal — Hard Case 3):**
  * **Given** a payment in `SentToBiller` with 352.50 EGP held when AquaCo explicitly refuses it,
  * **When** the payment transitions to `Failed`,
  * **Then** the system releases the 352.50 EGP hold using balanced ledger postings, records Refunded and queues one SMS and one push with the reason.
* **Scenario 3 (No Hold Placed on Initial Rejection):**
  * **Given** a payment that fails initial fraud screening,
  * **When** the state transitions from `Initiated` directly to `Rejected`,
  * **Then** no funds are placed on hold, and available balance remains unaltered.

---

### US-13: Timeout Management, Unknown State, and Re-Query Scheduling
* **Related Requirement:** `FR-13`
* **Priority:** **Must**
* **User story** — As an operations engineer and customer, I want a payment to transition to `Unknown` when a live biller exceeds the 10-second timeout, triggering automated retries without prematurely refunding funds, so that PayLink prevents financial imbalance while actively seeking biller resolution.

#### Acceptance Criteria
* **Scenario 1 (10-Second Timeout Transitions to Unknown — Hard Case 2):**
  * **Given** a payment in `SentToBiller` sent to ElectroCo,
  * **When** ElectroCo fails to respond within 10.0 seconds,
  * **Then** the payment status changes to `Unknown`, the customer is notified that the payment is being processed, funds remain in `held_balance`, and an automated retry job is scheduled.
* **Scenario 2 (Automated Re-Query Schedule at 1, 5, and 15 Minutes):**
  * **Given** a payment in `Unknown` status,
  * **When** the background scheduler reaches timestamps +1 min, +5 min, and +15 min from entry into Unknown,
  * **Then** PayLink queries status only. Confirmation completes the payment. A definitive refusal leads to Failed and release. Either result cancels remaining queries.
* **Scenario 3 (Exhaustion of Retries Awaits Reconciliation):**
  * **Given** an `Unknown` payment that remains unconfirmed after the 15-minute retry attempt,
  * **When** all 3 retries are exhausted,
  * **Then** queries stop. The payment stays Unknown with funds held. A reconciliation flag records the outstanding work. No automatic refund occurs.

---

### US-14: Asynchronous Callback Ingestion and Duplicate Suppression
* **Related Requirement:** `FR-14`
* **Priority:** **Must**
* **User story** — As a platform architect, I want PayLink to accept asynchronous callbacks from TopUpNet and safely ignore duplicate callbacks, so that mobile top-ups complete reliably without double-crediting or duplicate ledger entries.

#### Acceptance Criteria
* **Scenario 1 (Initial Acknowledgment of Asynchronous Dispatch):**
  * **Given** a mobile top-up request dispatched to TopUpNet,
  * **When** TopUpNet immediately replies with `HTTP 200/202 status = "accepted"`,
  * **Then** the payment remains in `SentToBiller` state awaiting asynchronous callback.
* **Scenario 2 (Callback Execution Transitions Payment to Completed):**
  * **Given** a payment in `SentToBiller` awaiting TopUpNet resolution,
  * **When** TopUpNet calls `POST /api/v1/callbacks/topupnet` with `status = "success"` and reference `PAY-999`,
  * **Then** the payment transitions to `Completed`, hold is finalized into debit, and customer notification is triggered.
* **Scenario 3 (Duplicate Callback Suppression — Hard Case 6):**
  * **Given** a payment already transitioned to `Completed`,
  * **When** TopUpNet sends an identical second callback with `status = "success"` 2 minutes later,
  * **Then** PayLink logs the duplicate event, does not perform any secondary balance debit or ledger operation, and returns `HTTP 200 OK` to TopUpNet.

---

### US-15: Heterogeneous Biller Protocol Integration
* **Related Requirement:** `FR-15`
* **Priority:** **Must**
* **User story** — As an integration engineer, I want PayLink to integrate with ElectroCo (REST/JSON), AquaCo (SOAP/XML), and TopUpNet (Async REST), so that the core payment orchestrator communicates with all utility providers through a unified interface.

#### Acceptance Criteria
* **Scenario 1 (ElectroCo REST/JSON Adapter):**
  * **Given** an electricity payment,
  * **When** dispatched through the `ElectroCoAdapter`,
  * **Then** payload is serialized to REST/JSON, inquiry completes in under 1 second, and payment responds synchronously.
* **Scenario 2 (AquaCo SOAP/XML Adapter):**
  * **Given** a water bill payment,
  * **When** dispatched through the `AquaCoAdapter`,
  * **Then** payload is formatted as SOAP 1.1/1.2 XML over HTTP, field names are mapped to AquaCo schemas, response latencies of 2–4 seconds are tolerated, and a definitive refusal maps to Failed and then Refunded. Ambiguous transport faults leave the payment Unknown.
* **Scenario 3 (TopUpNet Asynchronous Adapter):**
  * **Given** a mobile top-up request,
  * **When** dispatched through the `TopUpNetAdapter`,
  * **Then** the adapter returns Accepted. Payment Processing resolves the eventual callback exactly once.

---

### US-16: Service Fee Engine and Promotional Campaigns
* **Related Requirement:** `FR-16`
* **Priority:** **Must**
* **User story** — As a business manager, I want the fee engine to compute fixed, percentage, and tiered fees accurately, and override fees to zero during promotional campaigns, so that PayLink collects appropriate transaction revenue while supporting marketing promotions.

#### Acceptance Criteria
* **Scenario 1 (Fixed Utility Fee Calculation):**
  * **Given** an electricity or water bill of `200.00 EGP`,
  * **When** fee calculation executes,
  * **Then** fee is strictly fixed at `2.50 EGP`, making total charge `202.50 EGP`.
* **Scenario 2 (Percentage and Tiered Fee Calculation):**
  * **Given** a 50.00 EGP mobile top-up and internet bills of 200.00 and 200.01 EGP,
  * **When** fee calculation executes,
  * **Then** the mobile fee is 1.00 EGP. Internet fees are 2.00 EGP at 200.00 and 4.00 EGP at 200.01.
* **Scenario 3 (Promotional Zero-Fee Campaign):**
  * **Given** an active promotion configured for `AquaCo` covering the current date,
  * **When** a customer performs an inquiry and payment for AquaCo,
  * **Then** the calculated fee is strictly `0.00 EGP`, regardless of the standard fixed fee rule.

---

### US-17: Retail Agent Payment on Behalf of Customers
* **Related Requirement:** `FR-17`
* **Priority:** **Should**
* **User story** — As an authorized retail agent, I want to pay bills on behalf of authorized customers and earn 40% of the charged fee as commission credited to my agent wallet, so that I can operate a profitable bill-collection business.

#### Acceptance Criteria
* **Scenario 1 (Successful Agent Assisted Payment):**
  * **Given** an authenticated retail agent with terminal ID `TERM-007` and an authorized customer with 500.00 EGP available,
  * **When** the agent submits a payment of `350.00 EGP` (fee `2.50 EGP`) for that customer and the biller confirms,
  * **Then** `352.50 EGP` is debited from the customer’s wallet, and the payment transitions to `Completed`.
* **Scenario 2 (Commission Crediting on Completion):**
  * **Given** the successful completion of the agent payment in Scenario 1,
  * **When** the payment reaches `Completed` state,
  * **Then** the system automatically credits `40% × 2.50 EGP = 1.00 EGP` to the agent's wallet, generating an immutable commission ledger credit.
* **Scenario 3 (Zero Commission on Payment Failure):**
  * **Given** an agent-assisted payment that fails or is rejected,
  * **When** the request is rejected or a definitive refusal is resolved,
  * **Then** commission is zero. Rejection creates no hold. A definitive refusal releases the customer’s hold once.

---

### US-18: Enforcement of Single and Cumulative Daily Limits
* **Related Requirement:** `FR-18`
* **Priority:** **Must**
* **User story** — As a risk and compliance officer, I want transactions exceeding single-payment or daily cumulative caps to be rejected with clear explanatory messages, so that PayLink complies with financial risk mandates.

#### Acceptance Criteria
* **Scenario 1 (Daily Cap Rejection for Basic Account):**
  * **Given** a Basic account customer who has completed `4,800.00 EGP` in payments today,
  * **When** the customer attempts another payment of `300.00 EGP` (totaling `5,100.00 EGP`),
  * **Then** the transaction is rejected with `HTTP 403 Forbidden` and error code `DAILY_LIMIT_EXCEEDED (Max 5,000 EGP for Basic)`.
* **Scenario 2 (Single Payment Ceiling Enforcement):**
  * **Given** any account attempting a single utility payment of `10,001.00 EGP`,
  * **When** transaction validation executes,
  * **Then** the transaction is rejected with error code `SINGLE_TRANSACTION_LIMIT_EXCEEDED (Max 10,000 EGP)`.
* **Scenario 3 (Single Payment Floor Enforcement):**
  * **Given** a payment attempt of `4.99 EGP`,
  * **When** transaction validation executes,
  * **Then** the transaction is rejected with error code `MINIMUM_TRANSACTION_LIMIT_REQUIRED (Min 5.00 EGP)`.

---

### US-19: Fraud Prevention Velocity Rule Enforcement
* **Related Requirement:** `FR-19`
* **Priority:** **Should**
* **User story** — As a security engineer, I want accounts initiating more than 5 payments within a 60-second sliding window to be blocked for 10 minutes, so that automated bot attacks, credential stuffing, and card testing are neutralized.

#### Acceptance Criteria
* **Scenario 1 (Within Velocity Threshold):**
  * **Given** an account that initiates 5 distinct payment requests within a 60-second period,
  * **When** each request passes balance and limit checks,
  * **Then** all 5 payments are accepted and processed.
* **Scenario 2 (Sixth Payment Triggers Velocity Lockout):**
  * **Given** an account that has initiated 5 payments in the past 45 seconds,
  * **When** a 6th payment request is received at second 50,
  * **Then** the transaction is rejected with `HTTP 429 Too Many Requests`, and the account is temporarily locked until ten minutes after that attempt.
* **Scenario 3 (Automatic Unlocking After 10 Minutes):**
  * **Given** an account locked due to velocity breach at `12:00:00`,
  * **When** a new payment request arrives at `12:10:01`,
  * **Then** the system verifies the 10-minute lockout has expired, clears only the temporary block and applies all other checks, including any manual block.

---

### US-20: Support Employee Payment Inspection and History Lookup
* **Related Requirement:** `FR-20`
* **Priority:** **Must**
* **User story** — As a Customer Support Representative, I want to search any payment by its unique PayLink transaction reference and inspect its complete transition history, so that I can assist customers with payment inquiries and dispute resolution.

#### Acceptance Criteria
* **Scenario 1 (Search by Transaction Reference):**
  * **Given** an authenticated Support Employee with reference `PAY-2026-78901`,
  * **When** searching via the support console,
  * **Then** the system returns full payment metadata: customer ID, biller, principal amount, fee, current status, and external biller confirmation numbers.
* **Scenario 2 (Lifecycle Audit Trail Inspection):**
  * **Given** a retrieved payment record,
  * **When** inspecting the audit timeline,
  * **Then** the system displays the chronological sequence of all state transitions, exact timestamps, initiating actor, and sanitized failure reasons.
* **Scenario 3 (Non-Existent Reference Lookup):**
  * **Given** a query for an invalid or non-existent reference,
  * **When** the query executes,
  * **Then** the system returns `HTTP 404 Not Found` with a clear message.

---

### US-21: Support Employee Account Blocking and Unblocking
* **Related Requirement:** `FR-21`
* **Priority:** **Should**
* **User story** — As a Customer Support Representative, I want to manually block or unblock customer accounts upon security alert or customer request, so that compromised wallets are immediately protected from unauthorized drainage.

#### Acceptance Criteria
* **Scenario 1 (Manual Account Lockout):**
  * **Given** an active customer account reported as compromised by the owner,
  * **When** a Support Employee executes an account block action with reason `"Customer reported lost phone"`,
  * **Then** the account status transitions to `BLOCKED`, all active sessions are invalidated, and an immutable audit entry is recorded.
* **Scenario 2 (Rejection of Transactions on Blocked Account):**
  * **Given** a customer account in `BLOCKED` status,
  * **When** any payment, inquiry, or top-up is attempted,
  * **Then** the system immediately rejects the transaction with `HTTP 403 Forbidden` and error code `ACCOUNT_BLOCKED`.
* **Scenario 3 (Manual Account Restoration):**
  * **Given** an account in `BLOCKED` status whose identity is verified,
  * **When** a Support Employee executes an unblock action,
  * **Then** the manual block clears. The account may transact when no independent restriction remains.

---

### US-22: Asynchronous Multi-Channel Transaction Notification
* **Related Requirement:** `FR-22`
* **Priority:** **Must**
* **User story** — As a customer, I want to receive an SMS and mobile push notification after payment completion or confirmed failure, so that I have instant confirmation of my transaction outcome and remaining balance.

#### Acceptance Criteria
* **Scenario 1 (Notification Dispatch on Payment Completion):**
  * **Given** a payment that successfully reaches `Completed` state,
  * **When** the state transition event fires,
  * **Then** the Notifications module dispatches an SMS and push notification containing the biller name, amount paid, transaction reference, and new available balance.
* **Scenario 2 (Notification Dispatch on Payment Failure):**
  * **Given** a payment that transitions to `Failed` (due to biller refusal),
  * **When** the release and Refunded transition commit,
  * **Then** the customer receives an SMS and push notification stating the payment failed, the exact refusal reason, and confirming that held funds have been released back to their wallet.
* **Scenario 3 (Asynchronous Decoupling):**
  * **Given** a slow external SMS gateway,
  * **When** the payment transaction completes,
  * **Then** the HTTP payment response is returned to the user immediately without waiting for SMS delivery confirmation.

---

### US-23: Notification Delivery Retries and Undelivered Marking
* **Related Requirement:** `FR-23`
* **Priority:** **Should**
* **User story** — As an operations engineer, I want failed SMS, email and push notifications to be retried up to 3 times before being marked as undelivered, so that transient telecommunication gateway errors do not cause lost receipts.

#### Acceptance Criteria
* **Scenario 1 (Transient Failure Retry):**
  * **Given** an outbound SMS notification dispatch that fails due to SMS gateway network timeout,
  * **When** the failure is logged,
  * **Then** the notification message is placed on a retry queue with exponential backoff and retried.
* **Scenario 2 (Final Exhaustion to Undelivered — Hard Case 5):**
  * **Given** an SMS for a completed payment has failed its initial delivery and two retries,
  * **When** the third retry fails, making four failed attempts in total,
  * **Then** the notification status is permanently updated to `UNDELIVERED`, an alert is logged, and the underlying payment transaction remains `Completed` without regression.
* **Scenario 3 (Zero Impact on Financial Ledger):**
  * **Given** an undeliverable notification,
  * **When** delivery fails permanently,
  * **Then** the customer's wallet balance, ledger entries, and payment status remain 100% intact and unaffected.

---

### US-24: Dynamic Configuration of Fees and Limits Without Redeployment
* **Related Requirement:** `FR-24`
* **Priority:** **Should**
* **User story** — As an administrator, I want to modify fee values, promotional date ranges, and transaction limits through configuration or database parameters, so that business rules adapt immediately without requiring service restarts or code redeployments.

#### Acceptance Criteria
* **Scenario 1 (Updating Fee Parameters at Runtime):**
  * **Given** electricity fixed fee currently configured at `2.50 EGP`,
  * **When** an administrator updates the fee parameter to `3.00 EGP` via the admin API,
  * **Then** subsequent bill inquiries immediately calculate fees using `3.00 EGP` without restarting application containers.
* **Scenario 2 (Modifying Daily Limits):**
  * **Given** Basic daily cap set at `5,000.00 EGP`,
  * **When** an administrator reconfigures the threshold to `6,000.00 EGP`,
  * **Then** subsequent payment validations immediately evaluate against `6,000.00 EGP`.
* **Scenario 3 (Validation of Configuration Bounds):**
  * **Given** an administrator attempting to set a negative fee (`-1.00 EGP`),
  * **When** the configuration update is submitted,
  * **Then** the system rejects the update with `HTTP 400 Bad Request` and preserves existing active configuration.

---

### US-25: Immutable Security and Financial Audit Logging
* **Related Requirement:** `FR-25`
* **Priority:** **Must**
* **User story** — As a security compliance auditor, I want every money movement, ledger entry, state transition, and administrative configuration action to be recorded in an immutable audit log, so that complete chronological forensic accountability is guaranteed.

#### Acceptance Criteria
* **Scenario 1 (Capturing Money Movements):**
  * **Given** any transaction executing a balance hold, debit, credit, or commission payout,
  * **When** the operation commits,
  * **Then** a linked audit record identifies the actor, role, action, reason, UTC timestamp, resource reference and ledger transaction. Store the relevant change without sensitive credentials.
* **Scenario 2 (Capturing Administrative Changes):**
  * **Given** an administrator updating biller status, fee rules, or account lockouts,
  * **When** the change is executed,
  * **Then** an audit record links the actor, UTC timestamp, reason and resource to the before-and-after configuration snapshot.
* **Scenario 3 (Tamper-Evident Log Architecture):**
  * **Given** the audit log storage repository,
  * **When** any user attempts an update or delete command on audit entries,
  * **Then** the application and its database role deny the operation. The existing records remain unchanged.

---

### US-26: Daily Reconciliation Reporting from Biller Settlement Files
* **Related Requirement:** `FR-26`
* **Priority:** **Should**
* **User story** — As a financial reconciliation manager, I want PayLink to ingest daily settlement files from billers, compare them against internal payment records, and produce an automated discrepancy report, so that mismatched payments and missing funds are detected and escalated immediately.

#### Acceptance Criteria
* **Scenario 1 (Clean Settlement File Match):**
  * **Given** a daily settlement CSV file from ElectroCo containing 1,000 payment references matching PayLink `Completed` records,
  * **When** the reconciliation batch job executes,
  * **Then** all 1,000 records are marked `MATCHED`, and a reconciliation report indicates 0 discrepancies.
* **Scenario 2 (Discrepancy Detection on Failed Payment — Hard Case 7):**
  * **Given** a settlement file listing payment `PAY-1002` as confirmed, but PayLink has `PAY-1002` recorded as `Failed`,
  * **When** reconciliation comparison runs,
  * **Then** `PAY-1002` is flagged with severity `CRITICAL_SETTLEMENT_DISCREPANCY`, an exception report is generated for support intervention, and no automatic silent balance adjustments occur.
* **Scenario 3 (Missing Biller Record Detection):**
  * **Given** an internal payment in `Completed` state that is completely missing from the biller's settlement file,
  * **When** reconciliation comparison runs,
  * **Then** the transaction is flagged as `UNACKNOWLEDGED_BY_BILLER` for financial auditing.

---

### US-27: Customer Refund Request and Administrative Approval
* **Related Requirement:** `FR-27`
* **Priority:** **Could**
* **User story** — As a customer, I want to request a refund for a completed utility payment, and have a support employee review and approve the request, so that I can recover funds if an erroneous or duplicate payment occurred.

#### Acceptance Criteria
* **Scenario 1 (Customer Submits Refund Request):**
  * **Given** a payment in `Completed` state belonging to an authenticated customer,
  * **When** the customer submits a refund request with justification `"Biller charged wrong meter"`,
  * **Then** a refund ticket is created with status `PENDING_REVIEW`, and the payment record references the refund ticket.
* **Scenario 2 (Support Approval Executes Compensatory Ledger Credit):**
  * **Given** a pending refund request,
  * **When** an authorized Support Employee approves the refund after confirming with the biller,
  * **Then** the separate request becomes Approved. A linked, balanced compensation credits the approved principal once and triggers a notice. The original payment remains Completed.
* **Scenario 3 (Support Rejection Leaves Payment Completed):**
  * **Given** a pending refund request,
  * **When** a Support Employee rejects the refund request with reason `"Utility service already consumed"`,
  * **Then** the refund ticket status is updated to `REJECTED`, the payment status remains `Completed`, and wallet balances remain unchanged.

---

### US-28: Operational Dashboard and Financial Total Metrics
* **Related Requirement:** `FR-28`
* **Priority:** **Could**
* **User story** — As an executive or system administrator, I want to view daily aggregated metrics covering total payment volumes, fees earned, commissions paid, and failure rates per biller, so that I can monitor the financial performance and technical stability of PayLink.

#### Acceptance Criteria
* **Scenario 1 (Daily Aggregated Financial Query):**
  * **Given** completed transactions across all billers for the current calendar date,
  * **When** an administrator opens the operational dashboard,
  * **Then** the system displays total gross turnover (EGP), total service fees collected (EGP), total agent commissions credited (EGP), and net PayLink income.
* **Scenario 2 (Biller Failure Rate Breakdown):**
  * **Given** transactions across ElectroCo, AquaCo, and TopUpNet,
  * **When** viewing the biller performance tab,
  * **Then** the dashboard displays total attempts, success count, failure count, and timeout percentage for each biller adapter.
* **Scenario 3 (Reconciliation with Underlying Ledger Sums):**
  * **Given** the daily aggregated report,
  * **When** verified against raw ledger entry sums for the same time window,
  * **Then** reported totals match the underlying double-entry ledger sums with zero mathematical discrepancy.

## 4. Configured rules

Keep the values below in configuration. Production settings and illustrative admin edits in US-24 serve different purposes.

| Policy | Behavior |
| --- | --- |
| Daily limit | 5,000 EGP for Basic and 30,000 EGP for Verified. Count principal once per payment. |
| Single payment | 5.00 to 10,000.00 EGP principal inclusive. Reserve the principal plus the quoted fee. |
| Electricity and water | 2.50 EGP fixed per payment. |
| Mobile | 1.5% of the principal with a 1.00 EGP minimum. |
| Internet | 2.00 EGP through 200.00 EGP inclusive, then 4.00 EGP above 200.00. |
| Promotion | One configured biller has a zero fee during its configured promotion dates. |
| Commission | Credit the assisting agent 40% of the actual fee only on completion. |
| Velocity | The sixth distinct payment attempt in 60 seconds triggers a ten-minute block. |
| Live timeout | No response within 10 seconds means Unknown. Preserve the hold. |
| Status checks | Query the same reference at +1, +5 and +15 minutes after entering Unknown. Stop on a definitive result. |
| Notification delivery | After the first failed attempt, retry three times. Mark Undelivered after four failures. |
| Arithmetic | Use exact decimal amounts. Never use binary floating point for money. |

## 5. Biller contracts

A common gateway isolates the payment process from each provider’s wire format.

| Provider | Protocol and outcome |
| --- | --- |
| ElectroCo | Electricity by meter number. REST JSON, normally under one second and synchronous. V2 changes field names, requires integer piasters and signs every request. Only the integration changes. |
| AquaCo | Water by invoice reference. SOAP-style XML over HTTP with a normal delay of two to four seconds. Refuse overpayment and translate explicit provider errors. |
| TopUpNet | Mobile top-up by phone number. JSON acceptance precedes a later success or failure callback. Repeated deliveries are logged and acknowledged once per delivery without repeating the financial effect. |
| NetCo · optional | Internet by daily batch CSV with next-morning results and no live inquiry. Tiered internet pricing is still part of the fee rules. |

## 6. Payment lifecycle

There are eight payment states and nine legal transitions. Completed, Rejected and Refunded are terminal. An asynchronous acceptance leaves the payment in SentToBiller.

| ID | From | Condition and effect | To |
| --- | --- | --- | --- |
| T1 | Initiated | Checks pass and funds cover the total. Reserve it atomically. | FundsHeld |
| T2 | Initiated | Screening fails or funds are insufficient. No hold. | Rejected |
| T3 | FundsHeld | Dispatch once with the stable reference. Retain the hold. | SentToBiller |
| T4 | SentToBiller | Biller confirms. Capture once and allocate fees. | Completed |
| T5 | SentToBiller | Biller explicitly refuses. Record the reason. | Failed |
| T6 | SentToBiller | Timeout without a definitive response. Keep the hold. | Unknown |
| T7 | Unknown | Callback, status check or settlement confirms payment. Capture once. | Completed |
| T8 | Unknown | A refusal or authoritative reconciliation proves nonpayment. | Failed |
| T9 | Failed | Release the hold once and record the reason. | Refunded |

### Ledger example

For a 350.00 EGP electricity bill the customer authorizes 352.50 EGP. Every row is a balanced transaction. The last two columns show the customer’s derived balances.

| Step | Debit | Credit | Available | Held |
| --- | --- | --- | --- | --- |
| Top up | Funding clearing 500.00 | Available 500.00 | 500.00 | 0.00 |
| Reserve | Available 352.50 | Held 352.50 | 147.50 | 352.50 |
| If confirmed | Held 352.50 | Biller 350.00 + fee income 2.50 | 147.50 | 0.00 |
| Agent share¹ | Fee income 1.00 | Agent wallet 1.00 | 147.50 | 0.00 |
| If refused² | Held 352.50 | Available 352.50 | 500.00 | 0.00 |

¹ Only after confirmation with an agent. The platform retains 1.50 EGP.

² The refusal branch starts from the reservation and excludes the capture and commission. During Unknown the reservation remains unchanged.

## 7. Measurable quality requirements

These are acceptance targets. The starter contains no measured domain or performance results. Record observed counts and the tested revision when the system runs.

| ID | Quality | Target | Measurement |
| --- | --- | --- | --- |
| NFR-01 | Correctness | Zero duplicate charges and zero negative balances. | Race requests with the same key and then different keys against one funded wallet. Count captures per reference and check the minimum available and held balances after every posting. A rejected request can have its own payment row. |
| NFR-02 | Performance | At least 100 payments per second for 60 consecutive seconds. | Use enough funded accounts and distinct keys to respect limits. Record successful unique completions in each one-second interval against mocks, at least 6,000 in all. Report latency, failures and environment separately. |
| NFR-03 | Resilience | One biller outage causes zero failures in the healthy control flows. | Stop AquaCo during concurrent ElectroCo and TopUpNet requests. Check immediate electricity confirmations and track mobile acknowledgments through their later callbacks. Compare to a healthy control run. |
| NFR-04 | Modifiability | Zero production code changes outside integration and configuration for a new biller. | Diff the before and after commits, list changed files and run new and existing provider tests. The payment module must use the IBillers interface. |
| NFR-05 | Auditability | 100% of monetary transactions and admin actions have a complete audit trail. | Join each posting group and admin operation to its audit reference. Require actor, UTC time, action and reason. Report matched over total for each group and fail if any are missing. An empty run is inconclusive. |
| NFR-06 | Testability | More than 70% domain line coverage for final delivery. | CI publishes covered and executable domain lines from Coverlet and fails at or below 70% or on missing data. This meets the stricter final rubric as well as the 70% floor in section 3.3. |

## 8. Required hard cases

Each case needs at least one automated test. The outcomes below define the expected behavior.

| ID | Trigger | Requirements | Expected outcome |
| --- | --- | --- | --- |
| HC1 | Repeat the same payment | FR-9, FR-10 | Replay the key for a 352.50 EGP charge. One payment, one provider dispatch and one capture. Return the original result. |
| HC2 | ElectroCo delays 12 seconds | FR-11, FR-12, FR-13 | At 10 seconds show processing, keep 352.50 EGP held and enter Unknown. Query status three times at most. Never release from Unknown. |
| HC3 | AquaCo refuses | FR-11, FR-12, FR-15, FR-22 | Record Failed then Refunded. Restore the entire hold once and send SMS and push with the reason. |
| HC4 | Two simultaneous requests | FR-3, FR-5, FR-9, FR-12 | Use two different keys and two 400.00 EGP totals against 500.00 EGP. One completes and one is rejected. Final available is 100.00, held is zero and no balance was negative. |
| HC5 | SMS provider unavailable | FR-22, FR-23 | Payment remains Completed. One initial SMS plus three retries fail. Mark it Undelivered. Push delivery proceeds independently. |
| HC6 | TopUpNet success twice | FR-11, FR-14, FR-17 | Capture once and pay any commission once. Log the repeat and return HTTP 200 with no additional posting. |
| HC7 | Settlement contradicts Failed | FR-25, FR-26 | Flag the discrepancy for support, including a payment already released after failure. Leave the ledger and terminal state untouched. |
| HC8 | Introduce GasCo | FR-6, FR-15 | Add an adapter and its configuration. Existing modules remain unchanged and all provider regressions still pass. |

## 9. Decisions and open interpretations

Working choices define this implementation baseline. They distinguish project conventions from rules explicitly stated by the instructor.

| ID | Question | Basis | Resolution |
| --- | --- | --- | --- |
| AMB-01 | Which stack is fixed? | Project baseline | Keep ASP.NET Core 8, EF Core 8, SQL Server 2022 and xUnit. The supplied skeleton establishes the stack. The brief requires declaration in Phase 1. |
| AMB-02 | Who pays in agent mode? | Working choice | Use a unified account and role-specific profiles. An authorized assisted bill payment debits the customer and credits the agent’s commission. Cash top-up is a separate transfer from agent float. |
| AMB-03 | How are retries identified? | Working choice | Scope the client UUID key to the payer. Store the payload hash and original result for at least 48 hours. An in-flight duplicate returns 409 and changed input returns 422. |
| AMB-04 | How does TopUpNet report a result? | Working choice | Authenticate POST /api/v1/callbacks/topupnet. Match the payment reference and deduplicate by biller and callback reference. Serialize the final posting even if event IDs differ. |
| AMB-05 | When does the daily cap reset? | Working choice | Use midnight in Africa/Cairo, with UTC storage. Count principal for completed payments and outstanding holds initiated that day once each. Remove released amounts. |
| AMB-06 | How is money rounded? | Working choice | Exact decimal is mandatory. Use decimal(18,2) for posted money and half-even rounding for computed charges and commissions. Preserve higher precision for rates. |
| AMB-07 | Which fee wins? | Working choice | A selected promotion covers both configured calendar dates and overrides the standard fee and minimum. Reject overlapping active promotions for different billers. |
| AMB-08 | Who pays promotional commission? | Derived rule | Commission is 40% of the charged fee. A zero fee produces zero commission. Never add it to the customer’s total. |
| AMB-09 | How is a race resolved? | Working choice | Within one SQL Server transaction, serialize the payer check, reserve, usage record and balanced postings. Keep the provider call outside the database transaction. |
| AMB-10 | What follows the last retry? | Brief §2.5–2.6 | The state remains Unknown. Mark it for reconciliation and keep funds held. Only definitive evidence permits Completed or Failed. |
| AMB-11 | What if settlement conflicts? | Brief §2.7 | Report a settled reference with a local failure to support. Do not reopen a terminal state or silently change balances. Incomplete files cannot prove absence. |
| AMB-12 | Can a completed payment change? | Working choice | Completed is terminal. If optional FR-27 is built, manage approval and any compensation on a separate request with its own audit link. |
| AMB-13 | Is NetCo required? | Brief FR-15 | The three live providers are required. Batch NetCo is optional in the final system. Keep the required internet fee rule independently testable. |
| AMB-14 | What counts toward velocity? | Working choice | Persist distinct attempts by account in a rolling 60-second window. Ignore same-key retries. Expiring a velocity block must not remove an independent support block. |

## 10. Traceability

The companion requirements-traceability.md maps each story to its three acceptance scenarios, owning module and applicable hard cases. The editable design sources are under docs/design/.

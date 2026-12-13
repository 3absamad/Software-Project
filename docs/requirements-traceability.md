# PayLink | Requirements traceability

The story identifiers refer to [requirements.md](requirements.md). Priorities follow the original brief. Each scenario name points to its Given, When and Then clauses. The owners below are implementation assignments, not evidence that the feature runs. All 28 specifications are mapped. No end-to-end FR is verified by the four starter contract tests. FR-27 and FR-28 are optional.

| FR | Priority | Story | Module | Acceptance scenarios | Hard cases | Owner | Runtime |
| --- | --- | --- | --- | --- | --- | --- | --- |
| FR-1 | Must | US-01 | Accounts and Wallet | 1. Successful Registration · 2. Duplicate Account Rejection · 3. Enforcement of Basic Daily Cap | — | M1 | BLOCKED |
| FR-2 | Should | US-02 | Accounts and Wallet | 1. Submission and Verification Upgrade · 2. Invalid National ID Rejection · 3. Immediate Boundary Expansion | — | M1 | BLOCKED |
| FR-3 | Must | US-03 | Accounts and Wallet | 1. Distinction Between Available and Held Balances · 2. Paginated Transaction History · 3. Mathematical Ledger Invariant | HC4 | M1 | BLOCKED |
| FR-4 | Must | US-04 | Accounts and Wallet | 1. Simulated Payment Card Top-Up · 2. Agent Physical Cash Top-Up · 3. Invalid Negative or Zero Top-Up | — | M1 | BLOCKED |
| FR-5 | Must | US-05 | Accounts and Wallet | 1. Ledger Creation on Every Money Movement · 2. Strict Immutability Guarantee · 3. Balance Derivation from Ledger Lines | HC4 | M1 | BLOCKED |
| FR-6 | Must | US-06 | Biller Catalog | 1. Admin Adds New Biller Service · 2. Admin Disables Existing Service · 3. Unauthorized User Rejection | HC8 | M3 | BLOCKED |
| FR-7 | Must | US-07 | Biller Catalog | 1. Fetch Active Biller Directory · 2. Dynamic Parameter Schema Retrieval · 3. Client Input Validation | — | M3 | BLOCKED |
| FR-8 | Must | US-08 | Payment Processing | 1. Successful Inquiry with Fee Breakdown · 2. Biller Inquiry Failure · 3. Zero Debt Bill Inquiry | — | M2 + M3 | BLOCKED |
| FR-9 | Must | US-09 | Payment Processing | 1. Successful Bill Settlement · 2. Insufficient Available Balance Rejection · 3. Single Payment Boundary Enforcement | HC1, HC4 | M2 + M1 | BLOCKED |
| FR-10 | Must | US-10 | Payment Processing | 1. Identical Completed Retry Returns Cached Response — Hard Case 1 · 2. In-Flight Concurrent Duplicate Rejection · 3. Payload Mismatch with Same Key | HC1 | M2 | BLOCKED |
| FR-11 | Must | US-11 | Payment Processing | 1. Valid Linear Payment Progression · 2. Rejection of Illegal State Transition · 3. Terminal State Immutability | HC2, HC3, HC6 | M2 | BLOCKED |
| FR-12 | Must | US-12 | Payment Processing | 1. Hold Placement Decrements Available Balance · 2. Automated Hold Release on Biller Refusal — Hard Case 3 · 3. No Hold Placed on Initial Rejection | HC2, HC3, HC4 | M2 + M1 | BLOCKED |
| FR-13 | Must | US-13 | Payment Processing | 1. 10-Second Timeout Transitions to Unknown — Hard Case 2 · 2. Automated Re-Query Schedule at 1, 5, and 15 Minutes · 3. Exhaustion of Retries Awaits Reconciliation | HC2 | M2 + M3 | BLOCKED |
| FR-14 | Must | US-14 | Biller Integration | 1. Initial Acknowledgment of Asynchronous Dispatch · 2. Callback Execution Transitions Payment to Completed · 3. Duplicate Callback Suppression — Hard Case 6 | HC6 | M3 + M2 | BLOCKED |
| FR-15 | Must | US-15 | Biller Integration | 1. ElectroCo REST/JSON Adapter · 2. AquaCo SOAP/XML Adapter · 3. TopUpNet Asynchronous Adapter | HC3, HC8 | M3 | BLOCKED |
| FR-16 | Must | US-16 | Fees and Commissions | 1. Fixed Utility Fee Calculation · 2. Percentage and Tiered Fee Calculation · 3. Promotional Zero-Fee Campaign | — | M2 | BLOCKED |
| FR-17 | Should | US-17 | Fees and Commissions | 1. Successful Agent Assisted Payment · 2. Commission Crediting on Completion · 3. Zero Commission on Payment Failure | HC6 | M2 + M1 | BLOCKED |
| FR-18 | Must | US-18 | Fraud Checks | 1. Daily Cap Rejection for Basic Account · 2. Single Payment Ceiling Enforcement · 3. Single Payment Floor Enforcement | — | M1 + M2 | BLOCKED |
| FR-19 | Should | US-19 | Fraud Checks | 1. Within Velocity Threshold · 2. Sixth Payment Triggers Velocity Lockout · 3. Automatic Unlocking After 10 Minutes | — | M1 | BLOCKED |
| FR-20 | Must | US-20 | Payment Processing | 1. Search by Transaction Reference · 2. Lifecycle Audit Trail Inspection · 3. Non-Existent Reference Lookup | — | M2 | BLOCKED |
| FR-21 | Should | US-21 | Accounts and Wallet | 1. Manual Account Lockout · 2. Rejection of Transactions on Blocked Account · 3. Manual Account Restoration | — | M1 | BLOCKED |
| FR-22 | Must | US-22 | Notifications | 1. Notification Dispatch on Payment Completion · 2. Notification Dispatch on Payment Failure · 3. Asynchronous Decoupling | HC3, HC5 | M4 | BLOCKED |
| FR-23 | Should | US-23 | Notifications | 1. Transient Failure Retry · 2. Final Exhaustion to Undelivered — Hard Case 5 · 3. Zero Impact on Financial Ledger | HC5 | M4 | BLOCKED |
| FR-24 | Should | US-24 | Fees and Fraud Checks | 1. Updating Fee Parameters at Runtime · 2. Modifying Daily Limits · 3. Validation of Configuration Bounds | — | M2 + M1 | BLOCKED |
| FR-25 | Must | US-25 | Accounts and Wallet | 1. Capturing Money Movements · 2. Capturing Administrative Changes · 3. Tamper-Evident Log Architecture | HC7 | M1 + all | BLOCKED |
| FR-26 | Should | US-26 | Reconciliation | 1. Clean Settlement File Match · 2. Discrepancy Detection on Failed Payment — Hard Case 7 · 3. Missing Biller Record Detection | HC7 | M4 + M2 | BLOCKED |
| FR-27 | Could | US-27 | Payment Processing | 1. Customer Submits Refund Request · 2. Support Approval Executes Compensatory Ledger Credit · 3. Support Rejection Leaves Payment Completed | — | Optional | Deferred |
| FR-28 | Could | US-28 | Payment Processing | 1. Daily Aggregated Financial Query · 2. Biller Failure Rate Breakdown · 3. Reconciliation with Underlying Ledger Sums | — | Optional | Deferred |

## Eight mandatory test cases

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

## Measurement dependencies

These are the six measurements required by section 3.3. Each needs evidence from a running system. Missing observations are not zero values.

| Target | Relevant FRs | Owner | Required evidence | Status |
|---|---|---|---|---|
| NFR-01 | FR-5, FR-9, FR-10, FR-12, FR-14 | M1 + M2 | HC1/4/6, number of double charges and minimum balance from actual ledger | BLOCKED |
| NFR-02 | FR-9, FR-15 | M3 | Per-second successful completions for one minute with three mock billers available | BLOCKED |
| NFR-03 | FR-13, FR-14, FR-15 | M3 | Healthy-provider outcomes before and during one outage | BLOCKED |
| NFR-04 | FR-6, FR-15 | M3 | HC8, actual file diff and provider regression runs | BLOCKED |
| NFR-05 | FR-5, FR-21, FR-24, FR-25 | M1 | Matched and total audit links for movements and admin changes | BLOCKED |
| NFR-06 | FR-5, FR-11, FR-16, FR-18 | M4 | Nonempty domain report with covered and executable lines from CI | BLOCKED |

## Hard-case test owners

M2 owns HC1, HC2 and HC3. M1 owns HC4. M4 owns HC5 and HC7. M3 owns HC6 and HC8. All eight are pending actual API, SQL and mock integrations. The corrected [review](phase1-review.md) separates verified design work from implementation.

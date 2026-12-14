# PayLink | Decision register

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

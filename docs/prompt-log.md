# PayLink | AI prompt log

[Phase 1](#recorded-phase-1-entries) · [Source prompts](#phase-1-source-prompts) · [Phase 2](#phase-2-m4-supplement)

## Phase 1 review

**Review by Youssef with Astra.** I used Astra to review the complete Phase 1 submission against the student brief. This included the requirements, traceability matrix, design diagrams, Docker and CI setup, and prompt log. See the [review notes](phase1-review.md) and [design corrections](design/diagram-review.md).

Each date refers to the original interaction in Antigravity. The model column distinguishes the original response from the later Astra review. The seven prompts below are edited summaries. The [source prompts](#phase-1-source-prompts) preserve the recorded wording and identify the three existing paraphrases.

## Feedback that changed the work

- Entries 2 and 3 distinguish eight payment states from nine transitions. The corrected prompt asked for a direct check against the state table.
- Entries 4 and 5 correct the priority totals to 19 Must, 7 Should and 2 Could by checking every row against the assignment.
- Entries 6 and 7 replace account inheritance with a unified account and role profiles. They also clarify that ledger postings determine balances.
- Entry 1 records a failed extraction approach. It does not count as an incorrect domain answer.

## Recorded Phase 1 entries

| Date | Author | Stage | Tool and model | Prompt | Summary of answer | Verdict and why |
|---|---|---|---|---|---|---|
| 2026-11-24 | Youssef | **01 · Brief analysis**<br>Requirements | **Review** · Astra<br>**Original** · Claude Sonnet 4.6 (Thinking) | Review the PayLink brief as a requirements analyst. Map Criteria 1 and 2 to deliverables, file locations and open decisions. Inspect the workspace without changing it. | Manual decoding of the PDF fonts produced unreadable text. | **Rejected.** I could not verify a single business rule against the extracted text. I requested a page-by-page visual review. |
| 2026-11-24 | Youssef | **02 · Source verification**<br>Requirements | **Review** · Astra<br>**Original** · Claude Sonnet 4.6 (Thinking) | Render the PDF and inspect every page, including tables and diagrams. List unreadable sections explicitly and leave missing information unresolved. | The visual review covered 16 pages and identified the deliverables. It described the payment lifecycle as having nine states. | **Accepted with a correction.** The pages were readable. I asked for a separate count of states and transitions in entry 3. |
| 2026-11-24 | Youssef | **03 · Payment lifecycle**<br>Requirements | **Review** · Astra<br>**Original** · Gemini 3.8 Flash (High) | Audit section 2.5 against the nine-state claim. Separate confirmed rules from proposed decisions on account roles, idempotency keys and callback URLs. Keep the design technology independent. | The revised count was eight distinct states and nine transitions. The response also identified three provisional design decisions. | **Fixed.** I counted distinct states separately from the arrows between them. Several transitions lead to the same state. |
| 2026-11-24 | Youssef | **04 · Requirements pack**<br>Requirements | **Review** · Astra<br>**Original** · Gemini 3.8 Flash (High) | Convert all 28 functional requirements into Given/When/Then stories. Preserve the brief’s priorities and link each story to its rules, hard cases and acceptance criteria. | The generated stories and traceability matrix agreed. The completion summary reported 18 Must, 8 Should and 2 Could. | **Rejected.** The summary understated Must by one and overstated Should by one. The total of 28 hid the error. |
| 2026-11-24 | Youssef | **05 · Priority audit**<br>Requirements | **Review** · Astra<br>**Original** · Gemini 3.8 Flash (High) | Reconcile the two priority counts against section 3.2. Check FR-1 through FR-28 individually, correct inconsistent artifacts and report the verified totals before starting the design pack. | The audit confirmed 19 Must, 7 Should and 2 Could. It added an itemized summary and regenerated the requirements PDF. | **Fixed.** I checked each priority against its source row. Matching totals alone would miss swapped priorities. |
| 2026-11-24 | Youssef | **06 · UML design**<br>Design | **Review** · Astra<br>**Original** · Gemini 3.8 Flash (High) | Produce six editable PlantUML diagrams from the approved requirements and decisions. Check that account roles, payment states and wallet balances agree across the class, ER and sequence diagrams. | The class diagram used inheritance for customer and agent roles. The ER diagram stored profile fields on the account. The wallet’s balance source was unclear. | **Rejected.** Both models conflicted with the account composition decision in `AMB-02`. The diagrams also left readers unsure which balance to trust. |
| 2026-11-24 | Youssef | **07 · Model alignment**<br>Design | **Review** · Astra<br>**Original** · Gemini 3.8 Flash (High) | Apply `AMB-02` consistently across the class and ER diagrams. Model role profiles by composition and explain how ledger entries determine wallet balances. Review all six diagrams and list the changes. | The revision separated the customer and agent profiles, clarified balance projections and documented the design corrections. | **Fixed.** One account can hold role-specific profiles. Ledger entries remain authoritative when a displayed balance needs to be reconciled. |

## Phase 1 source prompts

Expand an entry to see its prompt and the original assessment. The requests refer to the PDF available at the time. The repository now contains the [student brief](brief/) in Word format.

<details>
<summary>01 · Brief analysis · Recorded wording</summary>

2026-11-24 · Youssef · Antigravity (Claude Sonnet 4.6 (Thinking))

> "I am starting my PayLink university project. The official assignment PDF is inside the current workspace. Before doing any implementation: 1. Read the complete assignment PDF. 2. Inspect the current workspace and its files. 3. Explain what Criterion 1 (Requirements Pack) and Criterion 2 (Design Pack) require. 4. Identify all required deliverables and their expected file locations. 5. Identify ambiguities and important business rules. 6. Propose a clear implementation plan. Do not create, delete, or modify any files yet. Use the assignment PDF as the source of truth. Do not invent requirements. Wait for my approval before starting implementation."

**Original answer summary**

Attempted to extract text from the PDF using custom Python stream and `ToUnicode` CMap decoding, producing garbled character fragments.

**Original assessment**

**Rejected:** Failed technical approach — the PDF used custom glyph encodings that manual stream parsing could not decode reliably, preventing the AI from reading the brief.

</details>

<details>
<summary>02 · Source verification · Recorded wording</summary>

2026-11-24 · Youssef · Antigravity (Claude Sonnet 4.6 (Thinking))

> "Stop trying to decode the PDF fonts manually. Try a simpler approach: 1. Render the PDF pages as images and visually inspect them. 2. If PDF rendering is unavailable, use another installed PDF reader or extraction tool. 3. Read the document page by page, including tables and diagrams. 4. Do not guess or invent any missing content. If you still cannot read the PDF, tell me exactly which pages you cannot access and ask me for an alternative copy. Do not start implementation until you have successfully understood the assignment."

**Original answer summary**

Rendered all 16 PDF pages to PNG images using Ghostscript, inspected every page visually, and produced an analysis of Criterion 1, Criterion 2, business rules, and ambiguities.

**Original assessment**

**Accepted (with state-count error caught in Entry 3):** Visual inspection recovered from the failed text-extraction approach, though the analysis mistakenly called Section 2.5 a "9-state" machine.

</details>

<details>
<summary>03 · Payment lifecycle · Recorded wording</summary>

2026-11-24 · Youssef · Antigravity (Gemini 3.8 Flash (High))

> "Thanks for the analysis. Here are my answers: 1. Programming Language: We have not selected a programming language yet. The assignment says this decision will be finalized after Phase 1, so do not choose or implement a backend language now. Keep the requirements and diagrams technology-independent wherever possible. 2. Agent Account Type: No decision has been made. Analyse both approaches (separate account type vs role-based account) and recommend the better option for PayLink. Document the recommendation as a proposed assumption, not as an established business rule. 3. Idempotency Key: No decision has been made. Propose a safe and practical approach, including who generates the key, its scope, storage, and duplicate-request behaviour. Document it as a proposed assumption. 4. TopUpNet Callback URL: No decision has been made. Analyse whether a static or per-request callback URL is more appropriate. Recommend one and document the reasoning as a proposed assumption. Important instructions: Do not silently turn assumptions into confirmed requirements. Keep unresolved decisions clearly documented in the ambiguity log. Do not invent details that are not supported by the assignment. Continue with Criterion 1 and Criterion 2 only for now. Include the required AI prompt log and document actual AI mistakes and corrections honestly. Do not start backend implementation or choose a programming language. Before implementing, show me your recommendations for the three unresolved design decisions and wait for my approval. Also, verify every number, payment state, transition, and functional requirement against the original PDF before using it. In particular, verify the claimed 9-state payment machine directly from section 2.5."

**Original answer summary**

Re-checked Section 2.5 (Pages 4–5), corrected the AI's earlier state count to **8 distinct states and 9 transitions**, verified all Section 2.6 numbers, and proposed provisional assumptions for Agent Account, Idempotency Key, and TopUpNet Callback URL.

**Original assessment**

**Fixed:** Direct verification against Section 2.5 corrected the AI's incorrect "9-state" claim and kept all unresolved architectural choices clearly documented as proposed assumptions.

</details>

<details>
<summary>04 · Requirements pack · Paraphrased</summary>

2026-11-24 · Youssef · Antigravity (Gemini 3.8 Flash (High))

> *Paraphrased from available conversation history:* Role-based prompt instructing the AI to implement Criterion 1 (Requirements Pack) for PayLink using the Student Brief PDF, covering Tasks 1–10 (Problem Summary, Stakeholders, all 28 FRs as Given/When/Then user stories preserving Must/Should/Could priorities, Business Rules, Biller Requirements, 8-state Payment Lifecycle, 6 measurable NFRs, 8 Hard Cases, Ambiguity Register, and Traceability Matrix) and creating `/docs/requirements.md`, `/docs/requirements.pdf`, `/docs/requirements-traceability.md`, and `/docs/requirements-decisions.md`.

**Original answer summary**

Generated all four Criterion 1 files with 28 Given/When/Then user stories, 6 NFRs, 8 hard cases, and 14 ambiguity decisions, but the completion report misstated the priority totals as "18 Must, 8 Should, 2 Could".

**Original assessment**

**Rejected (inconsistency in report):** The user stories and traceability table had the true counts, but the AI's completion report contradicted its earlier analysis by reporting 18 Must and 8 Should instead of 19 Must and 7 Should.

</details>

<details>
<summary>05 · Priority audit · Recorded wording</summary>

2026-11-24 · Youssef · Antigravity (Gemini 3.8 Flash (High))

> "Good work completing Criterion 1. Before moving to Criterion 2, perform one focused verification: 1. Re-open Section 3.2 of the original assignment PDF. 2. Verify the exact priority of every functional requirement from FR-1 to FR-28. 3. I noticed an inconsistency: your earlier analysis listed 19 Must, 7 Should, and 2 Could, while your completion report claims 18 Must, 8 Should, and 2 Could. 4. Determine the correct classification directly from the PDF. 5. Update requirements.md, requirements.pdf, and requirements-traceability.md wherever necessary. 6. Make sure all 28 functional requirements remain covered and correctly prioritised. Do not guess or preserve an incorrect count just to match the completion report. After correcting this, proceed directly with Criterion 2 and create all six editable diagrams in `/docs/design/`. Follow the original assignment and the approved provisional assumptions. Do not ask me for another approval unless you encounter a genuinely blocking issue. After completing the diagrams, validate their consistency with the Requirements Pack and report the results. Do not start backend implementation."

**Original answer summary**

Re-opened rendered pages 7–9 of the PDF, verified the exact totals are **19 Must, 7 Should, 2 Could**, added an authoritative 28-row summary table in Section 3.1 of `/docs/requirements.md`, and recompiled `/docs/requirements.pdf`.

**Original assessment**

**Fixed:** Direct re-verification against Section 3.2 eliminated the priority count inconsistency across `/docs/requirements.md`, `/docs/requirements-traceability.md`, and `/docs/requirements.pdf`.

</details>

<details>
<summary>06 · UML design · Paraphrased</summary>

2026-11-24 · Youssef · Antigravity (Gemini 3.8 Flash (High))

> *Paraphrased from available conversation history:* Role-based prompt instructing the AI to implement Criterion 2 (Design Pack) in PlantUML using the Student Brief PDF, `/docs/requirements.md`, and Criterion 1 decisions, generating `/docs/design/use-case.puml`, `domain-class.puml`, `sequence-pay-bill.puml`, `sequence-refund-failed-payment.puml`, `payment-state.puml`, `er-diagram.puml`, `README.md`, and `diagram-review.md`, with cross-diagram consistency checks and honest AI error documentation.

**Original answer summary**

Generated all six PlantUML diagrams, `README.md`, and `diagram-review.md`, but `domain-class.puml` modeled `Customer` and `Agent` as subclasses of an abstract `Account`, `er-diagram.puml` collapsed profile fields into `accounts`, and `Wallet` cached balances vs. ledger truth were unclear.

**Original assessment**

**Rejected:** The class diagram contradicted the agreed unified `Account` + `CustomerProfile`/`AgentProfile` composition assumption (`AMB-02`), creating a mismatch with the ERD and leaving ledger projection semantics ambiguous.

</details>

<details>
<summary>07 · Model alignment · Paraphrased</summary>

2026-11-24 · Youssef · Antigravity (Gemini 3.8 Flash (High))

> *Paraphrased from available conversation history:* Correction prompt identifying three consistency issues in the Design Pack and instructing the AI to: (1) refactor `domain-class.puml` to use the unified `Account` + `CustomerProfile`/`AgentProfile` composition model instead of inheritance; (2) align `domain-class.puml` and `er-diagram.puml` (including non-persistent vs. persistent concept separation); (3) clarify `Wallet` cached balance projections vs. authoritative `LedgerEntry` records and reconciliation; and (4) validate all six `.puml` files, update `diagram-review.md` and `README.md`, and report exact modified files and validation results.

**Original answer summary**

Refactored `/docs/design/domain-class.puml` to a concrete `Account` composed with `CustomerProfile` and `AgentProfile`, normalized `/docs/design/er-diagram.puml` to 21 tables (adding `customer_profiles`, `agent_profiles`, and `notification_attempts`), clarified `Wallet` cached projections vs. authoritative `LedgerEntry` records in `/docs/design/README.md`, and logged `AI-ERR-08`–`AI-ERR-10` in `/docs/design/diagram-review.md`.

**Original assessment**

**Fixed:** Resolved all three cross-diagram consistency issues, aligned `domain-class.puml` and `er-diagram.puml`, and documented the exact corrections in `/docs/design/diagram-review.md`.

</details>

## Evidence boundary

Three DevOps descriptions were reconstructed from files. They are retained in [the historical notes](phase1-devops-notes.md) and excluded from the seven recorded entries. The original authors can confirm them against their own chat history. Do not infer the model, date or original wording from a file timestamp.

The Phase 2 section draws on individual evidence files. Its totals exclude the seven Phase 1 entries and the subsequent Astra review.

## Phase 2 M4 supplement

The [M4 evidence log](evidence/M4.md) records the requests, failures and fixes separately from the Phase 1 entries. The team report owner can consolidate these after review.

## Phase 2 integration review

2026-12-17, M1, ChatGPT (Codex). Request (translated): bring the team's main branch into the wallet branch. Compared b4aa7d1 with 232a682. Proposed module registrations, MVC antiforgery support, internal biller mocks and temporary test SQL. Review pending with M2 and M4. Migration execution and test results require independent verification.

## Phase 2 | Cross-team review at 07dd67a

Seven interactions reproduced from docs/evidence/M2.md through M4.md. Count each row once. Five entries include a correction or rejection. The M4 responses combine answer and rationale. These are author summaries, not verbatim transcripts. Model revisions were not recorded for Codex. Earlier entries are retained and excluded from this count.

**Youssef · M3.** The three M3 prompts are structured paraphrases. See the [translated requests and test evidence](evidence/M3.md#m3-requests-and-evidence).

| Date | Author | Stage | Tool | Request | Answer summary | Decision |
|---|---|---|---|---|---|---|
| 2026-12-17 | M2 | Design & Pricing | Antigravity (`Gemini 4 Hydrogen (High)`) | Implement M2 assignment per `docs/team/M2-Payments.md`, starting with `PaymentStateMachineTests` RED -> GREEN -> REFACTOR and Strategy pricing. | Initial `PricingService` queried `PayLinkDbContext` directly (`db.Set<FeeRule>()`) and rejected `0.00` bill inquiries inside `QuoteAsync`. | **Fixed:** Extracted `IPricingStore`/`EfPricingStore` so pricing logic and date boundaries test cleanly without SQL Server, and updated `InquiryService` to return `0.00` quotes for already-settled bills matching `client/paylink.py` and `US-08`. |
| 2026-12-17 | M2 | Payment Orchestrator & Persistence | Antigravity (`Gemini 4 Hydrogen (High)`) | Implement `PaymentOrchestrator`, `EfCheckoutStore`, outbox staging, and `PaymentRetryWorker` matching M1/M3/M4 contracts. | Initial `EfCheckoutStore` combined `FromSqlInterpolated(... WITH (UPDLOCK, HOLDLOCK))` with `.Include(p => p.History)`, and considered emitting `Refunded` on refusal outbox events. | **Fixed:** Split `FindPaymentForUpdateAsync` to lock the `Payment` row first and load `History` via `db.Entry(payment).Collection(...).LoadAsync`, and aligned refusal outbox events to emit `PaymentState.Failed` with `FailureReason` so M4's `PaymentNotificationHandler` sends SMS and push notifications instead of ignoring `Refunded`. |
| 2026-12-16 | Youssef | **M3 · AquaCo**<br>TDD and Adapter | OpenAI Codex | As a .NET engineer, start with a failing xUnit test for an AquaCo overpayment. Map an explicit SOAP rejection to `Refused` and preserve its reason. Keep ambiguous replies `Inconclusive`. Show the test, minimal fix and refactor separately. | Codex implemented the refusal mapping, then extracted XML parsing into `AquaCoPaymentResponse`. The adapter translates the parsed status into a shared `Outcome`. | **Accepted.** A malformed response could conceal a successful charge. I kept it inconclusive and isolated XML changes from payment policy. All 17 AquaCo tests passed at `56321bf`. |
| 2026-12-17 | Youssef | **M3 · TopUpNet**<br>HTTP integration | OpenAI Codex | As an integration engineer, verify two failure cases over HTTP. Simulate a stale AquaCo quote and deliver the same signed TopUpNet callback twice. Report the refusal reason, delivery count and resolver calls separately. | The first test host registered controllers but omitted route mapping. The mock accepted the top-up, then the callback timed out. | **Fixed.** Direct controller tests bypass routing. After adding `app.MapControllers()`, the HTTP test at `435a11c` recorded two deliveries and one resolver call. SQL settlement still needed a separate check. |
| 2026-12-17 | Youssef | **M3 · ElectroCo v2**<br>Regression testing | OpenAI Codex | As a test engineer, propose a fast regression plan for ElectroCo v2. Verify that a bill of EGP 350 plus a fee of EGP 2.50 sends exactly 35,000 piasters. Separate per-edit checks from the full pre-review run. | Codex recommended checking the signed HTTP requests and running 24 gateway and registry tests after edits, followed by the full Release suite before review. | **Accepted.** The HTTP check exposed a v1 route and verified the principal in piasters after the fix. The wider run covered regressions beyond the adapter. All 90 tests passed at `f643cb8`, including the 24 focused cases. |
| 2026-12-16 | M4 | Integration | OpenAI Codex | Continue independent M4 work before teammates finish. | Added RabbitMQ and isolated delivery queues. Fixed the earlier direct registration of reconciliation before IPayments existed. Protected routes explicitly report unavailable authentication. | Fixed dependent registration |
| 2026-12-16 | M4 | Testing | OpenAI Codex | Add and run tests and measure coverage. | Rejected the original assumption that checking only reference, amount and status was sufficient. Two failing examples demonstrated that conflicting provider and date fields could reach payment resolution. Added validation and reran tests. | Rejected incomplete validation |

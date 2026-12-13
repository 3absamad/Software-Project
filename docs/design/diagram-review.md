# Design review and AI corrections

## Historical feedback

The Phase 1 [prompt log](../prompt-log.md) records an incorrect nine-state claim, the earlier account inheritance model and the ambiguity around directly stored balances. The original review also identified missing hold and ledger grouping, a conflated dispute process, missing input schemas, callback tracking and settlement batches. These are design observations. A previous “passed” label cannot establish that a transaction, constraint or test ran.

## Corrections verified against the supplied baseline

| Finding | Change | How to verify |
|---|---|---|
| The original class diagram failed PlantUML at line 88. The wallet note appeared before the class declaration. | Move the note after the class. Keep Account composed with CustomerProfile and AgentProfile. | Render domain-class.puml and inspect the composition and note. |
| The old domain model required a hold for every payment. | A payment can have zero or one hold. A failed screening has none. | Compare the class and ER multiplicities with US-12 scenario 3. |
| The old requirements introduced an additional payment state after retries. | Keep Unknown and track waiting for reconciliation as metadata. | Compare T6–T8, US-13 and HC2. |
| An optional dispute could change Completed to Refunded. | A dispute has a separate request and compensation. Only Failed can become Refunded. | Compare US-27, T9 and the refund sequence. |
| A prior review incorrectly grouped timeout with refusal. | Only verified nonpayment permits release. A timeout keeps funds held. | Compare both sequence diagrams and HC2/HC3. |
| The original payment sequence could continue after a replay or rejected screening. | Explicit break fragments stop both paths before dispatch. Claim the key atomically. | Inspect the two breaks and corresponding stored result. |
| The original release sequence wrote balances directly and used an independent notification call. | Use balanced entries, a conditional release, one transaction and a post-commit message. | Inspect the release branch and rollback branch. |
| Support approval was labeled with a nonstandard extension and treated as part of submitting the dispute. | Model the support review separately. Show commission only when confirmed. | Inspect use-case.puml and actor associations. |
| The schema used PostgreSQL types despite an existing SQL Server provider. | Use SQL Server identifiers, dates, bit flags, money precision and JSON text. Add quote and history tables and a reason for audit entries. | Count the 23 ER entities. Compare the schema and data ownership list. |
| The earlier diagrams omitted callback classes and allowed multiple payments per key. | Add callback, inquiry and history concepts. Limit each key record to one payment and document uniqueness. | Compare class and ER relationships and HC1/HC6. |
| Some settlement records have no local match. | Permit an absent linked payment and many records per payment across batches. Flag conflicts for review. | Inspect the optional association and HC7. |

## Second review

The callback path now authenticates before claiming a delivery and distinguishes a repeated callback from the first durable result. Payment Processing rechecks the state under lock so a later query and callback cannot both authorize a posting in the design. The failed-payment sequence closes the investigation transaction explicitly. The class diagram now links a quote to its agent and models the history actor and key owner. The ER diagram removes the unsupported agent float default, names the audit actor requirement and clarifies balanced postings.

PlantUML 1.2026.9 generated all six SVG previews during the December review. This verifies source rendering. Financial behavior, concurrency, delivery and deployment require running the implementation tests.

# Integration handoff

M2 is the assigned reviewer. Open a PR from feature/m1-wallet to the team-agreed integration target; do not assume main. M2 uses IWallet.TryHoldAsync(Order, ct), CaptureAsync(Order, ct), ReleaseAsync(Order, reason, ct) inside its scoped SQL transaction and owns SaveChanges/commit and payment states. Rejected fraud attempts that must persist need a committed transaction. IAudit.Record(AuditItem) stages audit data. Coordinate real payment race and dispatch counts with M2/M3.

M3: use the documented cookie/CSRF login and claims, coordinate synthetic privileged fixtures and real biller integration. M4: own host/pipeline edits, SQL test provisioning via PAYLINK_TEST_SQL, domain coverage filter and deployment. M1: after mappings merge, generate incremental EF migrations, review schema/ERD and verify empty database plus repeat update. Do not independently merge teammate branches or reset databases.

Before final submission: run HC4 (one Completed, one Rejected, one dispatch, available 100, held 0), verify duplicate charges and negative balances are zero and audit linkage is 100% using actual integrated counts. Collect all four evidence files and actual Phase 2 prompt rows; preserve Phase 1 history and assemble docs/final together.

Review talking points: why SQL locks rather than process-local locks; why ledger postings sum to zero; why idempotency precedes fraud attempt counting; why payment state belongs to M2; why local coverage differs from integrated CI.

# Compose SQL identity handoff (M1 and M4)

Build the new API image before using this configuration. The one-shot migrate service shares the API image tag. It runs EF migrations with the bootstrap SQL credential, creates a login if absent, verifies its password and grants explicit table permissions. It exits before serving HTTP. The API only mounts the separate runtime SQL credential. Both credential volumes use the existing init-env.sh filename convention. The runtime file contains the paylink_runtime password.

Keep paylink_db, sql_credential and runtime_credential together. A mismatched runtime password stops startup. Recover the matching credential through the operator. Avoid deleting volumes or resetting passwords as a deployment workaround. Use a dedicated SQL instance for each Compose project.

The runtime login inherits SELECT and INSERT on audit_logs through PayLinkAuditWriter. UPDATE and DELETE are denied by that role. The API verifies effective permissions and checks for pending migrations on startup. Changes to the table list require reviewing the explicit grants in PayLink/Data/RuntimeSql.cs. Only service_input_fields and idempotency_records receive DELETE. The audit trigger also guards direct changes. A privileged SQL administrator can change these controls.

Review the change with M4 before deployment. Confirm registration, payment, HC4, pricing, catalog edits, outbox delivery and settlement jobs using synthetic data. The HC4 test covers only part of this list. Verify upgrade against a disposable copy before deploying to a persistent database. Do not roll back to a pre-separation image without checking the matching Compose settings, migration compatibility and credentials.

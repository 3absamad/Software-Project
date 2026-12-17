# Release checklist | 18 December 2026

This package is a review copy based on the PR #9 merge. Use the original student brief as the acceptance reference.

## In parallel

- M1: confirm the original Chain of Responsibility prompt, answer and personal critique. Confirm who led requirements, architecture and DevOps in each phase and record both sets of names. Retain actual review dates. A review after merge cannot satisfy a prior-review claim.
- M2: collect HC1 dispatch count, the HC2 timer and held amount, and HC3 history plus refund and SMS. Review M1's changes, including SQL permissions.
- M3: record the video and provide the 60 one-second throughput buckets and the before/during outage comparison. See benchmarks/README.md. Use only disposable data. Before seeding, check that the driver sends a fresh CSRF token for cookie-authenticated POSTs. Verify HC6 ledger and commission effects and HC8 extension diff.
- M4: retain broker delivery attempts, HC5 status, HC7 discrepancy evidence, administrative coverage and both consumer receipts. Save the latest CI coverage artifact and the actual deploy-local log with health checks. A skipped job is not deployment evidence.

## Record an eight-minute demo

Run from the repository root with Docker Desktop. Use Python 3.10 or later. Run python scripts/demo-phase2.py --pause once for rehearsal. It builds the current tree using a unique temporary Compose project on port 18093, simulates funds, and removes its temporary volumes after completion. Do not use a production configuration. No password or API token is printed by the client. Docker may download missing layers. If port 18093 is busy, stop and check the conflicting application.

| Time | Show |
|---|---|
| 0:00-1:00 | Show the revision, three mock providers, API operation count and EGP 1,000 opening wallet. |
| 1:00-3:00 | Show ElectroCo principal, fee, Completed reference and wallet. Replay returns the same reference and balance. |
| 3:00-5:00 | Show AquaCo adjusting a fresh W-ADJUST invoice from 350 to 300 after inquiry. Show refusal, Refunded, restored funds, zero held and the actual notification if present. Inspect payment history separately for the intermediate Failed state. |
| 5:00-8:00 | Switch to the actual main deployment job. Show SHA, team runner, Compose startup, health and readiness. Explain rollback. Avoid showing secrets. |

## Review and submission

1. Edit the Markdown sources with verified results and update the PDF consistently. Keep at most 15 pages. The baseline PDF deliberately flags missing measurements.
2. Review git diff --cached --stat and git diff --cached --check. Stage only the reviewed materials, excluding local SQL. Suggested commit message is "docs: consolidate Phase 2 evidence and demo (AI: ChatGPT)".
3. Push the review branch, open a PR and obtain a teammate review before merge. Preserve the TDD commits. Recheck the merged CI, domain coverage and deployment.
4. From a fresh checkout start with docker compose up -d --build --wait --wait-timeout 240 and bash scripts/smoke.sh. Verify that the private repository and playable video are accessible to the course reviewers.
5. A maintainer should verify that no final tag exists locally or remotely. Only after review, tag the exact accepted SHA with git tag -a final APPROVED_SHA -m "PayLink Phase 2" and git push origin refs/tags/final. Do not force an existing tag. Upload the reviewed PDF and required links through the course channel.
6. Practise a 20-minute change with a regression test and a 10-minute explanation. Explain why uncertain outcomes retain holds and why replay does not double-charge.

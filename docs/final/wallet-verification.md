# M1 | Follow-up after the audit checks

This supersedes the earlier Compose runtime warning for the tested configuration. Commit 6f528b0 separates SQL migration from API startup. Local checks passed for repeat provisioning, runtime audit permissions and HC4. The API uses paylink_runtime. The elevated provisioning service exits after setup.

The disposable upgrade from 3811364 to 6f528b0 preserved historical rows. Login and payment replay succeeded with EGP 647.50 available and zero held. A new EGP 10 top-up was audited and left EGP 657.50. Reproduce with python scripts/check-paylink-upgrade.py from a full checkout with Docker and local mock images. The script builds temporary images and removes its disposable stack.

PR #9 merged 28 commits into main at 07dd67a. PayLink CI #57 was green in 5m01s. This result alone does not establish deployment, peer approval or an exact coverage percentage. ChatGPT assisted with SQL setup, verification scripts and reporting. See the review notes in the M1 evidence file.

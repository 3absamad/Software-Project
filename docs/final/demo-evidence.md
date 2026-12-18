# Integrated demo | 18 December 2026

Local Docker Compose rehearsal on the PR #9 baseline (07dd67a). The installer ran python scripts/demo-phase2.py with fresh mock state. The operator supplied the terminal capture at 01:11 Cairo time. All amounts below are EGP.

| Step | Result | Available | Held |
|---|---|---:|---:|
| Card top-up | Funded synthetic wallet | 1,000.00 | 0.00 |
| ElectroCo | Completed, 350.00 principal plus 2.50 fee | 647.50 | 0.00 |
| Same payment and key | Same reference, no second debit | 647.50 | 0.00 |
| AquaCo | Refunded after the provider refused the 352.50 quote | 647.50 | 0.00 |

ElectroCo returned PL-20261217-D0700E7874 on both submissions. AquaCo returned PL-20261217-207C9D2CFA with the reason "Payment exceeds the outstanding balance." The charge including fees was fully released. The inbox contained four Delivered entries, one SMS and one push per payment. The success notices included the total and the failure notices included the refusal reason. These are local simulated deliveries. The terminal showed PASS and cleanup reached 21/21.

The wallet and API results support HC1 and HC3. The terminal did not independently count provider requests, display the intermediate Failed history row or establish the total OpenAPI operation count. This run does not test SMS outage behavior, benchmark throughput or prove deployment from CI.

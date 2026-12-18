# Local NFR results | 18 December 2026

Revision 6189274. Disposable Docker Compose stack. The NFR runner used the scheduling and counting logic in benchmarks/payments.py with cookie sessions and CSRF headers. The local mock run does not establish deployment from CI.

## Performance | target missed

The target was at least 100 unique successful payments in every one-second interval for 60 seconds. The driver used 64 workers, 1,488 synthetic wallets and 120 scheduled ElectroCo attempts per second. The two-second warmup is excluded.

| Outcome | Count |
|---|---:|
| Scheduled in measurement phase | 7,200 |
| Excluded before inquiry due to driver queue delay over one second | 6,122 |
| Completed outside the window | 84 |
| Unique completions inside the window | 994 |

The mean was 16.567 payments/s. The minimum was zero. The 994 count follows from 7,200 minus 6,122 minus 84. A queued attempt is not a declined payment. These observations do not isolate server capacity from client and machine constraints.

## Resilience | observed scenario passed

ElectroCo and AquaCo each completed one payment before TopUpNet stopped and one during its outage. The temporary TopUpNet service restarted. The wallet closed with EGP 590 available and zero held. This sample covers one provider outage and four payments.

Source: local terminal output for plnfrfce7470fae92. ChatGPT assisted with the runner and reporting.

## Unique completions by second

| Seconds | Counts in chronological order |
|---|---|
| 1-10 | 0, 0, 0, 1, 1, 6, 7, 16, 13, 16 |
| 11-20 | 27, 19, 24, 21, 20, 18, 21, 22, 19, 15 |
| 21-30 | 22, 17, 11, 10, 11, 22, 19, 14, 30, 20 |
| 31-40 | 24, 22, 21, 6, 25, 17, 17, 16, 27, 17 |
| 41-50 | 14, 25, 17, 11, 14, 21, 21, 14, 23, 21 |
| 51-60 | 14, 13, 24, 16, 6, 14, 26, 17, 15, 34 |

Documented v1 operations counted by the runner: 27.

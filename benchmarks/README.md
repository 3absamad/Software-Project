# NFR-02 payment benchmark

See the [earlier local run](../docs/final/nfr-results.md) for the measured shortfall on revision `6189274`. The client session fix is not a throughput improvement claim. Run a fresh benchmark on the integrated stack to measure the current revision.

## Workload and setup

Use a disposable local database, the integrated API, fresh ElectroCo mock state and synthetic credentials. Confirm the API's active version is v2 with the signing key configured, no artificial provider delay and the normal fee. Verify the client contract first. Record API revision, CPU and memory, runtime, SQL edition, mock settings and deployment method in the stack description. Do not put secrets in the description.

The default run schedules 120 inquiry/payment pairs per second. It starts with 2 seconds of warmup and then measures 60 seconds. The 7,440 attempts use 1,488 different accounts in rotation with at most five attempts per account, including warmup. Five standard bills cost EGP 1,762.50 including fees and use EGP 1,750.00 of the EGP 5,000 Basic principal limit. The driver retains the original velocity rule. Each meter, inquiry and idempotency key is used once. No payment retries are issued.

The seed command creates accounts and adds EGP 2,000 in simulated funds to each. It is a separate, explicit operation. Run only on an isolated mock stack. If setup stops, inspect existing users before restarting. Use a fresh phone and meter range for subsequent runs and keep seed and run options identical.

```bash
mkdir -p artifacts
read -rs PAYLINK_TEST_PASSWORD
export PAYLINK_TEST_PASSWORD
driver=(python3 -B benchmarks/payments.py --local-mocks --base http://127.0.0.1:8080)
"${driver[@]}" seed
# Supply an accurate deployment description when prompted.
read -r -p "Stack and hardware: " stack
"${driver[@]}" run --stack "$stack" --output artifacts/electroco-run.json
unset PAYLINK_TEST_PASSWORD
```

Before the full run, use a separate small trial with both commands by appending `--seconds 3 --rate 5 --warmup 0 --first-phone 01070000000 --first-meter 6000000000`. Give the trial its own output file. A short run cannot satisfy the target. Use the default 64 workers initially. Record changes made with `--workers`. Never include setup or trial activity in the final count.

## Reading the output

- The clock is monotonic. Each bucket uses the time the client receives a completed payment response. Warmup requests, late arrivals, repeated references, missing references and non-completed payments do not contribute. No credit is given for a pending acknowledgement. Logins and wallet preflight occur before warmup. Inquiry time affects throughput. The reported p50, p95 and p99 cover successful payment POST latency only.
- The JSON reports one count per second, the minimum, average, totals, exclusions, warmup errors, client environment and elapsed time including drain. A 60-second run exits with status 1 if any bucket falls below 100. Report the actual result even if below target. Inspect exclusions separately. Throughput alone does not establish financial correctness.
- The generator opens a connection per HTTP operation. Client CPU, sockets, scheduling and SQL resources can limit the result. Queue delays over one second are counted as driver errors. Check both client and server metrics before attributing bottlenecks.
- Retain the output under `artifacts/` for review. Copy only reviewed, non-sensitive measurements to the team report. Reconcile unique completed references and posting counts against M2 and M1 before claiming financial correctness.

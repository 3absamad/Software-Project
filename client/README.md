# Local PayLink CLI

Use Python 3.10+ from the repository root. No packages are required. Use synthetic data on a disposable local stack only. The CLI accepts a loopback origin, never follows redirects and prompts for the account password. Do not put credentials in Git or in command arguments.

## Quick start

With the integrated API available, use a new synthetic phone and a fresh meter.

```bash
cli=(python3 -B client/paylink.py --base http://127.0.0.1:5243 --phone 01080000001)
"${cli[@]}" register "Demo Customer"
"${cli[@]}" topup 1000.00
"${cli[@]}" wallet
"${cli[@]}" inquire ElectroCo 1234567890
"${cli[@]}" pay ElectroCo 1234567890
"${cli[@]}" history
```

Each command logs in. Use the same synthetic password each time. To avoid repeated prompts in a private local shell, read it without echo using `read -rs PAYLINK_TEST_PASSWORD`, then `export PAYLINK_TEST_PASSWORD`. Run `unset PAYLINK_TEST_PASSWORD` afterwards.

The pay command obtains a fresh quote. Check the principal, fee and total before typing `PAY`. A new UUID key is printed before submission. Only the inquiry ID is in the payment body. Never submit a second payment to resolve an uncertain result. Query the existing reference with `"${cli[@]}" status REFERENCE` or check history if the response was lost. Automatic checks use GET for up to 25 seconds between requests. A delayed TopUpNet callback may require a later status check.

For a mobile inquiry use `"${cli[@]}" inquire TopUpNet 01000000000 --amount 35.00`. The [recording plan](../docs/demo/M3.md) uses the separate demo command with fresh mock state.

## Integration assumptions

The current branch has registration stubs for Accounts and Checkout. This tool follows the [team HTTP agreement](../docs/team/M3-Billers.md). Confirm the following with M1 and M2 after merge.

- M1 accepts `fullName`, `phone`, `password` at registration and returns `accessToken`, `token` or a session cookie at login. The client forwards an optional `csrfToken` as `X-CSRF-TOKEN`. The wallet exposes available and held amounts. The simulated card deposit uses `amount` and `source`.
- M2 returns a UUID `inquiryId`, `amount`, `fee`, `total` and a payment with `reference`, `state` and an optional `reason`. The demo expects final states `Completed` and `Refunded` with a refusal reason for the latter.
- Adjust the base origin to the published API port. The default is the project's HTTP launch profile. Use an isolated mock environment without other activity on the demo account.

Run `python3 -B scripts/check-m3-client.py -v` without Docker for a loopback contract check. The disposable HTTP fixture exercises the CLI and a short driver run. It cannot establish real authentication, wallet correctness, ledger postings, deployment or throughput.

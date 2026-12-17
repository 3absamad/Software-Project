# Local biller integration

Run `bash scripts/check-m3.sh` from the repository root with the .NET 8 SDK and Bash. The script runs the Release tests and builds the mocks. It starts disposable HTTP processes on loopback ports, exercises the configured transports and sends signed callbacks to the real MVC action. No Docker, user credentials or persistent database are needed for this check. Only the callback inbox and payment service in this test host are doubles.

## M4 Compose settings

Use each mock directory as its build context. All mocks listen on port 8080 in their containers and expose `GET /health`. Restarting a mock clears its synthetic orders. Keep mock ports and scenario controls internal.

| Service | Context | Routes | Optional mock settings |
|---|---|---|---|
| electroco | `./mocks/electroco` | [v1 REST contract](electroco/README.md) | `PaymentDelaySeconds=12` delays the response after settlement. Query by the original reference. |
| aquaco | `./mocks/aquaco` | `POST /soap` with Inquire, Pay or Query | `DelayMs` defaults to 2000 and is clamped to 2000–4000. `AdjustedInvoice=W-ADJUST` enables the refusal scenario. |
| topupnet | `./mocks/topupnet` | `POST /inquiries`, `POST /payments`, `GET /payments?reference=...` | `CallbackDelaySeconds=60` by default. Set `DuplicateCallback=true` for two deliveries or `FailCallback=true` for a failed top-up. |

Set these variables on the API. The named clients default to the Compose DNS names in the table. For local overrides set, for example, `Billers__AquaCo__BaseUrl` to an absolute HTTP base URL ending in a slash.

```text
Billers__Adapters__ElectroCo=ElectroCo
Billers__Adapters__AquaCo=AquaCo
Billers__Adapters__TopUpNet=TopUpNet
Billers__TimeoutSeconds=10
```

Generate one local random secret, for example with `openssl rand -hex 32`. Inject the same string into `CallbackSecret` on topupnet and `Billers__TopUpNet__CallbackSecret` on the API. Do not commit it. The mock defaults to `CallbackUrl=http://api:8080/api/v1/callbacks/topupnet`. The smoke test generates an independent ephemeral key.

## M2 scenarios

- **AquaCo refusal.** On a fresh mock with the adjustment enabled, inquire once for `W-ADJUST`. The quote is EGP 350.00. The mock then reduces the outstanding balance to EGP 300.00. Paying the quoted principal returns `OVERPAYMENT`. Querying with the same payment reference retrieves the refusal. M2 owns the payment transition and coordinates release through M1.
- **Uncertain delivery.** A network failure or an unrecognized provider result cannot justify a refund. Use the original PayLink reference for a status query. Do not issue a second payment to discover the outcome.
- **TopUpNet.** HTTP 202 and `accepted` indicate a pending operation. The provider sends JSON such as `{"paylink_reference":"T-1","callback_reference":"TN-123","status":"success"}` to `POST /api/v1/callbacks/topupnet`. The alternative status is `failed`. Send the hex HMAC-SHA256 of the exact UTF-8 body bytes in `X-TopUpNet-Signature`, using the UTF-8 secret string as the key. A valid applied event or duplicate returns 200. Invalid signatures return 401, malformed payloads 400, unknown payments 404, conflicting deliveries 409 and unavailable dependencies 503.

## Integration checks still required

M1 owns the SQL Server migration for the scanned mappings, including the unique `(biller_id, callback_reference)` index. Coordinate the payment foreign key with the M2 entity mapping. Exercise concurrent delivery on the migrated database. The inbox transaction and payment transaction are separate. M2 must deduplicate the stable source ID `TopUpNet:<callback_reference>` even if payment resolution commits and the receipt transaction fails. Verify one wallet capture, one commission and one set of completion notifications with M1, M2 and M4 before closing HC6.

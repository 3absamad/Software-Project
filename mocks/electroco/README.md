# ElectroCo v1 and v2 | Local electricity mock

Build context for M4 is `./mocks/electroco`. Use the Compose service name `electroco` on internal port 8080. Health probe is `GET /health`. Use only synthetic data and a local signing key. State is local to one process and resets on restart.

## Run the provider separately

From the repository root in a terminal:

```bash
dotnet run --project mocks/electroco/ElectroCo.Mock.csproj -c Release --no-launch-profile -- --urls http://127.0.0.1:5081
```

In the **PayLink API** environment set the following. Omit the URL override when using the Compose service name.

```bash
export Billers__Adapters__ElectroCo=ElectroCo
export Billers__ElectroCo__Version=1
export Billers__ElectroCo__BaseUrl=http://127.0.0.1:5081/
export Billers__TimeoutSeconds=10
```

For the delayed response scenario set `PaymentDelaySeconds=12` on the **mock process only**. The mock saves its result before delaying the first POST response. The gateway returns Inconclusive on timeout. M2 owns the transition to Unknown, preserving the hold and scheduling queries against the same payment reference.

## Provider contract

Use a fresh synthetic ten-digit meter for each independent payment. The all-zero meter has no debt. The all-nine meter is unknown. Other unpaid meters owe EGP 350. Only the principal goes to ElectroCo. PayLink retains the fee.

```bash
base=http://127.0.0.1:5081
curl -i "$base/v1/inquiries/1234567890"
curl -i "$base/v1/payments" -H 'Content-Type: application/json' -d '{"reference":"PL-101","meter":"1234567890","amount":350.00}'
curl -i "$base/v1/payments?reference=PL-101"
```

A repeated identical payment returns the stored response. Reusing the reference with changed details returns HTTP 409. An incorrect amount or a second reference for a settled meter produces an explicit refusal. Unknown status references return HTTP 404. Status queries never submit a payment.

## Team integration

M2 should distinguish a missing meter (KeyNotFoundException), invalid input (ArgumentException), an unavailable service (InvalidOperationException), and inquiry transport errors (HttpRequestException or timeout). A zero balance is valid for inquiry only. Callers must persist the dispatch reference before sending and recover ambiguous sends through status queries. The gateway re-reads the active catalog before inquiry and dispatch, using the single subscriber identifier in the shared contract. It does not mutate wallet balances or payment states.

## Signed v2 contract for the change exercise

The brief specifies renamed fields, piasters and signed requests. The routes, names and signature scheme below are local mock choices. Keep PayLink amounts in EGP. The biller receives only the principal. For EGP 350.00 plus a PayLink fee of EGP 2.50 the outgoing integer must be 35000.

| POST path | JSON request | JSON response fields |
|---|---|---|
| `/v2/inquiries` | `{"meterId":"0123456789"}` | `meterId`, `duePiasters` |
| `/v2/payments` | `{"paymentRef":"EC-TEST","meterId":"0123456789","amountPiasters":35000}` | `paymentRef`, `result`, `receiptId`, `error` |
| `/v2/status` | `{"paymentRef":"EC-TEST"}` | Same fields as the payment reply |

Sign the UTF-8 bytes of the uppercase method, LF, path including any query, LF and the exact JSON bytes. Send the hexadecimal HMAC-SHA256 in `X-ElectroCo-Signature`. Use the UTF-8 key string as provided. Signature verification precedes model binding. Unauthenticated requests return 401. Retries with identical payment details return the saved result. This local scheme relies on payment reference deduplication and has no timestamp window.

M4 should generate one random value locally (for example with `openssl rand -hex 32`) and pass it to the mock as `SigningKey` and the API as `Billers__ElectroCo__SigningKey`. Never store the value in Git. Set `Billers__ElectroCo__Version=2` and `OnlyV2=true` on the API and mock respectively for the v2 demonstration. Remove the v1 override above. The mock can support both versions for the baseline when `OnlyV2=false`. Both versions use the same settlement records. A missing signing key disables v2. Do not downgrade on a signature error.

Run `bash scripts/check-electroco.sh 1` before the adapter change and `bash scripts/check-electroco.sh 2` afterwards. The test starts its own server with an ephemeral key. It exercises the real gateway and transport with a fixed catalog fixture. The second run blocks v1 endpoints, inspects outgoing JSON and checks the signed status lookup, tampering, fractional piasters and overflow. Neither run modifies real balances.

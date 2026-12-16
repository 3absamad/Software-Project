# ElectroCo v1 | Local electricity mock

Build context for M4 is `./mocks/electroco`. Use the Compose service name `electroco` on internal port 8080. Health probe is `GET /health`. No credentials or real payments are involved. State is local to one process and resets on restart.

## Run the provider separately

From the repository root in a terminal:

```bash
dotnet run --project mocks/electroco/ElectroCo.Mock.csproj -c Release --no-launch-profile -- --urls http://127.0.0.1:5081
```

In the **PayLink API** environment set the following. Omit the URL override when using the Compose service name.

```bash
export Billers__Adapters__ElectroCo=ElectroCo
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

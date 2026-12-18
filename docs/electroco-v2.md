# ElectroCo v2 change report

## Scope and result

ElectroCo changed its request fields, monetary units and authentication. PayLink still accepts EGP through `IBillers`. The provider-specific adapter converts the principal to integer piasters, signs the exact serialized body, checks the response reference and converts the inquiry balance back to EGP. Payment processing retains the fee.

| Milestone | Git revision | Scope |
|---|---|---|
| Original REST implementation | `b1dab38` | ElectroCo v1, gateway and HTTP mock |
| Provider baseline | `435a11c` | AquaCo and TopUpNet integration |
| Before the measured change | `bec034047716ceddfe1a2366431f9f78da1e6bc7` | Dual-version mock, contract documentation and test harness |
| After the measured change | `e5e2a4717d5cdb8a915bfea7d29d6aab04fee96f` | Signed v2 requests and response mapping |

The measured comparison contains exactly one file, with 72 insertions and 6 deletions.

```text
PayLink/Modules/Billers/Integration/ElectroCo/ElectroCoAdapter.cs
```

The broader exercise also changed five preparation files. They are listed separately to make the measurement reproducible.

- `mocks/electroco/Program.cs`
- `mocks/electroco/README.md`
- `scripts/check-electroco.sh`
- `tests/PayLink.BillerSmoke/ElectroContract.cs`
- `tests/PayLink.BillerSmoke/Program.cs`

Run these commands on a clone containing the feature branch history.

```bash
git diff --name-only 435a11c bec0340
git diff --stat bec0340 e5e2a47
git diff --name-only bec0340 e5e2a47
git diff --exit-code bec0340 e5e2a47 -- . ':(exclude)PayLink/Modules/Billers/Integration/ElectroCo/**'
```

The final command exits with zero when no files outside the integration changed. This verifies source scope. It does not establish runtime correctness of the other modules.

## Contract and trade-offs

| Concern | v1 | v2 |
|---|---|---|
| Inquiry | GET by meter, decimal EGP | Signed POST with `meterId`, integer `duePiasters` |
| Payment | `reference`, `meter`, `amount` | `paymentRef`, `meterId`, `amountPiasters` |
| Status | GET by reference | Signed POST to `/v2/status` |
| Payment result | `reference`, `status`, `confirmation`, `reason` | `paymentRef`, `result`, `receiptId`, `error` |

The brief did not prescribe a signature algorithm. The [mock contract](../mocks/electroco/README.md) specifies HMAC-SHA256 over the method, path and exact body bytes. The configured API defaults to v2. The original single-argument constructor preserves v1 compatibility for isolated tests. A missing key prevents signed requests. There is no automatic downgrade on failure. The shared secret authenticates the message but does not prevent replay. The mock stores the outcome by payment reference.

For M4, set `Billers__ElectroCo__Version=2` on PayLink and `OnlyV2=true` on the mock. Inject the same locally generated key into `Billers__ElectroCo__SigningKey` and `SigningKey` respectively. Do not commit secrets. The test harness supplies a disposable key.

## Validation

The local snapshots tested with .NET 8 matched the Git trees of the before and after commits.

| Check | Observed result |
|---|---|
| Before, version 1 | Nine checks passed including the electricity inquiry, payment, status and replay. |
| Before, version 2 | The wire check failed as expected on `/v1/inquiries/0123456789`. This established that the test detects an old client. |
| After, version 2 | A fresh mock with v1 blocked accepted the inquiry, payment and status requests. The replay returned the same receipt and the meter balance became zero. |
| Money boundary | The captured JSON carried 35000 piasters for EGP 350.00. The EGP 2.50 fee was excluded. Fractional piasters and arithmetic overflow were rejected. |
| Authentication | Three unsigned operations and a payment altered after signing returned HTTP 401. |
| Regression | The 24 existing gateway and registry cases passed. The version-specific HTTP checks exercise the v2 path separately. |

For the baseline run `bash scripts/check-electroco.sh 1` at `bec0340`. For the new behavior run the following at `e5e2a47`.

```bash
bash scripts/check-electroco.sh 2
dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release --filter 'FullyQualifiedName~BillerGatewayTests|FullyQualifiedName~AdapterRegistryTests'
```

The contract exercise uses a real local HTTP provider and a catalog fixture. Integration with the team's deployed API, payment state machine, database and wallet remains a separate check.

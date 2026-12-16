# PayLink | Phase 2 starter

**[Start with the team guide](docs/team/START-HERE.md).** After the setup pull request is reviewed and merged, create your branch from the same commit on `main` as the rest of the team. Open the assignment below for your role. Write all project files, including comments, instructions and explanations, in English.

| Member | Open this prompt in your coding assistant | Branch | Reviewer |
|---|---|---|---|
| M1 | [Accounts, Wallet, Fraud and database migrations](docs/team/M1-Wallet.md) | `feature/m1-wallet` | M2 |
| M2 | [Payment processing, retries and fees](docs/team/M2-Payments.md) | `feature/m2-payments` | M3 |
| M3 | [Catalog, mock billers, adapters, v2 and demo client](docs/team/M3-Billers.md) | `feature/m3-billers` | M4 |
| M4 | [Notifications, reconciliation, broker and CI/CD](docs/team/M4-DevOps.md) | `feature/m4-devops` | M1 |

## Run the starter

Use Docker Engine with Compose v2 and a host that supports the SQL Server 2022 Linux image. Run from the repository root. On a fresh clone, `docker compose up` starts the stack in the foreground. For a background start and verification use these two commands. The second needs Bash, curl and Python 3.

```bash
docker compose up -d --build
bash scripts/smoke.sh
```

Compose runs the existing initialization script in a one-off container. On first run it stores a random local SQL password in a dedicated volume. SQL Server and the API only read that file. Keep the credential and database volumes together. A previous clone with existing SQL data must retain the matching local `.env` on the first upgraded run. The script refuses conflicting saved values. Do not invent a new password for an existing database. Never commit the file. The legacy host command `bash scripts/init-env.sh` is optional before the first start only and needs OpenSSL.

Open [Swagger](http://localhost:8080/swagger), [liveness](http://localhost:8080/health) and [SQL connectivity](http://localhost:8080/ready). The smoke check requires HTTP 200 and validates the JSON of all three routes. If port 8080 is busy, export PAYLINK_PORT=8090 in the shell before running Compose and the probe. Inspect `docker compose ps` and `docker compose logs --tail=60 api` locally. Stop with `docker compose down`. Keep the generated password with its persistent volume. Do not use real money or credentials.

## What is actually here

- The [brief](docs/brief/), [requirements](docs/requirements.md), [design pack](docs/design/README.md) and [Phase 1 log](docs/prompt-log.md) include the December Phase 1 corrections. See the [review and remaining checks](docs/phase1-review.md). Three reconstructed DevOps descriptions are separate from the seven recorded prompts. The repository snapshot supplied for this starter contains no verifiable Git history or branch settings.
- The original WeatherForecast endpoint remains available for compatibility and is excluded from business endpoint counts. The .NET 8 host uses SQL Server, EF configuration discovery and the [shared C# contracts](PayLink/Contracts/Ports.cs). M4 now has unit-tested simulated notifications, a transactional outbox, CSV reconciliation and a nightly file worker. See the [settlement format and drop-folder instructions](docs/reconciliation.md) and [event decision](docs/adr/002-events.md). The worker flags must wait for M1's shared migration before they are enabled; no application tables exist yet.
- [CI](.github/workflows/ci.yml) defines build, formatting and analyzer checks, tests, TRX and coverage checks, Docker build and a temporary runner smoke check. Verify its first run on GitHub. It does not deploy to a team laptop or enforce the final domain threshold yet.
- Payment endpoints, wallet and biller modules, broker migration, full API/database hard-case integration, final coverage, local deployment, demo and complete graded evidence remain Phase 2 work. Current M4 tests pass locally, but the TDD red/green/refactor commit trail and database integration are not recorded yet. See the [M4 evidence](docs/evidence/M4.md) and [release checklist](docs/team/EVIDENCE.md).

## Developer checks

Use .NET 8 SDK, with NuGet access for the first restore. No solution file is required.

```bash
dotnet restore tests/PayLink.Tests/PayLink.Tests.csproj
dotnet build tests/PayLink.Tests/PayLink.Tests.csproj -c Release --no-restore
dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release --no-build --collect:"XPlat Code Coverage"
dotnet format whitespace PayLink/PayLink.csproj --verify-no-changes --no-restore
dotnet format whitespace tests/PayLink.Tests/PayLink.Tests.csproj --verify-no-changes --no-restore
dotnet format analyzers PayLink/PayLink.csproj --verify-no-changes --severity warn --no-restore
dotnet format analyzers tests/PayLink.Tests/PayLink.Tests.csproj --verify-no-changes --severity warn --no-restore
```

For host-only development, `dotnet run --project PayLink` uses port 5243. Without a host connection string, /ready returns 503. Compose injects its own private connection string. The SQL port is internal by default.

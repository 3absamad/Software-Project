# PayLink | Phase 2

**[Start with the team guide](docs/team/START-HERE.md).** After the setup pull request is reviewed and merged, create your branch from the same commit on `main` as the rest of the team. Open the assignment below for your role. Write all project files, including comments, instructions and explanations, in English.

| Member | Open this prompt in your coding assistant | Branch | Reviewer |
|---|---|---|---|
| M1 | [Accounts, Wallet, Fraud and database migrations](docs/team/M1-Wallet.md) | `feature/m1-wallet` | M2 |
| M2 | [Payment processing, retries and fees](docs/team/M2-Payments.md) | `feature/m2-payments` | M3 |
| M3 | [Catalog, mock billers, adapters, v2 and demo client](docs/team/M3-Billers.md) | `feature/m3-billers` | M4 |
| M4 | [Notifications, reconciliation, broker and CI/CD](docs/team/M4-DevOps.md) | `feature/m4-devops` | M1 |

## Run locally

Use Docker Engine with Compose v2 and a host that supports the SQL Server 2022 Linux image. Run from the repository root. On a fresh clone, `docker compose up` starts the stack in the foreground. For a background start and verification use these two commands. The second needs Bash, curl and Python 3.

```bash
docker compose up -d --build
bash scripts/smoke.sh
```

Compose runs the existing initialization script in a one-off container. On first run it stores a random local SQL password in a dedicated volume. SQL Server and the API only read that file. Keep the credential and database volumes together. A previous clone with existing SQL data must retain the matching local `.env` on the first upgraded run. The script refuses conflicting saved values. Do not invent a new password for an existing database. Never commit the file. The legacy host command `bash scripts/init-env.sh` is optional before the first start only and needs OpenSSL.

Open [Swagger](http://localhost:8080/swagger), [liveness](http://localhost:8080/health) and [SQL connectivity](http://localhost:8080/ready). The smoke check requires HTTP 200 and validates the JSON of all three routes. If port 8080 is busy, export PAYLINK_PORT=8090 in the shell before running Compose and the probe. Inspect `docker compose ps` and `docker compose logs --tail=60 api` locally. Stop with `docker compose down`. Keep the generated password with its persistent volume. Do not use real money or credentials.

## Messaging and deployment

Compose starts the API, SQL Server and RabbitMQ. Only the API is published to localhost. Before M1 migrations arrive, readiness checks SQL connectivity and returns migrated=false. Once the migration assembly is present, the API applies migrations before starting workers. Use one API replica. Confirm all seven M4 tables are included before enabling delivery.

Set PAYLINK_MESSAGING=true in the shell and repeat the two startup commands after integration. Use PAYLINK_RABBIT=false to run the in-process dispatcher, or leave it true for the two durable queues. Set PAYLINK_SMS_OFFLINE=true to simulate an SMS outage. Push and SMS use simulated account IDs. M2 must stage PaymentEvent via IEventOutbox in the payment transaction. The inbox uses the authenticated NameIdentifier GUID. Protected routes return 503 when no authentication scheme is installed.

- GET /api/v1/notifications returns the latest 100 deliveries for the current account.
- POST /api/v1/admin/reconciliations accepts a multipart CSV from Admin.
- GET /api/v1/support/reconciliations/alerts lists the latest 100 discrepancies for Support or Admin.
- GET /api/v1/support/reconciliations/{id} reads a report. Settlement actions require M2.

See [the CSV contract](docs/reconciliation.md), [deployment and rollback](docs/deployment.md), [M4 evidence](docs/evidence/M4.md) and [event delivery decision](docs/adr/002-events.md). The standalone stack lacks the three M3 biller services and a full payment flow.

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

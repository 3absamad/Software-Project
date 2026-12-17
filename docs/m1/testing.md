# Local verification and coverage

Run from repository root in Cmder (cmd). Set PAYLINK_TEST_SQL locally to a disposable SQL Server connection with database create/drop permissions; never commit it.

```cmd
dotnet format PayLink\PayLink.csproj --verify-no-changes --no-restore
dotnet format tests\PayLink.Tests\PayLink.Tests.csproj --verify-no-changes --no-restore
dotnet build tests\PayLink.Tests\PayLink.Tests.csproj -c Release --no-restore
dotnet test tests\PayLink.Tests\PayLink.Tests.csproj -c Release --no-build --collect:"XPlat Code Coverage"
```

Reported local result: 28 passed, zero build warnings/errors. Latest supplied XML is included as raw evidence. Whole assembly line coverage 28.38% (575/2026); branch coverage 70.13% as reported. Accounts class-level line coverage 94.32% (565/599); branch coverage 75.57% (198/262). Scope filter is Modules/Accounts, including controllers, not a CI domain-only filter. The student brief requires at least 70% line coverage on domain logic measured in CI; final compliance is not yet established.

Migration verification (use a separate disposable database and local connection variable):

```cmd
dotnet tool restore
dotnet ef database update --project PayLink --startup-project PayLink --connection "%PAYLINK_MIGRATION_SQL%"
dotnet ef database update --project PayLink --startup-project PayLink --connection "%PAYLINK_MIGRATION_SQL%"
```

See [integrated verification](../evidence/M1.md) for local migration checks, HC4 and CI run 47. Tests use disposable databases; EnsureCreated-based tests do not replace migration verification.

For the [M1 audit checks](../evidence/M1.md#audit-controls-and-ci-on-17-december-2026), set PAYLINK_TEST_SQL to a disposable SQL Server where the test principal can create and drop test databases. Run from the repository root.

```sh
dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release --filter "FullyQualifiedName~PayLink.Tests.Accounts"
```

Confirm that Migrated_log_allows_inserts_and_refuses_edits_and_deletes runs. It applies migrations to a new database and checks EF, direct SQL and writer permissions.

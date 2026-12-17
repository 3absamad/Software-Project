using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace PayLink.Data;

internal static class RuntimeSql
{
    public static async Task ProvisionAsync(string connection, string passwordPath)
    {
        var password = File.ReadAllText(passwordPath).TrimEnd('\r', '\n');
        if (password.Length is < 32 or > 128)
            throw new InvalidOperationException("Invalid runtime credential.");

        await using var db = new PayLinkDbContext(new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseSqlServer(connection).Options);
        await db.Database.MigrateAsync();
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        await using var command = sql.CreateCommand();
        command.CommandText = """
            IF SUSER_ID(N'paylink_runtime') IS NULL
            BEGIN
                DECLARE @statement nvarchar(max) = N'CREATE LOGIN [paylink_runtime] WITH PASSWORD = ' + QUOTENAME(@secret, '''') + N', CHECK_POLICY = ON;';
                EXEC (@statement);
            END;
            """;
        command.Parameters.Add("@secret", System.Data.SqlDbType.NVarChar, 128).Value = password;
        await command.ExecuteNonQueryAsync();

        // Verify possession before granting a pre-existing login any access.
        var login = new SqlConnectionStringBuilder(connection)
        {
            InitialCatalog = "master",
            UserID = "paylink_runtime",
            Password = password,
            Pooling = false
        };
        await using var probe = new SqlConnection(login.ConnectionString);
        await probe.OpenAsync();
        command.Parameters.Clear();
        command.CommandText = """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            IF USER_ID(N'paylink_runtime') IS NULL
                CREATE USER [paylink_runtime] FOR LOGIN [paylink_runtime] WITH DEFAULT_SCHEMA = dbo;
            IF NOT EXISTS (SELECT 1 FROM sys.database_principals
                WHERE name = N'paylink_runtime' AND sid = SUSER_SID(N'paylink_runtime'))
                THROW 51030, 'Unexpected runtime user mapping.', 1;
            IF IS_ROLEMEMBER(N'PayLinkAuditWriter', N'paylink_runtime') = 0
                ALTER ROLE [PayLinkAuditWriter] ADD MEMBER [paylink_runtime];
            GRANT SELECT ON dbo.[__EFMigrationsHistory] TO [paylink_runtime];
            GRANT SELECT, INSERT ON dbo.ledger_entries TO [paylink_runtime];
            GRANT SELECT, INSERT ON dbo.ledger_transactions TO [paylink_runtime];
            GRANT SELECT, INSERT ON dbo.wallet_top_ups TO [paylink_runtime];
            GRANT SELECT, INSERT ON dbo.payment_history TO [paylink_runtime];
            GRANT SELECT, INSERT ON dbo.wallets TO [paylink_runtime];
            GRANT SELECT, INSERT, DELETE, UPDATE ON dbo.service_input_fields TO [paylink_runtime];
            GRANT SELECT, INSERT, DELETE, UPDATE ON dbo.idempotency_records TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.accounts TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.agent_profiles TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.customer_profiles TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.fraud_attempts TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.fraud_limits TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.billers TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.biller_services TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.biller_callbacks TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.bill_inquiries TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.payments TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.payment_resolution_sources TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.payment_retry_jobs TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.agent_commissions TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.fee_rules TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.promotions TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.notification_attempts TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.notification_deliveries TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.outbox_consumer_receipts TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.event_outbox TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.reconciliation_batches TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.reconciliation_records TO [paylink_runtime];
            GRANT SELECT, INSERT, UPDATE ON dbo.reconciliation_payment_events TO [paylink_runtime];
            COMMIT;
            """;
        await command.ExecuteNonQueryAsync();
    }

    public static async Task VerifyAsync(PayLinkDbContext db, string connection)
    {
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        await using var command = sql.CreateCommand();
        command.CommandText = """
            SELECT CASE WHEN ORIGINAL_LOGIN() = N'paylink_runtime'
                AND USER_NAME() = N'paylink_runtime'
                AND IS_SRVROLEMEMBER(N'sysadmin') = 0 AND IS_MEMBER(N'db_owner') = 0
                AND IS_MEMBER(N'PayLinkAuditWriter') = 1
                AND HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'INSERT') = 1
                AND HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'UPDATE') = 0
                AND HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'DELETE') = 0
                AND HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'ALTER') = 0
                AND HAS_PERMS_BY_NAME('dbo.__EFMigrationsHistory', 'OBJECT', 'INSERT') = 0
                AND HAS_PERMS_BY_NAME('dbo.ledger_entries', 'OBJECT', 'UPDATE') = 0
                AND HAS_PERMS_BY_NAME('dbo.ledger_entries', 'OBJECT', 'DELETE') = 0
                THEN 1 ELSE 0 END;
            """;
        if (await command.ExecuteScalarAsync() is not 1 || (await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("Unexpected SQL runtime permissions or pending migrations.");
    }
}

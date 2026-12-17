using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules.Accounts.Audit;
using PayLink.Modules.Accounts;
using PayLink.Modules.Accounts.Fraud;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace PayLink.Tests.Accounts;

public sealed class AdminSupportTests
{
    [Fact]
    public async Task Operators_can_verify_block_unblock_and_update_limits()
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var builder = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        var options = new DbContextOptionsBuilder<PayLinkDbContext>().UseSqlServer(builder.ConnectionString).Options;
        await using var db = new PayLinkDbContext(options);
        try
        {
            await db.Database.EnsureCreatedAsync();
            var id = Guid.NewGuid();
            db.Set<Account>().Add(new Account { Id = id, Phone = "01000000000", Role = AccountRole.Customer, CreatedAt = DateTimeOffset.UtcNow });
            db.Set<CustomerProfile>().Add(new CustomerProfile { AccountId = id });
            await db.SaveChangesAsync();
            var admin = new AdminAccountsController(db, TimeProvider.System) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) }, "test")) } } };
            var support = new SupportAccountsController(db, TimeProvider.System) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) }, "test")) } } };
            Assert.IsType<NoContentResult>(await admin.Verify(id, new VerificationRequest(true), default));
            Assert.True((await db.Set<CustomerProfile>().AsNoTracking().SingleAsync()).IsVerified);
            Assert.IsType<NoContentResult>(await support.Block(id, default));
            Assert.True((await db.Set<Account>().AsNoTracking().SingleAsync()).IsBlocked);
            Assert.IsType<NoContentResult>(await support.Unblock(id, default));
            Assert.False((await db.Set<Account>().AsNoTracking().SingleAsync()).IsBlocked);
            Assert.IsType<BadRequestResult>(await admin.UpdateLimits(new LimitsRequest(10, 5, 5000, 30000, 5, 60, 10), default));
            Assert.IsType<NoContentResult>(await admin.UpdateLimits(new LimitsRequest(5, 9000, 5000, 30000, 5, 60, 10), default));
            var logs = await db.Set<AuditLog>().AsNoTracking().ToDictionaryAsync(x => x.Action);
            Assert.Equal(4, logs.Count);
            foreach (var action in new[] { "verification", "limits_update", "block", "unblock" })
            {
                var entry = logs[action];
                var isAdmin = action is "verification" or "limits_update";
                Assert.Equal(isAdmin ? "Admin" : "Support", entry.Role);
                Assert.Equal((isAdmin ? admin.User : support.User).FindFirst(ClaimTypes.NameIdentifier)!.Value, entry.Actor);
                Assert.Equal(action == "limits_update" ? "1" : id.ToString(), entry.Reference);
                Assert.Contains(" -> ", entry.Reason);
                Assert.Equal(TimeSpan.Zero, entry.At.Offset);
            }
            Assert.Contains("False -> True", logs["block"].Reason);
            Assert.Contains("True -> False", logs["unblock"].Reason);
            Assert.Equal(9000m, (await db.Set<FraudLimits>().AsNoTracking().SingleAsync()).Maximum);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Migrated_log_allows_inserts_and_refuses_edits_and_deletes()
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var builder = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        await using var db = new PayLinkDbContext(new DbContextOptionsBuilder<PayLinkDbContext>().UseSqlServer(builder.ConnectionString).Options);
        try
        {
            await db.Database.MigrateAsync();
            new AuditService(db).Record(new PayLink.Contracts.AuditItem("system", "probe", "test", "original", DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            var row = await db.Set<AuditLog>().SingleAsync();
            row.Reason = "changed";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
            db.Remove(row);
            Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
            db.ChangeTracker.Clear();
            var update = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("UPDATE dbo.audit_logs SET Reason = N'changed'"));
            var delete = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM dbo.audit_logs"));
            Assert.Contains(update.Errors.Cast<SqlError>(), e => e.Number == 51025);
            Assert.Contains(delete.Errors.Cast<SqlError>(), e => e.Number == 51025);
            await db.Database.ExecuteSqlRawAsync("CREATE USER AuditProbe WITHOUT LOGIN; ALTER ROLE PayLinkAuditWriter ADD MEMBER AuditProbe;");
            await db.Database.ExecuteSqlRawAsync("""
                EXECUTE AS USER = 'AuditProbe';
                IF HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'INSERT') <> 1
                    OR HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'UPDATE') <> 0
                    OR HAS_PERMS_BY_NAME('dbo.audit_logs', 'OBJECT', 'DELETE') <> 0
                    THROW 51026, 'Audit writer permissions incorrect.', 1;
                REVERT;
                """);
            Assert.Equal("original", (await db.Set<AuditLog>().AsNoTracking().SingleAsync()).Reason);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public void Controllers_require_operator_roles_and_csrf()
    {
        Assert.Equal("Admin", typeof(AdminAccountsController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Support", typeof(SupportAccountsController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.NotNull(typeof(AdminAccountsController).GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(typeof(SupportAccountsController).GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}

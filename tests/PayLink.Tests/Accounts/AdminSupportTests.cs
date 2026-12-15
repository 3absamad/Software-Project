using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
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
            Assert.Equal(4, await db.Set<PayLink.Modules.Accounts.Audit.AuditLog>().CountAsync());
            Assert.Equal(9000m, (await db.Set<FraudLimits>().AsNoTracking().SingleAsync()).Maximum);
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

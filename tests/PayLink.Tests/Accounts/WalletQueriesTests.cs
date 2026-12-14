using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Tests.Accounts;

public sealed class WalletQueriesTests
{
    [Fact]
    public async Task Balance_and_history_are_scoped_to_the_authenticated_wallet()
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var builder = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        await using var db = new PayLinkDbContext(new DbContextOptionsBuilder<PayLinkDbContext>().UseSqlServer(builder.ConnectionString).Options);
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        try
        {
            await db.Database.EnsureCreatedAsync();
            var fixture = new WalletRaceFixture(db);
            await fixture.SeedAsync(owner, 500m);
            await fixture.SeedAsync(other, 900m);
            var hold = Guid.NewGuid();
            db.Set<LedgerTransaction>().Add(new LedgerTransaction { Id = hold, PaymentId = Guid.NewGuid(), Operation = "hold", At = DateTimeOffset.UtcNow.AddMinutes(1) });
            db.Set<LedgerEntry>().AddRange(
                new LedgerEntry { Id = Guid.NewGuid(), TransactionId = hold, AccountId = owner, Bucket = "available", Amount = -400m },
                new LedgerEntry { Id = Guid.NewGuid(), TransactionId = hold, AccountId = owner, Bucket = "held", Amount = 400m });
            await db.SaveChangesAsync();
            var controller = new WalletQueriesController(db) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, owner.ToString()) }, "test")) } } };
            var balance = Assert.IsType<WalletBalance>(Assert.IsType<OkObjectResult>(await controller.Balance(default)).Value);
            Assert.Equal(new WalletBalance(100m, 400m, "EGP"), balance);
            var first = Assert.IsType<WalletHistory>(Assert.IsType<OkObjectResult>(await controller.Transactions(default, 1, 1)).Value);
            var item = Assert.Single(first.Items);
            Assert.Equal(hold, item.TransactionId);
            Assert.Equal(-400m, item.AvailableChange);
            Assert.Equal(400m, item.HeldChange);
            var second = Assert.IsType<WalletHistory>(Assert.IsType<OkObjectResult>(await controller.Transactions(default, 2, 1)).Value);
            Assert.Equal(500m, Assert.Single(second.Items).AvailableChange);
            var third = Assert.IsType<WalletHistory>(Assert.IsType<OkObjectResult>(await controller.Transactions(default, 3, 1)).Value);
            Assert.Empty(third.Items);
            Assert.IsType<ObjectResult>(await controller.Transactions(default, 0, 1));
            controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
            Assert.IsType<UnauthorizedResult>(await controller.Balance(default));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}

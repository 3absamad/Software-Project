using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Accounts;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Tests.Accounts.Fraud;

public sealed class FraudTests
{
    [Fact]
    public async Task Sixth_attempt_blocks_and_replay_does_not_count_twice()
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var builder = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        var options = new DbContextOptionsBuilder<PayLinkDbContext>().UseSqlServer(builder.ConnectionString).Options;
        await using var setup = new PayLinkDbContext(options);
        var account = Guid.NewGuid();
        var clock = new TestClock();
        Order NewOrder(decimal amount) => new(Guid.NewGuid(), "test", account, null, "ElectroCo", "electricity", "1234567890", new Quote(amount, 0m, 0m));
        async Task<Decision> Hold(Order order)
        {
            await using var db = new PayLinkDbContext(options);
            await using var tx = await db.Database.BeginTransactionAsync();
            var result = await new WalletService(db, clock).TryHoldAsync(order, default);
            await tx.CommitAsync();
            return result;
        }
        try
        {
            await setup.Database.EnsureCreatedAsync();
            await new WalletRaceFixture(setup).SeedAsync(account, 20000m);
            var first = NewOrder(5m);
            Assert.True((await Hold(first)).Allowed);
            Assert.True((await Hold(first)).Allowed);
            for (var i = 0; i < 4; i++)
                Assert.True((await Hold(NewOrder(5m))).Allowed);
            Assert.Equal("velocity_limit", (await Hold(NewOrder(5m))).Reason);
            Assert.Equal("account_blocked", (await Hold(NewOrder(5m))).Reason);
            clock.Now = clock.Now.AddMinutes(11);
            Assert.True((await Hold(NewOrder(5m))).Allowed);
            Assert.Equal("payment_limit", (await Hold(NewOrder(10001m))).Reason);
            Assert.Equal("daily_limit", (await Hold(NewOrder(5000m))).Reason);
        }
        finally { await setup.Database.EnsureDeletedAsync(); }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

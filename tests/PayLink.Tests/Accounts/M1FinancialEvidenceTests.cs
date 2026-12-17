using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Accounts;
using PayLink.Modules.Accounts.Audit;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Tests.Accounts;

public sealed class M1FinancialEvidenceTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 15, 21, 50, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static async Task WithDatabase(Func<PayLinkDbContext, DbContextOptions<PayLinkDbContext>, Clock, Task> test)
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var sql = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        var options = new DbContextOptionsBuilder<PayLinkDbContext>().UseSqlServer(sql.ConnectionString).Options;
        await using var db = new PayLinkDbContext(options);
        try
        {
            await db.Database.EnsureCreatedAsync();
            await test(db, options, new Clock());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static Order OrderFor(Guid account, decimal amount, decimal fee = 0m, Guid? agent = null, decimal commission = 0m)
    {
        var id = Guid.NewGuid();
        return new Order(id, id.ToString(), account, agent, "ElectroCo", "electricity", "1234567890", new Quote(amount, fee, commission));
    }

    private static async Task Run(DbContextOptions<PayLinkDbContext> options, Clock clock, Func<IWallet, Task> action)
    {
        await using var db = new PayLinkDbContext(options);
        await using var tx = await db.Database.BeginTransactionAsync();
        await action(new WalletService(db, clock));
        await tx.CommitAsync();
    }

    private static Task Hold(DbContextOptions<PayLinkDbContext> options, Clock clock, Order order, string? reason = null) =>
        Run(options, clock, async wallet =>
        {
            var decision = await wallet.TryHoldAsync(order, default);
            Assert.Equal(reason is null, decision.Allowed);
            Assert.Equal(reason, decision.Reason);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Payment_and_daily_boundaries_and_Cairo_midnight(bool verified) => WithDatabase(async (db, options, clock) =>
    {
        var account = Guid.NewGuid();
        await new WalletRaceFixture(db).SeedAsync(account, 50000m);
        var profile = await db.Set<CustomerProfile>().SingleAsync(x => x.AccountId == account);
        profile.IsVerified = verified;
        await db.SaveChangesAsync();
        await Hold(options, clock, OrderFor(account, 4.99m), "payment_limit");
        await Hold(options, clock, OrderFor(account, 10000.01m), "payment_limit");
        var first = OrderFor(account, 5m, 2.50m);
        await Hold(options, clock, first);
        await Run(options, clock, w => w.CaptureAsync(first, default));
        if (verified)
        {
            await Hold(options, clock, OrderFor(account, 10000m));
            await Hold(options, clock, OrderFor(account, 10000m));
            clock.Now = clock.Now.AddSeconds(61);
            await Hold(options, clock, OrderFor(account, 9995m));
        }
        else
        {
            await Hold(options, clock, OrderFor(account, 4995m, 2.50m));
        }
        // Use a separate time window on the same day to avoid velocity interference.
        clock.Now = new DateTimeOffset(2026, 12, 15, 21, 57, 0, TimeSpan.Zero);
        await Hold(options, clock, OrderFor(account, 5m), "daily_limit");
        clock.Now = new DateTimeOffset(2026, 12, 15, 22, 1, 0, TimeSpan.Zero);
        await Hold(options, clock, OrderFor(account, 5m));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Settlement_and_audit_evidence(bool promotion) => WithDatabase(async (db, options, clock) =>
    {
        var customer = Guid.NewGuid();
        var agent = Guid.NewGuid();
        var fixture = new WalletRaceFixture(db);
        await fixture.SeedAsync(customer, 500m);
        await fixture.SeedAsync(agent, 0m);
        var order = OrderFor(customer, 350m, promotion ? 0m : 2.50m, agent, promotion ? 0m : 1m);
        await Hold(options, clock, order);
        await Hold(options, clock, order);
        await Run(options, clock, w => w.CaptureAsync(order, default));
        await Run(options, clock, w => w.CaptureAsync(order, default));
        var released = OrderFor(customer, 5m);
        await Hold(options, clock, released);
        await Run(options, clock, w => w.ReleaseAsync(released, "refused", default));
        await Run(options, clock, w => w.ReleaseAsync(released, "refused", default));
        Assert.Equal((promotion ? 150m : 147.50m, 0m), await fixture.ReadAsync(customer));
        Assert.Equal((promotion ? 0m : 1m, 0m), await fixture.ReadAsync(agent));
        var transactions = await db.Set<LedgerTransaction>().AsNoTracking().ToListAsync();
        var audits = await db.Set<AuditLog>().AsNoTracking().ToListAsync();
        var entries = await db.Set<LedgerEntry>().AsNoTracking().ToListAsync();
        Assert.Equal(6, transactions.Count);
        foreach (var transaction in transactions)
        {
            Assert.Equal(0m, entries.Where(x => x.TransactionId == transaction.Id).Sum(x => x.Amount));
            var audit = Assert.Single(audits, x => x.LedgerId == transaction.Id && x.Action == transaction.Operation);
            Assert.False(string.IsNullOrWhiteSpace(audit.Actor));
            Assert.Equal(audit.Actor == "system" ? "System" : audit.Actor == agent.ToString() ? "Agent" : "Customer", audit.Role);
            Assert.False(string.IsNullOrWhiteSpace(audit.Reference));
            Assert.False(string.IsNullOrWhiteSpace(audit.Reason));
            Assert.Equal(TimeSpan.Zero, audit.At.Offset);
        }
        Assert.Equal(350m, entries.Where(x => x.Bucket == "biller_payable").Sum(x => x.Amount));
        Assert.Equal(promotion ? 0m : 1.50m, entries.Where(x => x.Bucket == "fee_income").Sum(x => x.Amount));
        Assert.Equal(promotion ? 0 : 1, audits.Count(x => x.Action == "commission"));
    });
}

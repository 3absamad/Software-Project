using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Tests.Accounts;

public class WalletSettlementTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Settlement_is_balanced_idempotent_and_exclusive(bool capture)
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL")
            ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var builder = new SqlConnectionStringBuilder(connection)
        { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<PayLinkDbContext>(o => o.UseSqlServer(builder.ConnectionString));
        services.AddAccounts(new ConfigurationBuilder().Build());
        await using var provider = services.BuildServiceProvider();
        await using var setup = provider.CreateAsyncScope();
        var db = setup.ServiceProvider.GetRequiredService<PayLinkDbContext>();
        var account = Guid.NewGuid();
        var agent = Guid.NewGuid();
        var id = Guid.NewGuid();
        var order = new Order(id, id.ToString(), account, agent, "ElectroCo", "electricity", "1234567890", new Quote(397.50m, 2.50m, 1m));
        try
        {
            await db.Database.EnsureCreatedAsync();
            var fixture = new WalletRaceFixture(db);
            await fixture.SeedAsync(account, 500m);
            await fixture.SeedAsync(agent, 0m);
            async Task Run(Func<IWallet, Task> action)
            {
                await using var scope = provider.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
                await using var tx = await context.Database.BeginTransactionAsync();
                await action(scope.ServiceProvider.GetRequiredService<IWallet>());
                await context.SaveChangesAsync();
                await tx.CommitAsync();
            }
            await Run(async w => Assert.True((await w.TryHoldAsync(order, default)).Allowed));
            await Run(async w => Assert.True((await w.TryHoldAsync(order, default)).Allowed));
            Assert.Equal((100m, 400m), await fixture.ReadAsync(account));
            Task Settle(IWallet w) => capture ? w.CaptureAsync(order, default) : w.ReleaseAsync(order, "refused", default);
            await Run(Settle);
            await Run(Settle);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Run(w => capture ? w.ReleaseAsync(order, "refused", default) : w.CaptureAsync(order, default)));
            Assert.Equal((capture ? 100m : 500m, 0m), await fixture.ReadAsync(account));
            Assert.Equal((capture ? 1m : 0m, 0m), await fixture.ReadAsync(agent));
            var transactions = await db.Set<LedgerTransaction>().AsNoTracking().Where(x => x.PaymentId == id).ToListAsync();
            Assert.Equal(2, transactions.Count);
            foreach (var transaction in transactions)
                Assert.Equal(0m, await db.Set<LedgerEntry>().Where(x => x.TransactionId == transaction.Id).SumAsync(x => x.Amount));
            foreach (var transaction in transactions)
            {
                var audits = await db.Set<PayLink.Modules.Accounts.Audit.AuditLog>().Where(x => x.LedgerId == transaction.Id && x.Action == transaction.Operation).ToListAsync();
                Assert.Single(audits);
            }
            if (capture)
            {
                var settlement = Assert.Single(transactions, x => x.Operation == "capture");
                var entries = db.Set<LedgerEntry>().Where(x => x.TransactionId == settlement.Id);
                Assert.Equal(397.50m, await entries.Where(x => x.Bucket == "biller_payable").SumAsync(x => x.Amount));
                Assert.Equal(1.50m, await entries.Where(x => x.Bucket == "fee_income").SumAsync(x => x.Amount));
            }
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}

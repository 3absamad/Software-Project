using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules.Accounts;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Tests.Accounts;

public sealed class WalletTopUpTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Top_up_is_balanced_authorized_and_idempotent(bool cash)
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var builder = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        await using var db = new PayLinkDbContext(new DbContextOptionsBuilder<PayLinkDbContext>().UseSqlServer(builder.ConnectionString).Options);
        var customer = Guid.NewGuid();
        var agent = Guid.NewGuid();
        var key = Guid.NewGuid();
        try
        {
            await db.Database.EnsureCreatedAsync();
            db.Set<Account>().AddRange(new Account { Id = customer, Phone = "01000000001", Role = AccountRole.Customer }, new Account { Id = agent, Phone = "01000000002", Role = AccountRole.Agent });
            db.Set<AgentProfile>().Add(new AgentProfile { AccountId = agent, IsAuthorized = cash });
            db.Set<WalletAccount>().Add(new WalletAccount { Id = customer });
            await db.SaveChangesAsync();
            var service = new WalletTopUpService(db, TimeProvider.System);
            var source = cash ? TopUpSource.AgentCash : TopUpSource.Card;
            var actor = cash ? agent : customer;
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.TopUpAsync(customer, customer, Guid.NewGuid(), 500m, TopUpSource.AgentCash, default));
            await Assert.ThrowsAsync<ArgumentException>(() => service.TopUpAsync(actor, customer, key, 0m, source, default));
            var id = await service.TopUpAsync(actor, customer, key, 500m, source, default);
            Assert.Equal(id, await service.TopUpAsync(actor, customer, key, 500m, source, default));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.TopUpAsync(actor, customer, key, 501m, source, default));
            Assert.Equal(500m, await db.Set<LedgerEntry>().Where(x => x.AccountId == customer && x.Bucket == "available").SumAsync(x => x.Amount));
            Assert.Equal(0m, await db.Set<LedgerEntry>().Where(x => x.TransactionId == id).SumAsync(x => x.Amount));
            Assert.Equal(1, await db.Set<TopUpRecord>().CountAsync());
            var audit = await db.Set<PayLink.Modules.Accounts.Audit.AuditLog>().SingleAsync();
            Assert.Equal(cash ? "Agent" : "Customer", audit.Role);
            Assert.Equal(id, audit.LedgerId);
            Assert.Equal(actor.ToString(), audit.Actor);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}

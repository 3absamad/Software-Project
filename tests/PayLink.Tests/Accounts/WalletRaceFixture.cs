using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules.Accounts.Wallet;
namespace PayLink.Tests.Accounts;
public sealed class WalletRaceFixture(PayLinkDbContext db) : IWalletRaceFixture
{
    public async Task SeedAsync(Guid accountId, decimal amount)
    {
        db.Set<PayLink.Modules.Accounts.Account>().Add(new PayLink.Modules.Accounts.Account
        { Id = accountId, Phone = accountId.ToString("N"), CreatedAt = DateTimeOffset.UtcNow });
        db.Set<PayLink.Modules.Accounts.CustomerProfile>().Add(new PayLink.Modules.Accounts.CustomerProfile { AccountId = accountId });
        var id = Guid.NewGuid();
        db.Set<WalletAccount>().Add(new WalletAccount { Id = accountId });
        db.Set<LedgerTransaction>().Add(new LedgerTransaction { Id = id, Operation = "topup", At = DateTimeOffset.UtcNow });
        db.Set<LedgerEntry>().AddRange(
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, AccountId = accountId, Bucket = "available", Amount = amount },
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, Bucket = "funding", Amount = -amount });
        new PayLink.Modules.Accounts.Audit.AuditService(db).Record(new PayLink.Contracts.AuditItem("system", "topup", id.ToString(), "test_funding", DateTimeOffset.UtcNow), id);
        await db.SaveChangesAsync();
    }
    public async Task<(decimal Available, decimal Held)> ReadAsync(Guid accountId)
    {
        var entries = db.Set<LedgerEntry>().AsNoTracking().Where(x => x.AccountId == accountId);
        return (await entries.Where(x => x.Bucket == "available").SumAsync(x => x.Amount), await entries.Where(x => x.Bucket == "held").SumAsync(x => x.Amount));
    }
}

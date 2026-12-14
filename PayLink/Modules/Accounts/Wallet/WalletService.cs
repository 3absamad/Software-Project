using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;

namespace PayLink.Modules.Accounts.Wallet;

// Green checkpoint: conditional reservation only. Settlement and fraud follow.
public sealed class WalletService(PayLinkDbContext db, TimeProvider clock) : IWallet
{
    public async Task<Decision> TryHoldAsync(Order order, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned transaction is required.");
        if (order.Price.Amount <= 0 || order.Price.Fee < 0 ||
            decimal.Round(order.Price.Total, 2) != order.Price.Total)
            return new Decision(false, "invalid_amount");

        // SQL Server retains the update lock until the caller commits or rolls back.
        var account = await db.Set<WalletAccount>()
            .FromSqlInterpolated($"SELECT * FROM [wallets] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {order.AccountId}")
            .AsNoTracking().SingleOrDefaultAsync(ct);
        if (account is null)
            return new Decision(false, "wallet_not_found");

        var prior = await db.Set<LedgerTransaction>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PaymentId == order.PaymentId && x.Operation == "hold", ct);
        if (prior is not null)
        {
            var held = await db.Set<LedgerEntry>().AsNoTracking().AnyAsync(x =>
                x.TransactionId == prior.Id && x.AccountId == order.AccountId &&
                x.Bucket == "held" && x.Amount == order.Price.Total, ct);
            return held ? new Decision(true, null) : new Decision(false, "payment_mismatch");
        }

        var available = await db.Set<LedgerEntry>().Where(x =>
            x.AccountId == order.AccountId && x.Bucket == "available").SumAsync(x => x.Amount, ct);
        if (available < order.Price.Total)
            return new Decision(false, "insufficient_funds");

        var id = Guid.NewGuid();
        db.Set<LedgerTransaction>().Add(new LedgerTransaction
        {
            Id = id, PaymentId = order.PaymentId, Operation = "hold", At = clock.GetUtcNow()
        });
        db.Set<LedgerEntry>().AddRange(
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, AccountId = order.AccountId, Bucket = "available", Amount = -order.Price.Total },
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, AccountId = order.AccountId, Bucket = "held", Amount = order.Price.Total });
        await db.SaveChangesAsync(ct);
        return new Decision(true, null);
    }

    public Task CaptureAsync(Order order, CancellationToken ct) => throw new NotSupportedException();
    public Task ReleaseAsync(Order order, string reason, CancellationToken ct) => throw new NotSupportedException();
}

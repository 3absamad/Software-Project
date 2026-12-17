using Microsoft.EntityFrameworkCore;
using PayLink.Modules.Accounts.Audit;
using PayLink.Contracts;
using PayLink.Data;

namespace PayLink.Modules.Accounts.Wallet;

internal abstract class HoldHandler(HoldHandler? next)
{
    public abstract Task<Decision> HandleAsync(Order order, CancellationToken ct);
    protected Task<Decision> ForwardAsync(Order order, CancellationToken ct) =>
        (next ?? throw new InvalidOperationException("Missing hold handler.")).HandleAsync(order, ct);
}

internal sealed class AmountValidationHandler(HoldHandler next) : HoldHandler(next)
{
    public override Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        if (order.Price.Amount <= 0 || order.Price.Fee < 0 ||
            decimal.Round(order.Price.Total, 2) != order.Price.Total)
            return Task.FromResult(new Decision(false, "invalid_amount"));
        return ForwardAsync(order, ct);
    }
}

internal sealed class WalletLockHandler(PayLinkDbContext db, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        // The caller's transaction retains the lock throughout the chain.
        var account = await db.Set<WalletAccount>()
            .FromSqlInterpolated($"SELECT * FROM [wallets] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {order.AccountId}")
            .AsNoTracking().SingleOrDefaultAsync(ct);
        if (account is null)
            return new Decision(false, "wallet_not_found");
        return await ForwardAsync(order, ct);
    }
}

internal sealed class IdempotencyHandler(PayLinkDbContext db, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var prior = await db.Set<LedgerTransaction>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PaymentId == order.PaymentId && x.Operation == "hold", ct);
        if (prior is not null)
        {
            var held = await db.Set<LedgerEntry>().AsNoTracking().AnyAsync(x =>
                x.TransactionId == prior.Id && x.AccountId == order.AccountId &&
                x.Bucket == "held" && x.Amount == order.Price.Total, ct);
            return held && prior.Principal == order.Price.Amount ? new Decision(true, null) : new Decision(false, "payment_mismatch");
        }
        return await ForwardAsync(order, ct);
    }
}

internal sealed class BalanceValidationHandler(PayLinkDbContext db, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var available = await db.Set<LedgerEntry>().Where(x =>
            x.AccountId == order.AccountId && x.Bucket == "available").SumAsync(x => x.Amount, ct);
        if (available < order.Price.Total)
            return new Decision(false, "insufficient_funds");
        return await ForwardAsync(order, ct);
    }
}

internal sealed class LedgerHoldHandler(PayLinkDbContext db, TimeProvider clock) : HoldHandler(null)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        db.Set<LedgerTransaction>().Add(new LedgerTransaction
        {
            Id = id,
            PaymentId = order.PaymentId,
            Principal = order.Price.Amount,
            Operation = "hold",
            At = clock.GetUtcNow()
        });
        db.Set<LedgerEntry>().AddRange(
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, AccountId = order.AccountId, Bucket = "available", Amount = -order.Price.Total },
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, AccountId = order.AccountId, Bucket = "held", Amount = order.Price.Total });
        new AuditService(db).Record(new AuditItem((order.AgentId ?? order.AccountId).ToString(), "hold", order.Reference, "funds_reserved", clock.GetUtcNow()), id, order.AgentId.HasValue ? "Agent" : "Customer");
        await db.SaveChangesAsync(ct);
        return new Decision(true, null);
    }
}

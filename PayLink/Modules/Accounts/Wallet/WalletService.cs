
using Microsoft.EntityFrameworkCore;
using PayLink.Modules.Accounts.Audit;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Accounts.Fraud;

namespace PayLink.Modules.Accounts.Wallet;

public sealed class WalletService(
    PayLinkDbContext db,
    TimeProvider clock) : IWallet
{
    public Task<Decision> TryHoldAsync(
        Order order, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "A caller-owned transaction is required.");

        HoldHandler chain = new AmountValidationHandler(
            new WalletLockHandler(db,
                new IdempotencyHandler(db,
                    new FraudAttemptHandler(db, clock,
                        new BlockedAccountHandler(db, clock,
                            new VelocityHandler(db, clock,
                                new PaymentLimitHandler(db,
                                    new DailyLimitHandler(db, clock,
                                        new BalanceValidationHandler(db,
                                            new LedgerHoldHandler(db, clock))))))))));

        return chain.HandleAsync(order, ct);
    }

    public Task CaptureAsync(
        Order order, CancellationToken ct)
        => SettleAsync(order, true, "biller_confirmed", ct);

    public Task ReleaseAsync(
        Order order, string reason, CancellationToken ct)
        => SettleAsync(order, false, reason, ct);

    private async Task SettleAsync(
        Order order, bool capture, string reason, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException(
                "A caller-owned transaction is required.");

        var price = order.Price;

        if (price.Amount <= 0 ||
            price.Fee < 0 ||
            price.Commission < 0 ||
            price.Commission > price.Fee ||
            decimal.Round(price.Amount, 2) != price.Amount ||
            decimal.Round(price.Fee, 2) != price.Fee ||
            decimal.Round(price.Commission, 2) != price.Commission ||
            (order.AgentId is null && price.Commission != 0))
        {
            throw new InvalidOperationException("invalid_amount");
        }

        var account = await db.Set<WalletAccount>()
            .FromSqlInterpolated(
                $"SELECT * FROM [wallets] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {order.AccountId}")
            .AsNoTracking()
            .SingleOrDefaultAsync(ct);

        if (account is null)
            throw new InvalidOperationException("wallet_not_found");

        var transactions = await db.Set<LedgerTransaction>()
            .AsNoTracking()
            .Where(x => x.PaymentId == order.PaymentId)
            .ToListAsync(ct);

        var hold = transactions.SingleOrDefault(
            x => x.Operation == "hold");

        if (hold is null)
            throw new InvalidOperationException("hold_not_found");

        var validHold = await db.Set<LedgerEntry>()
            .AsNoTracking()
            .AnyAsync(x =>
                x.TransactionId == hold.Id &&
                x.AccountId == order.AccountId &&
                x.Bucket == "held" &&
                x.Amount == price.Total, ct);

        if (!validHold || hold.Principal != price.Amount)
            throw new InvalidOperationException("payment_mismatch");

        var operation = capture ? "capture" : "release";
        var opposite = capture ? "release" : "capture";

        if (transactions.Any(x => x.Operation == opposite))
            throw new InvalidOperationException(
                "payment_already_settled");

        if (transactions.Any(x => x.Operation == operation))
            return;

        var held = await db.Set<LedgerEntry>()
            .Where(x =>
                x.AccountId == order.AccountId &&
                x.Bucket == "held")
            .SumAsync(x => x.Amount, ct);

        if (held < price.Total)
            throw new InvalidOperationException(
                "insufficient_held_funds");

        var id = Guid.NewGuid();

        db.Set<LedgerTransaction>().Add(
            new LedgerTransaction
            {
                Id = id,
                PaymentId = order.PaymentId,
                Operation = operation,
                At = clock.GetUtcNow()
            });

        void AddEntry(Guid? accountId, string bucket, decimal amount)
        {
            if (amount == 0m)
                return;

            db.Set<LedgerEntry>().Add(new LedgerEntry
            {
                Id = Guid.NewGuid(),
                TransactionId = id,
                AccountId = accountId,
                Bucket = bucket,
                Amount = amount
            });
        }

        AddEntry(order.AccountId, "held", -price.Total);

        if (capture)
        {
            AddEntry(null, "biller_payable", price.Amount);
            AddEntry(null, "fee_income", price.Fee);

            if (order.AgentId is Guid agentId &&
                price.Commission > 0m)
            {
                AddEntry(null, "fee_income", -price.Commission);
                AddEntry(agentId, "available", price.Commission);
            }
        }
        else
        {
            AddEntry(order.AccountId, "available", price.Total);
        }

        var audit = new AuditService(db);
        audit.Record(new AuditItem("system", operation, order.Reference, reason, clock.GetUtcNow()), id);
        if (capture && price.Commission > 0m)
            audit.Record(new AuditItem("system", "commission", order.Reference, "agent_commission", clock.GetUtcNow()), id);
        await db.SaveChangesAsync(ct);
    }
}


using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;

namespace PayLink.Modules.Accounts.Wallet;

public sealed class WalletService(PayLinkDbContext db, TimeProvider clock) : IWallet
{
    public Task<Decision> TryHoldAsync(Order order, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A caller-owned transaction is required.");
        HoldHandler chain = new AmountValidationHandler(
            new WalletLockHandler(db,
                new IdempotencyHandler(db,
                    new BalanceValidationHandler(db,
                        new LedgerHoldHandler(db, clock)))));
        return chain.HandleAsync(order, ct);
    }

    public Task CaptureAsync(Order order, CancellationToken ct) => throw new NotSupportedException();
    public Task ReleaseAsync(Order order, string reason, CancellationToken ct) => throw new NotSupportedException();
}

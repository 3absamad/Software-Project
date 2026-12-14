using PayLink.Contracts;
namespace PayLink.Modules.Accounts.Wallet;
// Red checkpoint only: no reservation behavior has been implemented yet.
public sealed class WalletService : IWallet
{
    public Task<Decision> TryHoldAsync(Order order, CancellationToken ct) => Task.FromResult(new Decision(false, "not_implemented"));
    public Task CaptureAsync(Order order, CancellationToken ct) => throw new NotSupportedException();
    public Task ReleaseAsync(Order order, string reason, CancellationToken ct) => throw new NotSupportedException();
}

using System.Collections.Concurrent;
using PayLink.Contracts;

namespace PayLink.Tests.Checkout.Fakes;

public sealed class TestTimeProvider(DateTimeOffset initialUtc) : TimeProvider
{
    private DateTimeOffset _utcNow = initialUtc;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
}

public sealed class FakeAudit : IAudit
{
    public List<AuditItem> Items { get; } = [];

    public void Record(AuditItem item) => Items.Add(item);
}

public sealed class FakeEventOutbox : IEventOutbox
{
    public List<PaymentEvent> Events { get; } = [];

    public void Enqueue(PaymentEvent message) => Events.Add(message);
}

public sealed class FakeWallet : IWallet
{
    private sealed class WalletBalances
    {
        public decimal Available { get; set; }
        public decimal Held { get; set; }
    }

    private readonly object _sync = new();
    private readonly Dictionary<Guid, WalletBalances> _wallets = new();
    private readonly Dictionary<Guid, decimal> _activeHolds = new();
    private readonly HashSet<Guid> _captured = [];
    private readonly HashSet<Guid> _released = [];

    public Func<Order, Decision?>? OverrideDecision { get; set; }
    public int HoldAttempts { get; private set; }
    public int CaptureCalls { get; private set; }
    public int ReleaseCalls { get; private set; }

    public void Seed(Guid accountId, decimal availableBalance)
    {
        lock (_sync)
        {
            _wallets[accountId] = new WalletBalances { Available = availableBalance, Held = 0m };
        }
    }

    public (decimal Available, decimal Held) GetBalances(Guid accountId)
    {
        lock (_sync)
        {
            return _wallets.TryGetValue(accountId, out var w) ? (w.Available, w.Held) : (0m, 0m);
        }
    }

    public Task<Decision> TryHoldAsync(Order order, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
        {
            HoldAttempts++;
            if (OverrideDecision?.Invoke(order) is { } custom)
            {
                return Task.FromResult(custom);
            }

            if (!_wallets.TryGetValue(order.AccountId, out var wallet))
            {
                return Task.FromResult(new Decision(false, "wallet_not_found"));
            }

            if (_activeHolds.ContainsKey(order.PaymentId))
            {
                return Task.FromResult(new Decision(true, null));
            }

            if (wallet.Available < order.Price.Total)
            {
                return Task.FromResult(new Decision(false, "insufficient_funds"));
            }

            wallet.Available -= order.Price.Total;
            wallet.Held += order.Price.Total;
            _activeHolds[order.PaymentId] = order.Price.Total;
            return Task.FromResult(new Decision(true, null));
        }
    }

    public Task CaptureAsync(Order order, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
        {
            CaptureCalls++;
            if (_captured.Contains(order.PaymentId))
            {
                return Task.CompletedTask;
            }

            if (!_activeHolds.TryGetValue(order.PaymentId, out var held))
            {
                throw new InvalidOperationException("hold_not_found");
            }

            var wallet = _wallets[order.AccountId];
            wallet.Held -= held;
            _activeHolds.Remove(order.PaymentId);
            _captured.Add(order.PaymentId);

            if (order.AgentId is Guid agentId && order.Price.Commission > 0m)
            {
                if (!_wallets.TryGetValue(agentId, out var agentWallet))
                {
                    agentWallet = new WalletBalances();
                    _wallets[agentId] = agentWallet;
                }

                agentWallet.Available += order.Price.Commission;
            }

            return Task.CompletedTask;
        }
    }

    public Task ReleaseAsync(Order order, string reason, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
        {
            ReleaseCalls++;
            if (_released.Contains(order.PaymentId))
            {
                return Task.CompletedTask;
            }

            if (!_activeHolds.TryGetValue(order.PaymentId, out var held))
            {
                throw new InvalidOperationException("hold_not_found");
            }

            var wallet = _wallets[order.AccountId];
            wallet.Held -= held;
            wallet.Available += held;
            _activeHolds.Remove(order.PaymentId);
            _released.Add(order.PaymentId);
            return Task.CompletedTask;
        }
    }
}

public sealed class FakeBillers : IBillers
{
    public ConcurrentQueue<Outcome> QuerySequence { get; } = new();
    public Func<Inquiry, CancellationToken, Task<Bill>>? OnInquire { get; set; }
    public Func<Order, CancellationToken, Task<Outcome>>? OnSend { get; set; }
    public Func<string, string, CancellationToken, Task<Outcome>>? OnQuery { get; set; }

    public int InquireCalls { get; private set; }
    public int SendCalls { get; private set; }
    public int QueryCalls { get; private set; }

    public Task<Bill> InquireAsync(Inquiry request, CancellationToken ct)
    {
        InquireCalls++;
        if (OnInquire is not null)
        {
            return OnInquire(request, ct);
        }

        var amount = request.Amount ?? 350.00m;
        return Task.FromResult(new Bill(amount, 5.00m, 10000.00m));
    }

    public Task<Outcome> SendAsync(Order order, CancellationToken ct)
    {
        SendCalls++;
        if (OnSend is not null)
        {
            return OnSend(order, ct);
        }

        return Task.FromResult(new Outcome(BillerOutcome.Confirmed, $"EXT-{order.Reference}", null));
    }

    public Task<Outcome> QueryAsync(string billerCode, string reference, CancellationToken ct)
    {
        QueryCalls++;
        if (OnQuery is not null)
        {
            return OnQuery(billerCode, reference, ct);
        }

        if (QuerySequence.TryDequeue(out var next))
        {
            return Task.FromResult(next);
        }

        return Task.FromResult(new Outcome(BillerOutcome.Inconclusive, null, "Still unknown."));
    }
}

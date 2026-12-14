namespace PayLink.Contracts;

// Shared integration boundary. Prices are EGP. Use UTC instants and Cairo calendar days.
public enum PaymentState { Initiated, FundsHeld, SentToBiller, Completed, Failed, Unknown, Rejected, Refunded }
public enum BillerOutcome { Confirmed, Refused, Accepted, Inconclusive }
public sealed record Quote(decimal Amount, decimal Fee, decimal Commission)
{
    public decimal Total => Amount + Fee;
}

public sealed record Order(Guid PaymentId, string Reference, Guid AccountId, Guid? AgentId,
    string BillerCode, string ServiceCode, string Subscriber, Quote Price);
public sealed record Decision(bool Allowed, string? Reason);
public sealed record AuditItem(string Actor, string Action, string Reference, string Reason, DateTimeOffset At);
public sealed record Inquiry(string BillerCode, string ServiceCode, string Subscriber, decimal? Amount);
public sealed record Bill(decimal Amount, decimal Minimum, decimal Maximum);
public sealed record Outcome(BillerOutcome Status, string? ExternalReference, string? Reason);
public sealed record PaymentView(Order Order, PaymentState State, DateTimeOffset At, string? Reason);
public sealed record PaymentEvent(Guid EventId, PaymentView Payment);

// M1. Use the caller's scoped DbContext and transaction for all mutations.
public interface IWallet
{
    Task<Decision> TryHoldAsync(Order order, CancellationToken ct);
    Task CaptureAsync(Order order, CancellationToken ct);
    Task ReleaseAsync(Order order, string reason, CancellationToken ct);
}

public interface IAudit
{
    void Record(AuditItem item);
}

// M2. The caller of ResolveAsync must never make financial changes itself.
public interface IPricing
{
    Task<Quote> QuoteAsync(Inquiry request, decimal amount, Guid? agentId, CancellationToken ct);
}

public interface IPayments
{
    Task<PaymentView?> FindAsync(string reference, CancellationToken ct);
    Task<PaymentView?> ResolveAsync(string reference, Outcome outcome, string sourceId, CancellationToken ct);
    Task<IReadOnlyList<PaymentView>> ListAsync(string billerCode, DateOnly day, CancellationToken ct);
}

// M3. Gateways hide the wire format and never capture or release funds.
public interface IBillers
{
    Task<Bill> InquireAsync(Inquiry request, CancellationToken ct);
    Task<Outcome> SendAsync(Order order, CancellationToken ct);
    Task<Outcome> QueryAsync(string billerCode, string reference, CancellationToken ct);
}

// M4. Enqueue only stages a message in the current transaction. Dispatch after commit.
public interface IEventOutbox
{
    void Enqueue(PaymentEvent message);
}

using PayLink.Contracts;

namespace PayLink.Modules.Checkout.Payments;

public enum IdempotencyStatus
{
    InProgress,
    Completed
}

public enum RetryJobStatus
{
    Pending,
    Succeeded,
    Exhausted,
    Cancelled
}

public sealed class BillInquiry
{
    public Guid Id { get; set; }
    public Guid CustomerAccountId { get; set; }
    public Guid? AgentAccountId { get; set; }
    public string BillerCode { get; set; } = string.Empty;
    public string ServiceCode { get; set; } = string.Empty;
    public string Subscriber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal Fee { get; set; }
    public decimal Commission { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid? ConsumedByPaymentId { get; set; }

    public decimal Total => Amount + Fee;
}

public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid InquiryId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public Guid CustomerAccountId { get; set; }
    public Guid? AgentAccountId { get; set; }
    public string BillerCode { get; set; } = string.Empty;
    public string ServiceCode { get; set; } = string.Empty;
    public string Subscriber { get; set; } = string.Empty;
    public decimal BillAmount { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal AgentCommission { get; set; }
    public decimal TotalAmount { get; set; }
    public PaymentState State { get; set; }
    public byte[] Version { get; set; } = [];
    public string? BillerReference { get; set; }
    public string? FailureReason { get; set; }
    public int RetryCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DispatchedAt { get; set; }
    public DateTimeOffset? CallbackDeadlineAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public List<PaymentHistoryEntry> History { get; } = [];

    public Order ToOrder() =>
        new(
            Id,
            Reference,
            CustomerAccountId,
            AgentAccountId,
            BillerCode,
            ServiceCode,
            Subscriber,
            new Quote(BillAmount, ServiceFee, AgentCommission));

    public PaymentView ToView(string? reason = null) =>
        new(ToOrder(), State, UpdatedAt, reason ?? FailureReason);
}

public sealed class PaymentHistoryEntry
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public int SequenceNo { get; set; }
    public PaymentState State { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed class IdempotencyRecord
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? PaymentId { get; set; }
    public string RequestHash { get; set; } = string.Empty;
    public IdempotencyStatus Status { get; set; }
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBody { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class PaymentResolutionSource
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public string SourceId { get; set; } = string.Empty;
    public DateTimeOffset RecordedAt { get; set; }
}

public sealed class PaymentRetryJob
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string BillerCode { get; set; } = string.Empty;
    public int AttemptCount { get; set; }
    public RetryJobStatus Status { get; set; }
    public DateTimeOffset UnknownEnteredAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public string? LastError { get; set; }
}

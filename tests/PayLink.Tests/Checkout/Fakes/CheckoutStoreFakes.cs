using PayLink.Contracts;
using PayLink.Modules.Checkout.Payments;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Tests.Checkout.Fakes;

public sealed class InMemoryPricingStore : IPricingStore
{
    private readonly Dictionary<string, FeeRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Promotion> _promotions = new(StringComparer.OrdinalIgnoreCase);

    public InMemoryPricingStore()
    {
        var seededAt = new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);
        _rules["electricity"] = new FeeRule
        {
            Id = Guid.NewGuid(),
            ServiceCode = "electricity",
            FeeType = FeeRuleType.Fixed,
            FixedAmount = 2.50m,
            UpdatedAt = seededAt
        };
        _rules["water"] = new FeeRule
        {
            Id = Guid.NewGuid(),
            ServiceCode = "water",
            FeeType = FeeRuleType.Fixed,
            FixedAmount = 2.50m,
            UpdatedAt = seededAt
        };
        _rules["mobile"] = new FeeRule
        {
            Id = Guid.NewGuid(),
            ServiceCode = "mobile",
            FeeType = FeeRuleType.Percentage,
            PercentageRate = 0.0150m,
            MinFee = 1.00m,
            UpdatedAt = seededAt
        };
        _rules["internet"] = new FeeRule
        {
            Id = Guid.NewGuid(),
            ServiceCode = "internet",
            FeeType = FeeRuleType.Tiered,
            TieredThreshold = 200.00m,
            TieredLowFee = 2.00m,
            TieredHighFee = 4.00m,
            UpdatedAt = seededAt
        };
    }

    public Task<FeeRule?> FindFeeRuleAsync(string serviceCode, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_rules.TryGetValue(serviceCode, out var rule) ? CloneRule(rule) : null);
    }

    public Task<Promotion?> FindActivePromotionAsync(string billerCode, DateTimeOffset instant, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_promotions.TryGetValue(billerCode, out var promo) && promo.IsApplicableAt(instant))
        {
            return Task.FromResult<Promotion?>(ClonePromo(promo));
        }

        return Task.FromResult<Promotion?>(null);
    }

    public Task<FeeRule> UpsertFeeRuleAsync(
        string serviceCode,
        UpdateFeeRuleRequest request,
        DateTimeOffset now,
        IAudit audit,
        Guid actorId,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _rules.TryGetValue(serviceCode, out var existing);
        var previous = existing is null
            ? "none"
            : $"{existing.FeeType}:{existing.FixedAmount:0.00}/{existing.PercentageRate:0.0000}/{existing.MinFee:0.00}/{existing.TieredThreshold:0.00}/{existing.TieredLowFee:0.00}/{existing.TieredHighFee:0.00}";

        var rule = existing ?? new FeeRule { Id = Guid.NewGuid(), ServiceCode = serviceCode };
        rule.FeeType = request.FeeType;
        rule.FixedAmount = MoneyRounding.Round(request.FixedAmount);
        rule.PercentageRate = decimal.Round(request.PercentageRate, 4, MidpointRounding.ToEven);
        rule.MinFee = MoneyRounding.Round(request.MinFee);
        rule.TieredThreshold = MoneyRounding.Round(request.TieredThreshold);
        rule.TieredLowFee = MoneyRounding.Round(request.TieredLowFee);
        rule.TieredHighFee = MoneyRounding.Round(request.TieredHighFee);
        rule.UpdatedAt = now;
        _rules[serviceCode] = rule;

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? $"fee_rule_updated ({previous})"
            : $"{request.Reason.Trim()} ({previous})";
        audit.Record(new AuditItem(actorId.ToString(), "fee_rule_update", serviceCode, reason, now));
        return Task.FromResult(CloneRule(rule));
    }

    public Task<Promotion> UpsertPromotionAsync(
        string billerCode,
        UpdatePromotionRequest request,
        DateTimeOffset now,
        IAudit audit,
        Guid actorId,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _promotions.TryGetValue(billerCode, out var existing);
        var promo = existing ?? new Promotion { Id = Guid.NewGuid(), BillerCode = billerCode };
        promo.StartDate = request.StartDate;
        promo.EndDate = request.EndDate;
        promo.PromotionalFee = MoneyRounding.Round(request.PromotionalFee);
        promo.IsActive = request.IsActive;
        promo.UpdatedAt = now;
        _promotions[billerCode] = promo;

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? $"promotion_updated (active={promo.IsActive}, fee={promo.PromotionalFee:0.00})"
            : request.Reason.Trim();
        audit.Record(new AuditItem(actorId.ToString(), "promotion_update", billerCode, reason, now));
        return Task.FromResult(ClonePromo(promo));
    }

    private static FeeRule CloneRule(FeeRule r) => new()
    {
        Id = r.Id,
        ServiceCode = r.ServiceCode,
        FeeType = r.FeeType,
        FixedAmount = r.FixedAmount,
        PercentageRate = r.PercentageRate,
        MinFee = r.MinFee,
        TieredThreshold = r.TieredThreshold,
        TieredLowFee = r.TieredLowFee,
        TieredHighFee = r.TieredHighFee,
        UpdatedAt = r.UpdatedAt
    };

    private static Promotion ClonePromo(Promotion p) => new()
    {
        Id = p.Id,
        BillerCode = p.BillerCode,
        StartDate = p.StartDate,
        EndDate = p.EndDate,
        PromotionalFee = p.PromotionalFee,
        IsActive = p.IsActive,
        UpdatedAt = p.UpdatedAt
    };
}

public sealed class InMemoryCheckoutStore : ICheckoutStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, BillInquiry> _inquiries = new();
    private readonly Dictionary<string, Payment> _paymentsByRef = new(StringComparer.Ordinal);
    private readonly Dictionary<(Guid AccountId, string Key), IdempotencyRecord> _idempotency = new();
    private readonly Dictionary<Guid, List<PaymentHistoryEntry>> _historyByPayment = new();
    private readonly Dictionary<Guid, AgentCommission> _commissionsByPayment = new();
    private readonly Dictionary<Guid, PaymentRetryJob> _retryJobsByPayment = new();
    private readonly HashSet<(Guid PaymentId, string SourceId)> _resolutionSources = [];

    public IReadOnlyList<AgentCommission> Commissions => _commissionsByPayment.Values.ToList();
    public IReadOnlyList<PaymentRetryJob> RetryJobs => _retryJobsByPayment.Values.ToList();

    public async Task<BillInquiry?> FindInquiryAsync(Guid inquiryId, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return _inquiries.TryGetValue(inquiryId, out var inquiry) ? CloneInquiry(inquiry) : null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AddInquiryAsync(BillInquiry inquiry, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            _inquiries[inquiry.Id] = CloneInquiry(inquiry);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IdempotencyClaimResult> ClaimIdempotencyAsync(
        Guid accountId,
        string idempotencyKey,
        string requestHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var composite = (accountId, idempotencyKey);
            if (_idempotency.TryGetValue(composite, out var existing))
            {
                if (existing.ExpiresAt > now)
                {
                    if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
                    {
                        return new IdempotencyClaimResult(IdempotencyClaimOutcome.PayloadMismatch);
                    }

                    if (existing.Status == IdempotencyStatus.InProgress)
                    {
                        return new IdempotencyClaimResult(IdempotencyClaimOutcome.InProgress);
                    }

                    return new IdempotencyClaimResult(
                        IdempotencyClaimOutcome.Replay,
                        existing.ResponseStatusCode,
                        existing.ResponseBody);
                }

                if (existing.PaymentId.HasValue)
                {
                    return new IdempotencyClaimResult(IdempotencyClaimOutcome.PayloadMismatch);
                }

                existing.RequestHash = requestHash;
                existing.Status = IdempotencyStatus.InProgress;
                existing.ResponseStatusCode = null;
                existing.ResponseBody = null;
                existing.CreatedAt = now;
                existing.ExpiresAt = expiresAt;
                return new IdempotencyClaimResult(IdempotencyClaimOutcome.Claimed);
            }

            _idempotency[composite] = new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                IdempotencyKey = idempotencyKey,
                RequestHash = requestHash,
                Status = IdempotencyStatus.InProgress,
                CreatedAt = now,
                ExpiresAt = expiresAt
            };
            return new IdempotencyClaimResult(IdempotencyClaimOutcome.Claimed);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<Payment?> FindPaymentByReferenceAsync(string reference, bool includeHistory, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (!_paymentsByRef.TryGetValue(reference, out var payment))
            {
                return null;
            }

            return ClonePayment(payment, includeHistory ? _historyByPayment.GetValueOrDefault(payment.Id) : null);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<Payment>> ListPaymentsByBillerAndUtcWindowAsync(
        string billerCode,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return _paymentsByRef.Values
                .Where(p => string.Equals(p.BillerCode, billerCode, StringComparison.Ordinal)
                            && p.CreatedAt >= startUtc
                            && p.CreatedAt < endUtc)
                .OrderBy(p => p.CreatedAt)
                .Select(p => ClonePayment(p, null))
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<PaymentRetryJob>> GetDueRetryJobsAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return _retryJobsByPayment.Values
                .Where(j => j.Status == RetryJobStatus.Pending && j.NextAttemptAt <= now)
                .OrderBy(j => j.NextAttemptAt)
                .Take(batchSize)
                .Select(CloneJob)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<Payment>> GetExpiredCallbackPaymentsAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return _paymentsByRef.Values
                .Where(p => p.State == PaymentState.SentToBiller
                            && p.CallbackDeadlineAt.HasValue
                            && p.CallbackDeadlineAt.Value <= now)
                .OrderBy(p => p.CallbackDeadlineAt)
                .Take(batchSize)
                .Select(p => ClonePayment(p, null))
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<ICheckoutTransaction, Task<T>> action, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            await using var tx = new InMemoryTransaction(this);
            return await action(tx);
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed class InMemoryTransaction(InMemoryCheckoutStore store) : ICheckoutTransaction
    {
        private readonly List<(Guid InquiryId, Guid PaymentId)> _consumedInquiries = [];
        private readonly List<Payment> _newPayments = [];
        private readonly Dictionary<string, Payment> _updatedPayments = new(StringComparer.Ordinal);
        private readonly List<PaymentHistoryEntry> _newHistory = [];
        private readonly List<AgentCommission> _newCommissions = [];
        private readonly List<PaymentRetryJob> _upsertedJobs = [];
        private readonly List<(Guid PaymentId, string SourceId)> _newSources = [];
        private readonly List<(Guid AccountId, string Key, Guid? PaymentId, int StatusCode, string Body)> _completedIdempotency = [];
        private readonly List<(Guid AccountId, string Key)> _releasedIdempotency = [];

        public Task<bool> TryConsumeInquiryAsync(Guid inquiryId, Guid paymentId, CancellationToken ct)
        {
            if (!store._inquiries.TryGetValue(inquiryId, out var inquiry)
                || inquiry.ConsumedByPaymentId.HasValue
                || _consumedInquiries.Any(x => x.InquiryId == inquiryId))
            {
                return Task.FromResult(false);
            }

            _consumedInquiries.Add((inquiryId, paymentId));
            return Task.FromResult(true);
        }

        public void AddPayment(Payment payment) => _newPayments.Add(payment);

        public void AddHistory(PaymentHistoryEntry entry) => _newHistory.Add(entry);

        public void AddCommission(AgentCommission commission) => _newCommissions.Add(commission);

        public void AddRetryJob(PaymentRetryJob job) => _upsertedJobs.Add(job);

        public Task<PaymentRetryJob?> FindRetryJobAsync(Guid paymentId, CancellationToken ct)
        {
            var staged = _upsertedJobs.LastOrDefault(j => j.PaymentId == paymentId);
            if (staged is not null)
            {
                return Task.FromResult<PaymentRetryJob?>(staged);
            }

            if (store._retryJobsByPayment.TryGetValue(paymentId, out var existing))
            {
                var copy = CloneJob(existing);
                _upsertedJobs.Add(copy);
                return Task.FromResult<PaymentRetryJob?>(copy);
            }

            return Task.FromResult<PaymentRetryJob?>(null);
        }

        public Task<Payment?> FindPaymentForUpdateAsync(string reference, CancellationToken ct)
        {
            if (_updatedPayments.TryGetValue(reference, out var staged))
            {
                return Task.FromResult<Payment?>(staged);
            }

            if (store._paymentsByRef.TryGetValue(reference, out var existing))
            {
                var copy = ClonePayment(existing, store._historyByPayment.GetValueOrDefault(existing.Id));
                _updatedPayments[reference] = copy;
                return Task.FromResult<Payment?>(copy);
            }

            return Task.FromResult<Payment?>(null);
        }

        public Task<bool> HasResolutionSourceAsync(Guid paymentId, string sourceId, CancellationToken ct) =>
            Task.FromResult(store._resolutionSources.Contains((paymentId, sourceId))
                            || _newSources.Contains((paymentId, sourceId)));

        public void AddResolutionSource(PaymentResolutionSource source) =>
            _newSources.Add((source.PaymentId, source.SourceId));

        public Task CompleteIdempotencyAsync(
            Guid accountId,
            string key,
            Guid? paymentId,
            int statusCode,
            string responseBody,
            CancellationToken ct)
        {
            _completedIdempotency.Add((accountId, key, paymentId, statusCode, responseBody));
            return Task.CompletedTask;
        }

        public Task ReleaseInFlightIdempotencyAsync(Guid accountId, string key, CancellationToken ct)
        {
            _releasedIdempotency.Add((accountId, key));
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken ct)
        {
            foreach (var (inquiryId, paymentId) in _consumedInquiries)
            {
                store._inquiries[inquiryId].ConsumedByPaymentId = paymentId;
            }

            foreach (var p in _newPayments)
            {
                store._paymentsByRef[p.Reference] = ClonePayment(p, null);
                store._historyByPayment[p.Id] = [];
            }

            foreach (var (_, updated) in _updatedPayments)
            {
                store._paymentsByRef[updated.Reference] = ClonePayment(updated, null);
            }

            foreach (var h in _newHistory)
            {
                if (!store._historyByPayment.TryGetValue(h.PaymentId, out var list))
                {
                    list = [];
                    store._historyByPayment[h.PaymentId] = list;
                }

                list.Add(h);
            }

            foreach (var c in _newCommissions)
            {
                store._commissionsByPayment[c.PaymentId] = c;
            }

            foreach (var j in _upsertedJobs)
            {
                store._retryJobsByPayment[j.PaymentId] = CloneJob(j);
            }

            foreach (var source in _newSources)
            {
                store._resolutionSources.Add(source);
            }

            foreach (var (accountId, key, paymentId, statusCode, body) in _completedIdempotency)
            {
                var rec = store._idempotency[(accountId, key)];
                rec.PaymentId = paymentId;
                rec.Status = IdempotencyStatus.Completed;
                rec.ResponseStatusCode = statusCode;
                rec.ResponseBody = body;
            }

            foreach (var (accountId, key) in _releasedIdempotency)
            {
                if (store._idempotency.TryGetValue((accountId, key), out var rec)
                    && rec.Status == IdempotencyStatus.InProgress)
                {
                    store._idempotency.Remove((accountId, key));
                }
            }

            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static BillInquiry CloneInquiry(BillInquiry x) => new()
    {
        Id = x.Id,
        CustomerAccountId = x.CustomerAccountId,
        AgentAccountId = x.AgentAccountId,
        BillerCode = x.BillerCode,
        ServiceCode = x.ServiceCode,
        Subscriber = x.Subscriber,
        Amount = x.Amount,
        Fee = x.Fee,
        Commission = x.Commission,
        CreatedAt = x.CreatedAt,
        ExpiresAt = x.ExpiresAt,
        ConsumedByPaymentId = x.ConsumedByPaymentId
    };

    private static Payment ClonePayment(Payment x, List<PaymentHistoryEntry>? history)
    {
        var copy = new Payment
        {
            Id = x.Id,
            InquiryId = x.InquiryId,
            Reference = x.Reference,
            CustomerAccountId = x.CustomerAccountId,
            AgentAccountId = x.AgentAccountId,
            BillerCode = x.BillerCode,
            ServiceCode = x.ServiceCode,
            Subscriber = x.Subscriber,
            BillAmount = x.BillAmount,
            ServiceFee = x.ServiceFee,
            AgentCommission = x.AgentCommission,
            TotalAmount = x.TotalAmount,
            State = x.State,
            Version = x.Version,
            BillerReference = x.BillerReference,
            FailureReason = x.FailureReason,
            RetryCount = x.RetryCount,
            CreatedAt = x.CreatedAt,
            UpdatedAt = x.UpdatedAt,
            DispatchedAt = x.DispatchedAt,
            CallbackDeadlineAt = x.CallbackDeadlineAt,
            CompletedAt = x.CompletedAt
        };
        if (history is not null)
        {
            copy.History.AddRange(history.Select(h => new PaymentHistoryEntry
            {
                Id = h.Id,
                PaymentId = h.PaymentId,
                SequenceNo = h.SequenceNo,
                State = h.State,
                Actor = h.Actor,
                Reason = h.Reason,
                OccurredAt = h.OccurredAt
            }));
        }

        return copy;
    }

    private static PaymentRetryJob CloneJob(PaymentRetryJob j) => new()
    {
        Id = j.Id,
        PaymentId = j.PaymentId,
        Reference = j.Reference,
        BillerCode = j.BillerCode,
        AttemptCount = j.AttemptCount,
        Status = j.Status,
        UnknownEnteredAt = j.UnknownEnteredAt,
        NextAttemptAt = j.NextAttemptAt,
        LastAttemptAt = j.LastAttemptAt,
        LastError = j.LastError
    };
}

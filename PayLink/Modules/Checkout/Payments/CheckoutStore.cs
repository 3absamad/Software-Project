using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;

namespace PayLink.Modules.Checkout.Payments;

public enum IdempotencyClaimOutcome
{
    Claimed,
    Replay,
    InProgress,
    PayloadMismatch
}

public sealed record IdempotencyClaimResult(
    IdempotencyClaimOutcome Outcome,
    int? StatusCode = null,
    string? ResponseBody = null);

public interface ICheckoutTransaction : IAsyncDisposable
{
    Task<bool> TryConsumeInquiryAsync(Guid inquiryId, Guid paymentId, CancellationToken ct);
    void AddPayment(Payment payment);
    void AddHistory(PaymentHistoryEntry entry);
    void AddCommission(Pricing.AgentCommission commission);
    void AddRetryJob(PaymentRetryJob job);
    Task<PaymentRetryJob?> FindRetryJobAsync(Guid paymentId, CancellationToken ct);
    Task<Payment?> FindPaymentForUpdateAsync(string reference, CancellationToken ct);
    Task<bool> HasResolutionSourceAsync(Guid paymentId, string sourceId, CancellationToken ct);
    void AddResolutionSource(PaymentResolutionSource source);
    Task CompleteIdempotencyAsync(Guid accountId, string key, Guid? paymentId, int statusCode, string responseBody, CancellationToken ct);
    Task ReleaseInFlightIdempotencyAsync(Guid accountId, string key, CancellationToken ct);
    Task CommitAsync(CancellationToken ct);
}

public interface ICheckoutStore
{
    Task<BillInquiry?> FindInquiryAsync(Guid inquiryId, CancellationToken ct);
    Task AddInquiryAsync(BillInquiry inquiry, CancellationToken ct);
    Task<IdempotencyClaimResult> ClaimIdempotencyAsync(
        Guid accountId,
        string idempotencyKey,
        string requestHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct);
    Task<Payment?> FindPaymentByReferenceAsync(string reference, bool includeHistory, CancellationToken ct);
    Task<IReadOnlyList<Payment>> ListPaymentsByBillerAndUtcWindowAsync(
        string billerCode,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct);
    Task<IReadOnlyList<PaymentRetryJob>> GetDueRetryJobsAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
    Task<IReadOnlyList<Payment>> GetExpiredCallbackPaymentsAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
    Task<T> ExecuteInTransactionAsync<T>(Func<ICheckoutTransaction, Task<T>> action, CancellationToken ct);
}

public sealed class EfCheckoutStore(PayLinkDbContext db) : ICheckoutStore
{
    public Task<BillInquiry?> FindInquiryAsync(Guid inquiryId, CancellationToken ct) =>
        db.Set<BillInquiry>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == inquiryId, ct);

    public async Task AddInquiryAsync(BillInquiry inquiry, CancellationToken ct)
    {
        db.Set<BillInquiry>().Add(inquiry);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IdempotencyClaimResult> ClaimIdempotencyAsync(
        Guid accountId,
        string idempotencyKey,
        string requestHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.Set<IdempotencyRecord>()
            .FromSqlInterpolated(
                $"SELECT * FROM [idempotency_records] WITH (UPDLOCK, HOLDLOCK) WHERE [AccountId] = {accountId} AND [IdempotencyKey] = {idempotencyKey}")
            .SingleOrDefaultAsync(ct);

        if (existing is not null)
        {
            if (existing.ExpiresAt > now)
            {
                return EvaluateExisting(existing, requestHash);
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
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new IdempotencyClaimResult(IdempotencyClaimOutcome.Claimed);
        }

        db.Set<IdempotencyRecord>().Add(new IdempotencyRecord
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            IdempotencyKey = idempotencyKey,
            RequestHash = requestHash,
            Status = IdempotencyStatus.InProgress,
            CreatedAt = now,
            ExpiresAt = expiresAt
        });

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new IdempotencyClaimResult(IdempotencyClaimOutcome.Claimed);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var concurrent = await db.Set<IdempotencyRecord>()
                .AsNoTracking()
                .SingleAsync(x => x.AccountId == accountId && x.IdempotencyKey == idempotencyKey, ct);
            return EvaluateExisting(concurrent, requestHash);
        }
    }

    public Task<Payment?> FindPaymentByReferenceAsync(string reference, bool includeHistory, CancellationToken ct)
    {
        var query = db.Set<Payment>().AsNoTracking();
        if (includeHistory)
        {
            query = query.Include(p => p.History.OrderBy(h => h.SequenceNo));
        }

        return query.SingleOrDefaultAsync(p => p.Reference == reference, ct);
    }

    public async Task<IReadOnlyList<Payment>> ListPaymentsByBillerAndUtcWindowAsync(
        string billerCode,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken ct) =>
        await db.Set<Payment>()
            .AsNoTracking()
            .Where(p => p.BillerCode == billerCode && p.CreatedAt >= startUtc && p.CreatedAt < endUtc)
            .OrderBy(p => p.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentRetryJob>> GetDueRetryJobsAsync(DateTimeOffset now, int batchSize, CancellationToken ct) =>
        await db.Set<PaymentRetryJob>()
            .AsNoTracking()
            .Where(j => j.Status == RetryJobStatus.Pending && j.NextAttemptAt <= now)
            .OrderBy(j => j.NextAttemptAt)
            .Take(batchSize)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Payment>> GetExpiredCallbackPaymentsAsync(DateTimeOffset now, int batchSize, CancellationToken ct) =>
        await db.Set<Payment>()
            .AsNoTracking()
            .Where(p => p.State == PaymentState.SentToBiller && p.CallbackDeadlineAt != null && p.CallbackDeadlineAt <= now)
            .OrderBy(p => p.CallbackDeadlineAt)
            .Take(batchSize)
            .ToListAsync(ct);

    public async Task<T> ExecuteInTransactionAsync<T>(Func<ICheckoutTransaction, Task<T>> action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await using var checkoutTx = new EfCheckoutTransaction(db, tx);
        var result = await action(checkoutTx);
        return result;
    }

    private static IdempotencyClaimResult EvaluateExisting(IdempotencyRecord record, string requestHash)
    {
        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return new IdempotencyClaimResult(IdempotencyClaimOutcome.PayloadMismatch);
        }

        if (record.Status == IdempotencyStatus.InProgress)
        {
            return new IdempotencyClaimResult(IdempotencyClaimOutcome.InProgress);
        }

        return new IdempotencyClaimResult(IdempotencyClaimOutcome.Replay, record.ResponseStatusCode, record.ResponseBody);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    private sealed class EfCheckoutTransaction(
        PayLinkDbContext db,
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx) : ICheckoutTransaction
    {
        private bool _committed;

        public async Task<bool> TryConsumeInquiryAsync(Guid inquiryId, Guid paymentId, CancellationToken ct)
        {
            var rows = await db.Set<BillInquiry>()
                .Where(x => x.Id == inquiryId && x.ConsumedByPaymentId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.ConsumedByPaymentId, paymentId), ct);
            return rows == 1;
        }

        public void AddPayment(Payment payment) => db.Set<Payment>().Add(payment);

        public void AddHistory(PaymentHistoryEntry entry) => db.Set<PaymentHistoryEntry>().Add(entry);

        public void AddCommission(Pricing.AgentCommission commission) => db.Set<Pricing.AgentCommission>().Add(commission);

        public void AddRetryJob(PaymentRetryJob job) => db.Set<PaymentRetryJob>().Add(job);

        public Task<PaymentRetryJob?> FindRetryJobAsync(Guid paymentId, CancellationToken ct) =>
            db.Set<PaymentRetryJob>().SingleOrDefaultAsync(j => j.PaymentId == paymentId, ct);

        public async Task<Payment?> FindPaymentForUpdateAsync(string reference, CancellationToken ct)
        {
            var payment = await db.Set<Payment>()
                .FromSqlInterpolated($"SELECT * FROM [payments] WITH (UPDLOCK, HOLDLOCK) WHERE [Reference] = {reference}")
                .SingleOrDefaultAsync(ct);

            if (payment is not null)
            {
                await db.Entry(payment).Collection(p => p.History).LoadAsync(ct);
            }

            return payment;
        }

        public Task<bool> HasResolutionSourceAsync(Guid paymentId, string sourceId, CancellationToken ct) =>
            db.Set<PaymentResolutionSource>()
                .AsNoTracking()
                .AnyAsync(s => s.PaymentId == paymentId && s.SourceId == sourceId, ct);

        public void AddResolutionSource(PaymentResolutionSource source) => db.Set<PaymentResolutionSource>().Add(source);

        public async Task CompleteIdempotencyAsync(
            Guid accountId,
            string key,
            Guid? paymentId,
            int statusCode,
            string responseBody,
            CancellationToken ct)
        {
            var record = await db.Set<IdempotencyRecord>()
                .SingleAsync(x => x.AccountId == accountId && x.IdempotencyKey == key, ct);
            record.PaymentId = paymentId;
            record.Status = IdempotencyStatus.Completed;
            record.ResponseStatusCode = statusCode;
            record.ResponseBody = responseBody;
        }

        public async Task ReleaseInFlightIdempotencyAsync(Guid accountId, string key, CancellationToken ct)
        {
            await db.Set<IdempotencyRecord>()
                .Where(x => x.AccountId == accountId && x.IdempotencyKey == key && x.Status == IdempotencyStatus.InProgress)
                .ExecuteDeleteAsync(ct);
        }

        public async Task CommitAsync(CancellationToken ct)
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            _committed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_committed)
            {
                await tx.RollbackAsync(CancellationToken.None);
            }

            await tx.DisposeAsync();
        }
    }
}

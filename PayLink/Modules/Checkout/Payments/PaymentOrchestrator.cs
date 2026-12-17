using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Modules.Checkout.Payments;

public sealed record PaymentApiResponse(
    string Reference,
    PaymentState State,
    decimal Amount,
    decimal Fee,
    decimal Total,
    string? Reason);

public sealed record PaymentExecutionResult(
    int StatusCode,
    PaymentApiResponse? Body,
    string? ErrorCode = null,
    string? ErrorDetail = null)
{
    public bool IsProblem => Body is null;
}

public sealed record PaymentHistoryItemDto(
    int SequenceNo,
    PaymentState State,
    string Actor,
    string Reason,
    DateTimeOffset OccurredAt);

public sealed record PaymentHistoryDto(
    string Reference,
    Guid CustomerAccountId,
    Guid? AgentAccountId,
    string BillerCode,
    string ServiceCode,
    decimal Amount,
    decimal Fee,
    decimal Total,
    PaymentState State,
    string? BillerReference,
    string? FailureReason,
    IReadOnlyList<PaymentHistoryItemDto> History);

public sealed class PaymentOrchestrator(
    ICheckoutStore store,
    PaymentStateMachine stateMachine,
    TimeProvider clock,
    IOptions<CheckoutPricingOptions> options,
    ILogger<PaymentOrchestrator> logger,
    IWallet? wallet = null,
    IBillers? billers = null,
    IEventOutbox? outbox = null,
    IAudit? audit = null) : IPayments
{
    private sealed class InquiryAlreadyConsumedException : Exception;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly TimeZoneInfo CairoTimeZone = ResolveCairoTimeZone();

    private readonly CheckoutPricingOptions _options = options.Value;

    public async Task<PaymentExecutionResult> ExecutePaymentAsync(
        Guid callerAccountId,
        Guid inquiryId,
        string idempotencyKey,
        CancellationToken ct)
    {
        if (wallet is null || billers is null)
        {
            throw new InvalidOperationException("Required wallet or biller service is unavailable.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Trim().Length > 100)
        {
            return new PaymentExecutionResult(400, null, "invalid_idempotency_key", "Idempotency-Key header is required.");
        }

        var normalizedKey = idempotencyKey.Trim();
        var inquiry = await store.FindInquiryAsync(inquiryId, ct);
        if (inquiry is null)
        {
            return new PaymentExecutionResult(404, null, "inquiry_not_found", "Bill inquiry was not found.");
        }

        var authorized = inquiry.AgentAccountId.HasValue
            ? callerAccountId == inquiry.AgentAccountId.Value || callerAccountId == inquiry.CustomerAccountId
            : callerAccountId == inquiry.CustomerAccountId;

        if (!authorized)
        {
            return new PaymentExecutionResult(403, null, "forbidden", "Caller does not own this bill inquiry.");
        }

        var now = clock.GetUtcNow();
        var debitedAccountId = inquiry.CustomerAccountId;
        var requestHash = ComputeRequestHash(debitedAccountId, inquiry.AgentAccountId, inquiryId);

        var claim = await store.ClaimIdempotencyAsync(
            debitedAccountId,
            normalizedKey,
            requestHash,
            now,
            now.AddHours(_options.IdempotencyTtlHours),
            ct);

        switch (claim.Outcome)
        {
            case IdempotencyClaimOutcome.Replay:
                var cached = JsonSerializer.Deserialize<PaymentApiResponse>(claim.ResponseBody!, JsonOptions)!;
                return new PaymentExecutionResult(claim.StatusCode!.Value, cached);
            case IdempotencyClaimOutcome.InProgress:
                return new PaymentExecutionResult(409, null, "payment_in_progress", "A payment with this Idempotency-Key is already in progress.");
            case IdempotencyClaimOutcome.PayloadMismatch:
                return new PaymentExecutionResult(422, null, "idempotency_key_mismatch", "Idempotency-Key was already used for a different request.");
        }

        var paymentCreated = false;
        try
        {
            if (inquiry.ConsumedByPaymentId.HasValue)
            {
                await ReleaseClaimAsync(debitedAccountId, normalizedKey, ct);
                return new PaymentExecutionResult(422, null, "inquiry_already_consumed", "This bill inquiry has already been used.");
            }

            if (inquiry.ExpiresAt <= now)
            {
                await ReleaseClaimAsync(debitedAccountId, normalizedKey, ct);
                return new PaymentExecutionResult(422, null, "inquiry_expired", "Bill inquiry expired; please inquire again.");
            }

            if (inquiry.Amount <= 0m)
            {
                await ReleaseClaimAsync(debitedAccountId, normalizedKey, ct);
                return new PaymentExecutionResult(422, null, "no_outstanding_amount", "No payable bill amount is due.");
            }

            var paymentId = Guid.NewGuid();
            var reference = $"PL-{now:yyyyMMdd}-{paymentId.ToString("N")[..10].ToUpperInvariant()}";
            var actor = callerAccountId.ToString();

            var holdResult = await store.ExecuteInTransactionAsync(async tx =>
            {
                if (!await tx.TryConsumeInquiryAsync(inquiry.Id, paymentId, ct))
                {
                    throw new InquiryAlreadyConsumedException();
                }

                var payment = new Payment
                {
                    Id = paymentId,
                    InquiryId = inquiry.Id,
                    Reference = reference,
                    CustomerAccountId = inquiry.CustomerAccountId,
                    AgentAccountId = inquiry.AgentAccountId,
                    BillerCode = inquiry.BillerCode,
                    ServiceCode = inquiry.ServiceCode,
                    Subscriber = inquiry.Subscriber,
                    BillAmount = inquiry.Amount,
                    ServiceFee = inquiry.Fee,
                    AgentCommission = inquiry.Commission,
                    TotalAmount = inquiry.Total,
                    State = PaymentState.Initiated,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                tx.AddPayment(payment);
                tx.AddHistory(CreateHistoryEntry(payment, 1, PaymentState.Initiated, actor, "payment_initiated", now));
                paymentCreated = true;

                var decision = await wallet.TryHoldAsync(payment.ToOrder(), ct);
                if (!decision.Allowed)
                {
                    var rejectionReason = decision.Reason ?? "rejected";
                    payment.State = stateMachine.Transition(payment.State, PaymentState.Rejected);
                    payment.FailureReason = rejectionReason;
                    payment.UpdatedAt = now;
                    tx.AddHistory(CreateHistoryEntry(payment, 2, PaymentState.Rejected, "wallet", rejectionReason, now));
                    audit?.Record(new AuditItem(actor, "payment_rejected", reference, rejectionReason, now));

                    var body = ToApiResponse(payment);
                    var statusCode = MapRejectionStatusCode(rejectionReason);
                    await tx.CompleteIdempotencyAsync(
                        debitedAccountId,
                        normalizedKey,
                        payment.Id,
                        statusCode,
                        JsonSerializer.Serialize(body, JsonOptions),
                        ct);
                    await tx.CommitAsync(ct);
                    return new PaymentExecutionResult(statusCode, body);
                }

                payment.State = stateMachine.Transition(payment.State, PaymentState.FundsHeld);
                payment.UpdatedAt = now;
                tx.AddHistory(CreateHistoryEntry(payment, 2, PaymentState.FundsHeld, "wallet", "funds_held", now));
                await tx.CommitAsync(ct);
                return null;
            }, ct);

            if (holdResult is not null)
            {
                return holdResult;
            }

            // Short transaction 2: durably record dispatch intent before any external network call.
            Order orderToSend = null!;
            await store.ExecuteInTransactionAsync(async tx =>
            {
                var payment = await tx.FindPaymentForUpdateAsync(reference, ct)
                    ?? throw new InvalidOperationException("Held payment disappeared before dispatch.");
                var dispatchTime = clock.GetUtcNow();
                payment.State = stateMachine.Transition(payment.State, PaymentState.SentToBiller);
                payment.DispatchedAt = dispatchTime;
                payment.UpdatedAt = dispatchTime;
                tx.AddHistory(CreateHistoryEntry(payment, payment.History.Count + 1, PaymentState.SentToBiller, "system", "dispatch_intent", dispatchTime));
                orderToSend = payment.ToOrder();
                await tx.CommitAsync(ct);
                return true;
            }, ct);

            // Network call outside any SQL transaction.
            Outcome outcome;
            try
            {
                outcome = await billers.SendAsync(orderToSend, ct);
            }
            catch (Exception ex) when (ex is TimeoutException or HttpRequestException or IOException
                || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                outcome = new Outcome(BillerOutcome.Inconclusive, null, "No definitive biller response.");
            }

            // Short transaction 3: record outcome, financial settlement, outbox event, and idempotency response.
            return await store.ExecuteInTransactionAsync(async tx =>
            {
                var payment = await tx.FindPaymentForUpdateAsync(reference, ct)
                    ?? throw new InvalidOperationException("Dispatched payment was not found.");
                var resolvedAt = clock.GetUtcNow();

                if (!stateMachine.IsTerminal(payment.State))
                {
                    await ApplyOutcomeAsync(tx, payment, outcome, $"dispatch:{payment.Id:N}", resolvedAt, actor, isInitialDispatch: true, ct);
                }

                var body = ToApiResponse(payment);
                var statusCode = MapOutcomeStatusCode(payment.State);
                await tx.CompleteIdempotencyAsync(
                    debitedAccountId,
                    normalizedKey,
                    payment.Id,
                    statusCode,
                    JsonSerializer.Serialize(body, JsonOptions),
                    ct);
                await tx.CommitAsync(ct);
                return new PaymentExecutionResult(statusCode, body);
            }, ct);
        }
        catch (InquiryAlreadyConsumedException)
        {
            await ReleaseClaimAsync(debitedAccountId, normalizedKey, ct);
            return new PaymentExecutionResult(422, null, "inquiry_already_consumed", "This bill inquiry has already been used.");
        }
        catch
        {
            if (!paymentCreated)
            {
                await ReleaseClaimAsync(debitedAccountId, normalizedKey, CancellationToken.None);
            }

            throw;
        }
    }

    public async Task<PaymentView?> FindAsync(string reference, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        var payment = await store.FindPaymentByReferenceAsync(reference.Trim(), includeHistory: false, ct);
        return payment?.ToView();
    }

    public async Task<PaymentView?> ResolveAsync(string reference, Outcome outcome, string sourceId, CancellationToken ct)
    {
        if (wallet is null)
        {
            throw new InvalidOperationException("Wallet service is unavailable.");
        }

        if (string.IsNullOrWhiteSpace(reference) || string.IsNullOrWhiteSpace(sourceId))
        {
            return null;
        }

        var trimmedReference = reference.Trim();
        var trimmedSourceId = sourceId.Trim();

        return await store.ExecuteInTransactionAsync(async tx =>
        {
            var payment = await tx.FindPaymentForUpdateAsync(trimmedReference, ct);
            if (payment is null)
            {
                return null;
            }

            if (await tx.HasResolutionSourceAsync(payment.Id, trimmedSourceId, ct))
            {
                logger.LogInformation("Duplicate resolution source {SourceId} ignored for payment {Reference}.", trimmedSourceId, trimmedReference);
                return payment.ToView();
            }

            if (stateMachine.IsTerminal(payment.State))
            {
                logger.LogInformation(
                    "Late resolution {Outcome} from {SourceId} ignored because payment {Reference} is already terminal ({State}).",
                    outcome.Status, trimmedSourceId, trimmedReference, payment.State);
                tx.AddResolutionSource(new PaymentResolutionSource
                {
                    Id = Guid.NewGuid(),
                    PaymentId = payment.Id,
                    SourceId = trimmedSourceId,
                    RecordedAt = clock.GetUtcNow()
                });
                await tx.CommitAsync(ct);
                return payment.ToView();
            }

            if (outcome.Status is BillerOutcome.Inconclusive or BillerOutcome.Accepted)
            {
                return payment.ToView();
            }

            var resolvedAt = clock.GetUtcNow();
            await ApplyOutcomeAsync(tx, payment, outcome, trimmedSourceId, resolvedAt, "system", isInitialDispatch: false, ct);
            await tx.CommitAsync(ct);
            return payment.ToView();
        }, ct);
    }

    public async Task<IReadOnlyList<PaymentView>> ListAsync(string billerCode, DateOnly day, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(billerCode))
        {
            return [];
        }

        var startUtc = CairoBoundaryUtc(day.ToDateTime(TimeOnly.MinValue));
        var endUtc = CairoBoundaryUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var items = await store.ListPaymentsByBillerAndUtcWindowAsync(billerCode.Trim(), startUtc, endUtc, ct);
        return items.Select(p => p.ToView()).ToList();
    }

    public async Task<PaymentApiResponse?> GetPaymentStatusAsync(
        Guid callerAccountId,
        string callerRole,
        string reference,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        var payment = await store.FindPaymentByReferenceAsync(reference.Trim(), includeHistory: false, ct);
        if (payment is null)
        {
            return null;
        }

        var isPrivileged = callerRole is "Support" or "Admin";
        var isOwner = payment.CustomerAccountId == callerAccountId || payment.AgentAccountId == callerAccountId;
        if (!isPrivileged && !isOwner)
        {
            throw new UnauthorizedAccessException("Caller is not authorized to view this payment.");
        }

        return ToApiResponse(payment);
    }

    public async Task<PaymentHistoryDto?> GetPaymentHistoryAsync(string reference, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        var payment = await store.FindPaymentByReferenceAsync(reference.Trim(), includeHistory: true, ct);
        if (payment is null)
        {
            return null;
        }

        return new PaymentHistoryDto(
            payment.Reference,
            payment.CustomerAccountId,
            payment.AgentAccountId,
            payment.BillerCode,
            payment.ServiceCode,
            payment.BillAmount,
            payment.ServiceFee,
            payment.TotalAmount,
            payment.State,
            payment.BillerReference,
            payment.FailureReason,
            payment.History
                .OrderBy(h => h.SequenceNo)
                .Select(h => new PaymentHistoryItemDto(h.SequenceNo, h.State, h.Actor, h.Reason, h.OccurredAt))
                .ToList());
    }

    public async Task<bool> MarkCallbackTimedOutAsync(string reference, CancellationToken ct)
    {
        return await store.ExecuteInTransactionAsync(async tx =>
        {
            var payment = await tx.FindPaymentForUpdateAsync(reference, ct);
            if (payment is null || payment.State != PaymentState.SentToBiller)
            {
                return false;
            }

            var now = clock.GetUtcNow();
            await TransitionToUnknownAsync(tx, payment, now, "callback_deadline_expired", ct);
            await tx.CommitAsync(ct);
            return true;
        }, ct);
    }

    private async Task ApplyOutcomeAsync(
        ICheckoutTransaction tx,
        Payment payment,
        Outcome outcome,
        string sourceId,
        DateTimeOffset now,
        string actor,
        bool isInitialDispatch,
        CancellationToken ct)
    {
        if (!isInitialDispatch)
        {
            tx.AddResolutionSource(new PaymentResolutionSource
            {
                Id = Guid.NewGuid(),
                PaymentId = payment.Id,
                SourceId = sourceId,
                RecordedAt = now
            });
        }

        switch (outcome.Status)
        {
            case BillerOutcome.Confirmed:
                await CompletePaymentAsync(tx, payment, outcome.ExternalReference, now, actor, ct);
                break;

            case BillerOutcome.Refused:
                var refusalReason = string.IsNullOrWhiteSpace(outcome.Reason) ? "Biller refused the payment." : outcome.Reason.Trim();
                await FailAndRefundPaymentAsync(tx, payment, outcome.ExternalReference, refusalReason, now, actor, ct);
                break;

            case BillerOutcome.Accepted:
                payment.BillerReference = outcome.ExternalReference ?? payment.BillerReference;
                payment.CallbackDeadlineAt = now.AddSeconds(_options.AsyncCallbackTimeoutSeconds);
                payment.UpdatedAt = now;
                break;

            case BillerOutcome.Inconclusive:
                if (payment.State == PaymentState.SentToBiller)
                {
                    var reason = string.IsNullOrWhiteSpace(outcome.Reason) ? "Biller response inconclusive." : outcome.Reason.Trim();
                    await TransitionToUnknownAsync(tx, payment, now, reason, ct);
                }
                break;
        }
    }

    private async Task CompletePaymentAsync(
        ICheckoutTransaction tx,
        Payment payment,
        string? externalReference,
        DateTimeOffset now,
        string actor,
        CancellationToken ct)
    {
        payment.State = stateMachine.Transition(payment.State, PaymentState.Completed);
        payment.BillerReference = externalReference ?? payment.BillerReference;
        payment.FailureReason = null;
        payment.CallbackDeadlineAt = null;
        payment.CompletedAt = now;
        payment.UpdatedAt = now;

        await wallet!.CaptureAsync(payment.ToOrder(), ct);

        if (payment.AgentAccountId is Guid agentId && payment.AgentCommission > 0m)
        {
            tx.AddCommission(new AgentCommission
            {
                Id = Guid.NewGuid(),
                PaymentId = payment.Id,
                AgentAccountId = agentId,
                CommissionRate = _options.CommissionRate,
                CommissionAmount = payment.AgentCommission,
                IsCredited = true,
                CreatedAt = now
            });
        }

        tx.AddHistory(CreateHistoryEntry(payment, payment.History.Count + 1, PaymentState.Completed, actor, "biller_confirmed", now));
        await CancelRetryJobIfPresentAsync(tx, payment.Id, RetryJobStatus.Succeeded, ct);
        audit?.Record(new AuditItem(actor, "payment_completed", payment.Reference, externalReference ?? "confirmed", now));
        outbox?.Enqueue(new PaymentEvent(Guid.NewGuid(), payment.ToView()));
    }

    private async Task FailAndRefundPaymentAsync(
        ICheckoutTransaction tx,
        Payment payment,
        string? externalReference,
        string refusalReason,
        DateTimeOffset now,
        string actor,
        CancellationToken ct)
    {
        payment.State = stateMachine.Transition(payment.State, PaymentState.Failed);
        payment.BillerReference = externalReference ?? payment.BillerReference;
        payment.FailureReason = Truncate(refusalReason, 255);
        payment.CallbackDeadlineAt = null;
        payment.UpdatedAt = now;
        tx.AddHistory(CreateHistoryEntry(payment, payment.History.Count + 1, PaymentState.Failed, actor, payment.FailureReason, now));

        await wallet!.ReleaseAsync(payment.ToOrder(), payment.FailureReason, ct);

        payment.State = stateMachine.Transition(payment.State, PaymentState.Refunded);
        payment.UpdatedAt = now;
        tx.AddHistory(CreateHistoryEntry(payment, payment.History.Count + 1, PaymentState.Refunded, "wallet", "hold_released", now));

        await CancelRetryJobIfPresentAsync(tx, payment.Id, RetryJobStatus.Cancelled, ct);
        audit?.Record(new AuditItem(actor, "payment_refunded", payment.Reference, payment.FailureReason, now));

        // Emit one failure-state event with the refusal reason so M4 sends SMS and push notifications.
        var failureNoticeView = new PaymentView(payment.ToOrder(), PaymentState.Failed, now, payment.FailureReason);
        outbox?.Enqueue(new PaymentEvent(Guid.NewGuid(), failureNoticeView));
    }

    private async Task TransitionToUnknownAsync(
        ICheckoutTransaction tx,
        Payment payment,
        DateTimeOffset now,
        string reason,
        CancellationToken ct)
    {
        payment.State = stateMachine.Transition(payment.State, PaymentState.Unknown);
        payment.FailureReason = Truncate(reason, 255);
        payment.CallbackDeadlineAt = null;
        payment.UpdatedAt = now;
        tx.AddHistory(CreateHistoryEntry(payment, payment.History.Count + 1, PaymentState.Unknown, "system", payment.FailureReason, now));

        var firstDelayMinutes = _options.UnknownRetryDelaysMinutes.Length > 0
            ? _options.UnknownRetryDelaysMinutes[0]
            : 1;

        tx.AddRetryJob(new PaymentRetryJob
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            Reference = payment.Reference,
            BillerCode = payment.BillerCode,
            AttemptCount = 0,
            Status = RetryJobStatus.Pending,
            UnknownEnteredAt = now,
            NextAttemptAt = now.AddMinutes(firstDelayMinutes)
        });

        audit?.Record(new AuditItem("system", "payment_unknown", payment.Reference, payment.FailureReason, now));
        outbox?.Enqueue(new PaymentEvent(Guid.NewGuid(), payment.ToView(payment.FailureReason)));
        await Task.CompletedTask;
    }

    private static async Task CancelRetryJobIfPresentAsync(
        ICheckoutTransaction tx,
        Guid paymentId,
        RetryJobStatus terminalStatus,
        CancellationToken ct)
    {
        var job = await tx.FindRetryJobAsync(paymentId, ct);
        if (job is not null && job.Status == RetryJobStatus.Pending)
        {
            job.Status = terminalStatus;
        }
    }

    private async Task ReleaseClaimAsync(Guid accountId, string idempotencyKey, CancellationToken ct)
    {
        await store.ExecuteInTransactionAsync(async tx =>
        {
            await tx.ReleaseInFlightIdempotencyAsync(accountId, idempotencyKey, ct);
            await tx.CommitAsync(ct);
            return true;
        }, ct);
    }

    private static PaymentHistoryEntry CreateHistoryEntry(
        Payment payment,
        int sequenceNo,
        PaymentState state,
        string actor,
        string reason,
        DateTimeOffset occurredAt)
    {
        var entry = new PaymentHistoryEntry
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            SequenceNo = sequenceNo,
            State = state,
            Actor = Truncate(actor, 100),
            Reason = Truncate(reason, 255),
            OccurredAt = occurredAt
        };
        payment.History.Add(entry);
        return entry;
    }

    private static PaymentApiResponse ToApiResponse(Payment payment) =>
        new(
            payment.Reference,
            payment.State,
            payment.BillAmount,
            payment.ServiceFee,
            payment.TotalAmount,
            payment.FailureReason);

    private static int MapOutcomeStatusCode(PaymentState state) => state switch
    {
        PaymentState.Completed => 200,
        PaymentState.SentToBiller or PaymentState.Unknown => 202,
        PaymentState.Refunded or PaymentState.Failed => 422,
        _ => 200
    };

    private static int MapRejectionStatusCode(string reason) => reason switch
    {
        "insufficient_funds" => 402,
        "velocity_limit" => 429,
        "account_blocked" or "daily_limit" => 403,
        _ => 422
    };

    private static string ComputeRequestHash(Guid debitedAccountId, Guid? agentAccountId, Guid inquiryId)
    {
        var canonical = $"{debitedAccountId:D}|{agentAccountId?.ToString("D") ?? "none"}|{inquiryId:D}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static DateTimeOffset CairoBoundaryUtc(DateTime local)
    {
        while (CairoTimeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, CairoTimeZone), TimeSpan.Zero);
    }

    private static TimeZoneInfo ResolveCairoTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
        }
    }
}

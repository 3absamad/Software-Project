using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Modules.Checkout.Payments;

public sealed class PaymentRetryWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<CheckoutPricingOptions> options,
    ILogger<PaymentRetryWorker> logger) : BackgroundService
{
    private readonly CheckoutPricingOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error during payment retry cycle.");
            }

            await Task.Delay(TimeSpan.FromSeconds(15), clock, stoppingToken);
        }
    }

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var processed = 0;
        var now = clock.GetUtcNow();

        await using var scope = scopeFactory.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ICheckoutStore>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<PaymentOrchestrator>();
        var billers = scope.ServiceProvider.GetRequiredService<IBillers>();

        var expiredCallbacks = await store.GetExpiredCallbackPaymentsAsync(now, batchSize: 50, ct);
        foreach (var payment in expiredCallbacks)
        {
            if (await orchestrator.MarkCallbackTimedOutAsync(payment.Reference, ct))
            {
                processed++;
            }
        }

        var dueJobs = await store.GetDueRetryJobsAsync(now, batchSize: 50, ct);
        foreach (var job in dueJobs)
        {
            Outcome outcome;
            try
            {
                outcome = await billers.QueryAsync(job.BillerCode, job.Reference, ct);
            }
            catch (Exception ex) when (ex is TimeoutException or HttpRequestException or IOException
                || (ex is OperationCanceledException && !ct.IsCancellationRequested))
            {
                outcome = new Outcome(BillerOutcome.Inconclusive, null, "Status query failed.");
            }

            if (outcome.Status is BillerOutcome.Confirmed or BillerOutcome.Refused)
            {
                await orchestrator.ResolveAsync(
                    job.Reference,
                    outcome,
                    $"retry:{job.AttemptCount + 1}:{job.Reference}",
                    ct);
                processed++;
                continue;
            }

            await AdvanceOrExhaustJobAsync(store, job.PaymentId, outcome.Reason, ct);
            processed++;
        }

        return processed;
    }

    private async Task AdvanceOrExhaustJobAsync(
        ICheckoutStore store,
        Guid paymentId,
        string? error,
        CancellationToken ct)
    {
        var delays = _options.UnknownRetryDelaysMinutes.Length > 0
            ? _options.UnknownRetryDelaysMinutes
            : [1, 5, 15];

        await store.ExecuteInTransactionAsync(async tx =>
        {
            var job = await tx.FindRetryJobAsync(paymentId, ct);
            if (job is null || job.Status != RetryJobStatus.Pending)
            {
                return false;
            }

            job.AttemptCount++;
            job.LastAttemptAt = clock.GetUtcNow();
            job.LastError = error;

            if (job.AttemptCount >= delays.Length)
            {
                job.Status = RetryJobStatus.Exhausted;
            }
            else
            {
                job.NextAttemptAt = job.UnknownEnteredAt.AddMinutes(delays[job.AttemptCount]);
            }

            await tx.CommitAsync(ct);
            return true;
        }, ct);
    }
}

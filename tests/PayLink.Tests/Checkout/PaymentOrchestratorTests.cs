using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Payments;
using PayLink.Modules.Checkout.Pricing;
using PayLink.Tests.Checkout.Fakes;

namespace PayLink.Tests.Checkout;

public sealed class PaymentOrchestratorTests
{
    private readonly InMemoryPricingStore _pricingStore = new();
    private readonly InMemoryCheckoutStore _checkoutStore = new();
    private readonly FakeWallet _wallet = new();
    private readonly FakeBillers _billers = new();
    private readonly FakeEventOutbox _outbox = new();
    private readonly FakeAudit _audit = new();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.Zero));

    private (InquiryService Inquiries, PaymentOrchestrator Payments, PaymentRetryWorker Retries) CreateStack()
    {
        var options = Options.Create(new CheckoutPricingOptions());
        var resolver = new FeeStrategyResolver([new FixedFeeStrategy(), new PercentageFeeStrategy(), new TieredFeeStrategy()]);
        var pricing = new PricingService(_pricingStore, resolver, _clock, options, _audit);
        var inquiries = new InquiryService(_checkoutStore, pricing, _clock, options, _billers);
        var orchestrator = new PaymentOrchestrator(
            _checkoutStore,
            new PaymentStateMachine(),
            _clock,
            options,
            NullLogger<PaymentOrchestrator>.Instance,
            _wallet,
            _billers,
            _outbox,
            _audit);

        var services = new ServiceCollection();
        services.AddSingleton<ICheckoutStore>(_checkoutStore);
        services.AddSingleton(orchestrator);
        services.AddSingleton<IBillers>(_billers);
        var sp = services.BuildServiceProvider();
        var worker = new PaymentRetryWorker(
            sp.GetRequiredService<IServiceScopeFactory>(),
            _clock,
            options,
            NullLogger<PaymentRetryWorker>.Instance);

        return (inquiries, orchestrator, worker);
    }

    [Fact]
    public async Task HC2_biller_timeout_transitions_to_Unknown_holds_funds_and_queries_only_at_1_5_15_minutes()
    {
        var (inquiries, payments, worker) = CreateStack();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);

        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"),
            CancellationToken.None);

        _billers.OnSend = (_, _) => Task.FromResult(new Outcome(BillerOutcome.Inconclusive, null, "Biller timed out after 10s."));
        var result = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.Equal(202, result.StatusCode);
        Assert.Equal(PaymentState.Unknown, result.Body!.State);
        Assert.Equal((147.50m, 352.50m), _wallet.GetBalances(customerId));
        Assert.Equal(0, _wallet.ReleaseCalls);
        Assert.Single(_outbox.Events, e => e.Payment.State == PaymentState.Unknown);

        // Before +1 min: no query runs.
        _clock.Advance(TimeSpan.FromSeconds(59));
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(0, _billers.QueryCalls);

        // +1 min (1st attempt)
        _clock.Advance(TimeSpan.FromSeconds(1));
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(1, _billers.QueryCalls);

        // +5 min from Unknown entry (4 min after 1st)
        _clock.Advance(TimeSpan.FromMinutes(3));
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(1, _billers.QueryCalls);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(2, _billers.QueryCalls);

        // +15 min from Unknown entry (10 min after 2nd)
        _clock.Advance(TimeSpan.FromMinutes(10));
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(3, _billers.QueryCalls);

        // Exhausted: no 4th attempt and no automatic refund.
        _clock.Advance(TimeSpan.FromHours(1));
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(3, _billers.QueryCalls);

        var job = Assert.Single(_checkoutStore.RetryJobs);
        Assert.Equal(RetryJobStatus.Exhausted, job.Status);
        var current = await payments.FindAsync(result.Body.Reference, CancellationToken.None);
        Assert.Equal(PaymentState.Unknown, current!.State);
        Assert.Equal((147.50m, 352.50m), _wallet.GetBalances(customerId));
        Assert.Equal(0, _wallet.ReleaseCalls);
    }

    [Fact]
    public async Task HC3_biller_refusal_records_Failed_then_Refunded_releases_hold_and_emits_reason_event()
    {
        var (inquiries, payments, _) = CreateStack();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);

        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("AquaCo", "water", "INV-9988"),
            CancellationToken.None);

        _billers.OnSend = (_, _) => Task.FromResult(
            new Outcome(BillerOutcome.Refused, null, "Payment exceeds the outstanding balance."));

        var result = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.Equal(422, result.StatusCode);
        Assert.Equal(PaymentState.Refunded, result.Body!.State);
        Assert.Equal("Payment exceeds the outstanding balance.", result.Body.Reason);
        Assert.Equal((500.00m, 0m), _wallet.GetBalances(customerId));
        Assert.Equal(1, _wallet.ReleaseCalls);
        Assert.Equal(0, _wallet.CaptureCalls);

        var history = await payments.GetPaymentHistoryAsync(result.Body.Reference, CancellationToken.None);
        Assert.Equal(
            [PaymentState.Initiated, PaymentState.FundsHeld, PaymentState.SentToBiller, PaymentState.Failed, PaymentState.Refunded],
            history!.History.Select(h => h.State).ToArray());

        var failureEvent = Assert.Single(_outbox.Events);
        Assert.Equal(PaymentState.Failed, failureEvent.Payment.State);
        Assert.Equal("Payment exceeds the outstanding balance.", failureEvent.Payment.Reason);
    }

    [Fact]
    public async Task Agent_assisted_electricity_payment_credits_commission_and_updates_balances()
    {
        var (inquiries, payments, _) = CreateStack();
        var customerId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);
        _wallet.Seed(agentId, 0m);

        var quote = await inquiries.CreateAsync(
            agentId,
            isAgent: true,
            new CreateInquiryRequest("ElectroCo", "electricity", "1234567890", null, customerId),
            CancellationToken.None);

        var result = await payments.ExecutePaymentAsync(agentId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PaymentState.Completed, result.Body!.State);
        Assert.Equal((147.50m, 0m), _wallet.GetBalances(customerId));
        Assert.Equal((1.00m, 0m), _wallet.GetBalances(agentId));

        var commission = Assert.Single(_checkoutStore.Commissions);
        Assert.Equal(agentId, commission.AgentAccountId);
        Assert.Equal(1.00m, commission.CommissionAmount);
        Assert.True(commission.IsCredited);
    }

    [Fact]
    public async Task Insufficient_funds_transitions_to_Rejected_with_402_and_zero_holds()
    {
        var (inquiries, payments, _) = CreateStack();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 100.00m);

        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"),
            CancellationToken.None);

        var result = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.Equal(402, result.StatusCode);
        Assert.Equal(PaymentState.Rejected, result.Body!.State);
        Assert.Equal("insufficient_funds", result.Body.Reason);
        Assert.Equal(0, _billers.SendCalls);
        Assert.Equal((100.00m, 0m), _wallet.GetBalances(customerId));
    }

    [Fact]
    public async Task Async_accepted_payment_resolves_once_across_callback_retry_and_settlement_races()
    {
        var (inquiries, payments, worker) = CreateStack();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 200.00m);

        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("TopUpNet", "mobile", "01012345678", 50.00m),
            CancellationToken.None);

        _billers.OnSend = (_, _) => Task.FromResult(new Outcome(BillerOutcome.Accepted, "TOPUP-REQ-1", null));
        var initResult = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.Equal(202, initResult.StatusCode);
        Assert.Equal(PaymentState.SentToBiller, initResult.Body!.State);
        Assert.Equal((149.00m, 51.00m), _wallet.GetBalances(customerId));

        // Duplicate callback + competing late settlement all resolve at most once.
        var firstCallback = await payments.ResolveAsync(
            initResult.Body.Reference,
            new Outcome(BillerOutcome.Confirmed, "CB-1", null),
            "TopUpNet:CB-1",
            CancellationToken.None);
        var duplicateSameSource = await payments.ResolveAsync(
            initResult.Body.Reference,
            new Outcome(BillerOutcome.Confirmed, "CB-1", null),
            "TopUpNet:CB-1",
            CancellationToken.None);
        var competingRefusal = await payments.ResolveAsync(
            initResult.Body.Reference,
            new Outcome(BillerOutcome.Refused, null, "Late stale failure"),
            "settlement:TopUpNet:2026-12-17",
            CancellationToken.None);

        Assert.Equal(PaymentState.Completed, firstCallback!.State);
        Assert.Equal(PaymentState.Completed, duplicateSameSource!.State);
        Assert.Equal(PaymentState.Completed, competingRefusal!.State);
        Assert.Equal(1, _wallet.CaptureCalls);
        Assert.Equal(0, _wallet.ReleaseCalls);
        Assert.Single(_outbox.Events, e => e.Payment.State == PaymentState.Completed);

        // Callback deadline check after completion does nothing.
        _clock.Advance(TimeSpan.FromMinutes(10));
        var processed = await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(0, processed);
    }

    [Fact]
    public async Task Missing_async_callback_transitions_to_Unknown_when_deadline_expires_and_lists_by_cairo_day()
    {
        var (inquiries, payments, worker) = CreateStack();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 200.00m);

        // 22:30 UTC is 00:30 Cairo time on the next calendar day (2026-12-18).
        _clock.SetUtcNow(new DateTimeOffset(2026, 12, 17, 22, 30, 0, TimeSpan.Zero));
        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("TopUpNet", "mobile", "01012345678", 50.00m),
            CancellationToken.None);

        _billers.OnSend = (_, _) => Task.FromResult(new Outcome(BillerOutcome.Accepted, "TOPUP-2", null));
        var init = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);

        _clock.Advance(TimeSpan.FromSeconds(121));
        await worker.RunOnceAsync(CancellationToken.None);

        var updated = await payments.FindAsync(init.Body!.Reference, CancellationToken.None);
        Assert.Equal(PaymentState.Unknown, updated!.State);

        var cairoDec18 = await payments.ListAsync("TopUpNet", new DateOnly(2026, 12, 18), CancellationToken.None);
        var cairoDec17 = await payments.ListAsync("TopUpNet", new DateOnly(2026, 12, 17), CancellationToken.None);
        Assert.Single(cairoDec18);
        Assert.Empty(cairoDec17);
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Payments;
using PayLink.Modules.Checkout.Pricing;
using PayLink.Tests.Checkout.Fakes;

namespace PayLink.Tests.Checkout;

public sealed class IdempotencyAndInquiryTests
{
    private readonly InMemoryPricingStore _pricingStore = new();
    private readonly InMemoryCheckoutStore _checkoutStore = new();
    private readonly FakeWallet _wallet = new();
    private readonly FakeBillers _billers = new();
    private readonly FakeEventOutbox _outbox = new();
    private readonly FakeAudit _audit = new();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));

    private (InquiryService Inquiries, PaymentOrchestrator Payments) CreateServices()
    {
        var options = Options.Create(new CheckoutPricingOptions());
        var resolver = new FeeStrategyResolver([new FixedFeeStrategy(), new PercentageFeeStrategy(), new TieredFeeStrategy()]);
        var pricing = new PricingService(_pricingStore, resolver, _clock, options, _audit);
        var inquiries = new InquiryService(_checkoutStore, pricing, _clock, options, _billers);
        var payments = new PaymentOrchestrator(
            _checkoutStore,
            new PaymentStateMachine(),
            _clock,
            options,
            NullLogger<PaymentOrchestrator>.Instance,
            _wallet,
            _billers,
            _outbox,
            _audit);
        return (inquiries, payments);
    }

    [Fact]
    public async Task Customer_cannot_inquire_for_another_account_and_zero_bill_cannot_be_paid()
    {
        var (inquiries, payments) = CreateServices();
        var customerId = Guid.NewGuid();
        var otherId = Guid.NewGuid();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            inquiries.CreateAsync(
                customerId,
                isAgent: false,
                new CreateInquiryRequest("ElectroCo", "electricity", "1234567890", null, otherId),
                CancellationToken.None));

        _billers.OnInquire = (_, _) => Task.FromResult(new Bill(0m, 5m, 10000m));
        var zeroQuote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"),
            CancellationToken.None);

        Assert.Equal(0m, zeroQuote.Amount);
        Assert.Equal(0m, zeroQuote.Total);

        var payResult = await payments.ExecutePaymentAsync(customerId, zeroQuote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);
        Assert.Equal(422, payResult.StatusCode);
        Assert.Equal(0, _wallet.HoldAttempts);
    }

    [Fact]
    public async Task HC1_sequential_replay_with_same_key_returns_cached_response_with_single_charge_and_dispatch()
    {
        var (inquiries, payments) = CreateServices();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);

        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"),
            CancellationToken.None);

        var key = Guid.NewGuid().ToString();
        var first = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, key, CancellationToken.None);

        // Replay 47 hours later (within 48-hour retention window).
        _clock.Advance(TimeSpan.FromHours(47));
        var second = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, key, CancellationToken.None);

        Assert.Equal(200, first.StatusCode);
        Assert.Equal(200, second.StatusCode);
        Assert.Equal(first.Body, second.Body);
        Assert.Equal(1, _wallet.HoldAttempts);
        Assert.Equal(1, _wallet.CaptureCalls);
        Assert.Equal(1, _billers.SendCalls);
        Assert.Equal((147.50m, 0m), _wallet.GetBalances(customerId));
    }

    [Fact]
    public async Task HC1_concurrent_requests_with_same_key_execute_at_most_once_and_return_409_while_in_flight()
    {
        var (inquiries, payments) = CreateServices();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);

        var quote = await inquiries.CreateAsync(
            customerId,
            isAgent: false,
            new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"),
            CancellationToken.None);

        var billerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseBiller = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _billers.OnSend = async (order, _) =>
        {
            billerEntered.SetResult();
            await releaseBiller.Task;
            return new Outcome(BillerOutcome.Confirmed, $"EXT-{order.Reference}", null);
        };

        var key = Guid.NewGuid().ToString();
        var firstTask = Task.Run(() => payments.ExecutePaymentAsync(customerId, quote.InquiryId, key, CancellationToken.None));
        await billerEntered.Task;

        var inFlightCopy = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, key, CancellationToken.None);
        Assert.Equal(409, inFlightCopy.StatusCode);

        releaseBiller.SetResult();
        var firstResult = await firstTask;
        Assert.Equal(200, firstResult.StatusCode);
        Assert.Equal(PaymentState.Completed, firstResult.Body!.State);
        Assert.Equal(1, _billers.SendCalls);
        Assert.Equal(1, _wallet.HoldAttempts);
        Assert.Equal(1, _wallet.CaptureCalls);
    }

    [Fact]
    public async Task Same_key_with_different_inquiry_returns_422_and_consumed_inquiry_with_new_key_returns_422()
    {
        var (inquiries, payments) = CreateServices();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 1000.00m);

        var quote1 = await inquiries.CreateAsync(customerId, false, new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"), CancellationToken.None);
        var quote2 = await inquiries.CreateAsync(customerId, false, new CreateInquiryRequest("ElectroCo", "electricity", "0987654321"), CancellationToken.None);

        var key1 = Guid.NewGuid().ToString();
        var first = await payments.ExecutePaymentAsync(customerId, quote1.InquiryId, key1, CancellationToken.None);
        Assert.Equal(200, first.StatusCode);

        var mismatch = await payments.ExecutePaymentAsync(customerId, quote2.InquiryId, key1, CancellationToken.None);
        Assert.Equal(422, mismatch.StatusCode);
        Assert.Equal("idempotency_key_mismatch", mismatch.ErrorCode);

        var reusedInquiry = await payments.ExecutePaymentAsync(customerId, quote1.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);
        Assert.Equal(422, reusedInquiry.StatusCode);
        Assert.Equal("inquiry_already_consumed", reusedInquiry.ErrorCode);
    }

    [Fact]
    public async Task Expired_inquiry_is_rejected_without_touching_wallet_or_biller()
    {
        var (inquiries, payments) = CreateServices();
        var customerId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);

        var quote = await inquiries.CreateAsync(customerId, false, new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"), CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(16));

        var result = await payments.ExecutePaymentAsync(customerId, quote.InquiryId, Guid.NewGuid().ToString(), CancellationToken.None);
        Assert.Equal(422, result.StatusCode);
        Assert.Equal("inquiry_expired", result.ErrorCode);
        Assert.Equal(0, _wallet.HoldAttempts);
        Assert.Equal(0, _billers.SendCalls);
    }
}

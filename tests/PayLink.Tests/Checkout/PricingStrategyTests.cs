using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Pricing;
using PayLink.Tests.Checkout.Fakes;

namespace PayLink.Tests.Checkout;

public sealed class PricingStrategyTests
{
    private readonly InMemoryPricingStore _store = new();
    private readonly FakeAudit _audit = new();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));

    private PricingService CreateService()
    {
        var resolver = new FeeStrategyResolver(
        [
            new FixedFeeStrategy(),
            new PercentageFeeStrategy(),
            new TieredFeeStrategy()
        ]);
        return new PricingService(_store, resolver, _clock, Options.Create(new CheckoutPricingOptions()), _audit);
    }

    [Theory]
    [InlineData("ElectroCo", "electricity", 5.00, 2.50)]
    [InlineData("ElectroCo", "electricity", 350.00, 2.50)]
    [InlineData("AquaCo", "water", 500.00, 2.50)]
    [InlineData("TopUpNet", "mobile", 50.00, 1.00)]
    [InlineData("TopUpNet", "mobile", 66.67, 1.00)]
    [InlineData("TopUpNet", "mobile", 100.00, 1.50)]
    [InlineData("TopUpNet", "mobile", 100.33, 1.50)]
    [InlineData("TopUpNet", "mobile", 101.00, 1.52)]
    [InlineData("NetCo", "internet", 200.00, 2.00)]
    [InlineData("NetCo", "internet", 200.01, 4.00)]
    public async Task Quote_computes_exact_fee_strategies_and_boundaries(
        string billerCode,
        string serviceCode,
        decimal amount,
        decimal expectedFee)
    {
        var service = CreateService();

        var quote = await service.QuoteAsync(new Inquiry(billerCode, serviceCode, "01000000000", amount), amount, agentId: null, CancellationToken.None);

        Assert.Equal(amount, quote.Amount);
        Assert.Equal(expectedFee, quote.Fee);
        Assert.Equal(amount + expectedFee, quote.Total);
        Assert.Equal(0m, quote.Commission);
    }

    [Fact]
    public async Task Agent_earns_forty_percent_of_actual_fee_with_half_even_rounding()
    {
        var service = CreateService();
        var agentId = Guid.NewGuid();

        var quote = await service.QuoteAsync(
            new Inquiry("ElectroCo", "electricity", "1234567890", null),
            350.00m,
            agentId,
            CancellationToken.None);

        Assert.Equal(2.50m, quote.Fee);
        Assert.Equal(1.00m, quote.Commission);
        Assert.Equal(352.50m, quote.Total);
    }

    [Fact]
    public async Task Promotion_overrides_fee_and_commission_to_zero_only_inside_configured_window()
    {
        var service = CreateService();
        var adminId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        var start = new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.Zero);

        await service.UpdatePromotionAsync(
            "ElectroCo",
            new UpdatePromotionRequest(start, end, 0.00m, true, "Winter campaign"),
            adminId,
            CancellationToken.None);

        var inquiry = new Inquiry("ElectroCo", "electricity", "1234567890", null);

        _clock.SetUtcNow(start.AddTicks(-1));
        var before = await service.QuoteAsync(inquiry, 350.00m, agentId, CancellationToken.None);
        Assert.Equal(2.50m, before.Fee);
        Assert.Equal(1.00m, before.Commission);

        _clock.SetUtcNow(start);
        var atStart = await service.QuoteAsync(inquiry, 350.00m, agentId, CancellationToken.None);
        Assert.Equal(0.00m, atStart.Fee);
        Assert.Equal(0.00m, atStart.Commission);

        _clock.SetUtcNow(end);
        var atEnd = await service.QuoteAsync(inquiry, 350.00m, agentId, CancellationToken.None);
        Assert.Equal(0.00m, atEnd.Fee);
        Assert.Equal(0.00m, atEnd.Commission);

        _clock.SetUtcNow(end.AddTicks(1));
        var after = await service.QuoteAsync(inquiry, 350.00m, agentId, CancellationToken.None);
        Assert.Equal(2.50m, after.Fee);
        Assert.Equal(1.00m, after.Commission);
    }

    [Fact]
    public async Task Admin_fee_update_applies_immediately_and_writes_audit_log()
    {
        var service = CreateService();
        var adminId = Guid.NewGuid();

        await service.UpdateFeeRuleAsync(
            "electricity",
            new UpdateFeeRuleRequest(FeeRuleType.Fixed, 3.00m, 0m, 0m, 0m, 0m, 0m, "Annual tariff change"),
            adminId,
            CancellationToken.None);

        var quote = await service.QuoteAsync(
            new Inquiry("ElectroCo", "electricity", "1234567890", null),
            350.00m,
            agentId: null,
            CancellationToken.None);

        Assert.Equal(3.00m, quote.Fee);
        var auditItem = Assert.Single(_audit.Items);
        Assert.Equal(adminId.ToString(), auditItem.Actor);
        Assert.Equal("fee_rule_update", auditItem.Action);
        Assert.Equal("electricity", auditItem.Reference);
    }

    [Fact]
    public async Task Invalid_fee_rule_or_promotion_dates_are_rejected()
    {
        var service = CreateService();
        var adminId = Guid.NewGuid();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.UpdateFeeRuleAsync(
                "electricity",
                new UpdateFeeRuleRequest(FeeRuleType.Fixed, -1.00m, 0m, 0m, 0m, 0m, 0m, "Invalid"),
                adminId,
                CancellationToken.None));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdatePromotionAsync(
                "ElectroCo",
                new UpdatePromotionRequest(_clock.GetUtcNow(), _clock.GetUtcNow().AddHours(-1), 0m, true, "Bad dates"),
                adminId,
                CancellationToken.None));
    }
}

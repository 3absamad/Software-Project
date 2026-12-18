using Microsoft.Extensions.Options;
using PayLink.Contracts;

namespace PayLink.Modules.Checkout.Pricing;

public sealed record UpdateFeeRuleRequest(
    FeeRuleType FeeType,
    decimal FixedAmount,
    decimal PercentageRate,
    decimal MinFee,
    decimal TieredThreshold,
    decimal TieredLowFee,
    decimal TieredHighFee,
    string? Reason);

public sealed record UpdatePromotionRequest(
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    decimal PromotionalFee,
    bool IsActive,
    string? Reason);

public sealed class PricingService(
    IPricingStore store,
    FeeStrategyResolver strategyResolver,
    TimeProvider clock,
    IOptions<CheckoutPricingOptions> options,
    IAudit? audit = null) : IPricing
{
    private readonly CheckoutPricingOptions _options = options.Value;

    public async Task<Quote> QuoteAsync(Inquiry request, decimal amount, Guid? agentId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (amount <= 0m || !MoneyRounding.HasAtMostTwoDecimalPlaces(amount))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be positive with at most two decimal places.");
        }

        var serviceCode = NormalizeServiceCode(request.ServiceCode);
        var billerCode = request.BillerCode.Trim();
        var rule = await store.FindFeeRuleAsync(serviceCode, ct)
            ?? throw new InvalidOperationException($"No fee rule is configured for service '{serviceCode}'.");

        var now = clock.GetUtcNow();
        var activePromo = await store.FindActivePromotionAsync(billerCode, now, ct);

        var fee = activePromo is not null && activePromo.IsApplicableAt(now)
            ? MoneyRounding.Round(activePromo.PromotionalFee)
            : strategyResolver.Resolve(rule.FeeType).CalculateFee(amount, rule);

        var commission = agentId.HasValue && fee > 0m
            ? MoneyRounding.Round(fee * _options.CommissionRate)
            : 0m;

        return new Quote(MoneyRounding.Round(amount), fee, commission);
    }

    public Task<FeeRule> UpdateFeeRuleAsync(
        string serviceCode,
        UpdateFeeRuleRequest request,
        Guid actorId,
        CancellationToken ct)
    {
        if (audit is null)
        {
            throw new InvalidOperationException("Audit service is unavailable.");
        }

        var normalized = NormalizeServiceCode(serviceCode);
        ValidateFeeRuleRequest(request);
        return store.UpsertFeeRuleAsync(normalized, request, clock.GetUtcNow(), audit, actorId, ct);
    }

    public Task<Promotion> UpdatePromotionAsync(
        string billerCode,
        UpdatePromotionRequest request,
        Guid actorId,
        CancellationToken ct)
    {
        if (audit is null)
        {
            throw new InvalidOperationException("Audit service is unavailable.");
        }

        if (string.IsNullOrWhiteSpace(billerCode))
        {
            throw new ArgumentException("Biller code is required.", nameof(billerCode));
        }

        if (request.EndDate < request.StartDate)
        {
            throw new ArgumentException("Promotion end date must not precede start date.", nameof(request));
        }

        if (request.PromotionalFee < 0m || !MoneyRounding.HasAtMostTwoDecimalPlaces(request.PromotionalFee))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Promotional fee must be non-negative with at most two decimals.");
        }

        return store.UpsertPromotionAsync(billerCode.Trim(), request, clock.GetUtcNow(), audit, actorId, ct);
    }

    private static string NormalizeServiceCode(string serviceCode)
    {
        if (string.IsNullOrWhiteSpace(serviceCode))
        {
            throw new ArgumentException("Service code is required.", nameof(serviceCode));
        }

        return serviceCode.Trim().ToLowerInvariant();
    }

    private static void ValidateFeeRuleRequest(UpdateFeeRuleRequest request)
    {
        if (!Enum.IsDefined(request.FeeType))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Unsupported fee type.");
        }

        decimal[] moneyValues =
        [
            request.FixedAmount,
            request.MinFee,
            request.TieredThreshold,
            request.TieredLowFee,
            request.TieredHighFee
        ];

        if (moneyValues.Any(v => v < 0m || !MoneyRounding.HasAtMostTwoDecimalPlaces(v)))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Fee amounts must be non-negative with at most two decimal places.");
        }

        if (request.PercentageRate < 0m || request.PercentageRate > 1m || decimal.Round(request.PercentageRate, 4) != request.PercentageRate)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Percentage rate must be between 0 and 1 with at most 4 decimal places.");
        }
    }
}

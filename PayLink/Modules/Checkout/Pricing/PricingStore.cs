using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;

namespace PayLink.Modules.Checkout.Pricing;

public interface IPricingStore
{
    Task<FeeRule?> FindFeeRuleAsync(string serviceCode, CancellationToken ct);
    Task<Promotion?> FindActivePromotionAsync(string billerCode, DateTimeOffset instant, CancellationToken ct);
    Task<FeeRule> UpsertFeeRuleAsync(
        string serviceCode,
        UpdateFeeRuleRequest request,
        DateTimeOffset now,
        IAudit audit,
        Guid actorId,
        CancellationToken ct);
    Task<Promotion> UpsertPromotionAsync(
        string billerCode,
        UpdatePromotionRequest request,
        DateTimeOffset now,
        IAudit audit,
        Guid actorId,
        CancellationToken ct);
}

public sealed class EfPricingStore(PayLinkDbContext db) : IPricingStore
{
    public Task<FeeRule?> FindFeeRuleAsync(string serviceCode, CancellationToken ct) =>
        db.Set<FeeRule>().AsNoTracking().SingleOrDefaultAsync(r => r.ServiceCode == serviceCode, ct);

    public Task<Promotion?> FindActivePromotionAsync(string billerCode, DateTimeOffset instant, CancellationToken ct) =>
        db.Set<Promotion>()
            .AsNoTracking()
            .Where(p => p.BillerCode == billerCode && p.IsActive && p.StartDate <= instant && p.EndDate >= instant)
            .OrderByDescending(p => p.UpdatedAt)
            .FirstOrDefaultAsync(ct);

    public async Task<FeeRule> UpsertFeeRuleAsync(
        string serviceCode,
        UpdateFeeRuleRequest request,
        DateTimeOffset now,
        IAudit audit,
        Guid actorId,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rule = await db.Set<FeeRule>().SingleOrDefaultAsync(r => r.ServiceCode == serviceCode, ct);
        var previous = rule is null
            ? "none"
            : $"{rule.FeeType}:{rule.FixedAmount:0.00}/{rule.PercentageRate:0.0000}/{rule.MinFee:0.00}/{rule.TieredThreshold:0.00}/{rule.TieredLowFee:0.00}/{rule.TieredHighFee:0.00}";

        if (rule is null)
        {
            rule = new FeeRule { Id = Guid.NewGuid(), ServiceCode = serviceCode };
            db.Set<FeeRule>().Add(rule);
        }

        rule.FeeType = request.FeeType;
        rule.FixedAmount = MoneyRounding.Round(request.FixedAmount);
        rule.PercentageRate = decimal.Round(request.PercentageRate, 4, MidpointRounding.ToEven);
        rule.MinFee = MoneyRounding.Round(request.MinFee);
        rule.TieredThreshold = MoneyRounding.Round(request.TieredThreshold);
        rule.TieredLowFee = MoneyRounding.Round(request.TieredLowFee);
        rule.TieredHighFee = MoneyRounding.Round(request.TieredHighFee);
        rule.UpdatedAt = now;

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? $"fee_rule_updated ({previous})"
            : $"{request.Reason.Trim()} ({previous})";

        audit.Record(new AuditItem(actorId.ToString(), "fee_rule_update", serviceCode, reason, now));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return rule;
    }

    public async Task<Promotion> UpsertPromotionAsync(
        string billerCode,
        UpdatePromotionRequest request,
        DateTimeOffset now,
        IAudit audit,
        Guid actorId,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var promo = await db.Set<Promotion>().SingleOrDefaultAsync(p => p.BillerCode == billerCode, ct);
        if (promo is null)
        {
            promo = new Promotion { Id = Guid.NewGuid(), BillerCode = billerCode };
            db.Set<Promotion>().Add(promo);
        }

        promo.StartDate = request.StartDate;
        promo.EndDate = request.EndDate;
        promo.PromotionalFee = MoneyRounding.Round(request.PromotionalFee);
        promo.IsActive = request.IsActive;
        promo.UpdatedAt = now;

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? $"promotion_updated (active={promo.IsActive}, fee={promo.PromotionalFee:0.00})"
            : request.Reason.Trim();

        audit.Record(new AuditItem(actorId.ToString(), "promotion_update", billerCode, reason, now));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return promo;
    }
}

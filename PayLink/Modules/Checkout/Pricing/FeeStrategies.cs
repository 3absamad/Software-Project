namespace PayLink.Modules.Checkout.Pricing;

public interface IFeeCalculationStrategy
{
    FeeRuleType RuleType { get; }
    decimal CalculateFee(decimal principal, FeeRule rule);
}

public sealed class FixedFeeStrategy : IFeeCalculationStrategy
{
    public FeeRuleType RuleType => FeeRuleType.Fixed;

    public decimal CalculateFee(decimal principal, FeeRule rule) =>
        MoneyRounding.Round(rule.FixedAmount);
}

public sealed class PercentageFeeStrategy : IFeeCalculationStrategy
{
    public FeeRuleType RuleType => FeeRuleType.Percentage;

    public decimal CalculateFee(decimal principal, FeeRule rule)
    {
        var computed = MoneyRounding.Round(principal * rule.PercentageRate);
        return Math.Max(MoneyRounding.Round(rule.MinFee), computed);
    }
}

public sealed class TieredFeeStrategy : IFeeCalculationStrategy
{
    public FeeRuleType RuleType => FeeRuleType.Tiered;

    public decimal CalculateFee(decimal principal, FeeRule rule) =>
        principal <= rule.TieredThreshold
            ? MoneyRounding.Round(rule.TieredLowFee)
            : MoneyRounding.Round(rule.TieredHighFee);
}

public sealed class FeeStrategyResolver(IEnumerable<IFeeCalculationStrategy> strategies)
{
    private readonly Dictionary<FeeRuleType, IFeeCalculationStrategy> _strategies =
        strategies.ToDictionary(strategy => strategy.RuleType);

    public IFeeCalculationStrategy Resolve(FeeRuleType ruleType)
    {
        if (!_strategies.TryGetValue(ruleType, out var strategy))
        {
            throw new InvalidOperationException($"No fee calculation strategy is registered for '{ruleType}'.");
        }

        return strategy;
    }
}

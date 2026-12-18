namespace PayLink.Modules.Checkout.Pricing;

public enum FeeRuleType
{
    Fixed,
    Percentage,
    Tiered
}

public static class MoneyRounding
{
    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.ToEven);

    public static bool HasAtMostTwoDecimalPlaces(decimal value) => decimal.Round(value, 2) == value;
}

public sealed class CheckoutPricingOptions
{
    public const string SectionName = "PayLink:Checkout";

    public decimal CommissionRate { get; set; } = 0.40m;
    public int InquiryTtlMinutes { get; set; } = 15;
    public int IdempotencyTtlHours { get; set; } = 48;
    public int AsyncCallbackTimeoutSeconds { get; set; } = 120;
    public int[] UnknownRetryDelaysMinutes { get; set; } = [1, 5, 15];
}

public sealed class FeeRule
{
    public Guid Id { get; set; }
    public string ServiceCode { get; set; } = string.Empty;
    public FeeRuleType FeeType { get; set; }
    public decimal FixedAmount { get; set; }
    public decimal PercentageRate { get; set; }
    public decimal MinFee { get; set; }
    public decimal TieredThreshold { get; set; }
    public decimal TieredLowFee { get; set; }
    public decimal TieredHighFee { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class Promotion
{
    public Guid Id { get; set; }
    public string BillerCode { get; set; } = string.Empty;
    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset EndDate { get; set; }
    public decimal PromotionalFee { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsApplicableAt(DateTimeOffset instant) =>
        IsActive && instant >= StartDate && instant <= EndDate;
}

public sealed class AgentCommission
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public Guid AgentAccountId { get; set; }
    public decimal CommissionRate { get; set; }
    public decimal CommissionAmount { get; set; }
    public bool IsCredited { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

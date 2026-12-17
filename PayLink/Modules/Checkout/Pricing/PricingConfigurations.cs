using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Checkout.Pricing;

public sealed class FeeRuleConfiguration : IEntityTypeConfiguration<FeeRule>
{
    private static readonly DateTimeOffset SeededAt = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<FeeRule> builder)
    {
        builder.ToTable("fee_rules");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ServiceCode).IsUnique();
        builder.Property(x => x.ServiceCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.FeeType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.FixedAmount).HasPrecision(18, 2);
        builder.Property(x => x.PercentageRate).HasPrecision(5, 4);
        builder.Property(x => x.MinFee).HasPrecision(18, 2);
        builder.Property(x => x.TieredThreshold).HasPrecision(18, 2);
        builder.Property(x => x.TieredLowFee).HasPrecision(18, 2);
        builder.Property(x => x.TieredHighFee).HasPrecision(18, 2);
        builder.Property(x => x.UpdatedAt).HasColumnType("datetimeoffset");

        builder.HasData(
            new FeeRule
            {
                Id = Guid.Parse("40100000-0000-0000-0000-000000000001"),
                ServiceCode = "electricity",
                FeeType = FeeRuleType.Fixed,
                FixedAmount = 2.50m,
                UpdatedAt = SeededAt
            },
            new FeeRule
            {
                Id = Guid.Parse("40100000-0000-0000-0000-000000000002"),
                ServiceCode = "water",
                FeeType = FeeRuleType.Fixed,
                FixedAmount = 2.50m,
                UpdatedAt = SeededAt
            },
            new FeeRule
            {
                Id = Guid.Parse("40100000-0000-0000-0000-000000000003"),
                ServiceCode = "mobile",
                FeeType = FeeRuleType.Percentage,
                PercentageRate = 0.0150m,
                MinFee = 1.00m,
                UpdatedAt = SeededAt
            },
            new FeeRule
            {
                Id = Guid.Parse("40100000-0000-0000-0000-000000000004"),
                ServiceCode = "internet",
                FeeType = FeeRuleType.Tiered,
                TieredThreshold = 200.00m,
                TieredLowFee = 2.00m,
                TieredHighFee = 4.00m,
                UpdatedAt = SeededAt
            });
    }
}

public sealed class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("promotions");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.BillerCode).IsUnique();
        builder.Property(x => x.BillerCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.StartDate).HasColumnType("datetimeoffset");
        builder.Property(x => x.EndDate).HasColumnType("datetimeoffset");
        builder.Property(x => x.PromotionalFee).HasPrecision(18, 2);
        builder.Property(x => x.UpdatedAt).HasColumnType("datetimeoffset");
    }
}

public sealed class AgentCommissionConfiguration : IEntityTypeConfiguration<AgentCommission>
{
    public void Configure(EntityTypeBuilder<AgentCommission> builder)
    {
        builder.ToTable("agent_commissions");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.PaymentId).IsUnique();
        builder.HasIndex(x => x.AgentAccountId);
        builder.Property(x => x.CommissionRate).HasPrecision(5, 4);
        builder.Property(x => x.CommissionAmount).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAt).HasColumnType("datetimeoffset");
    }
}

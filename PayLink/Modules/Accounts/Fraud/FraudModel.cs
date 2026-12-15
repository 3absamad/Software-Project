using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Accounts.Fraud;

public sealed class FraudLimits
{
    public int Id { get; set; } = 1;
    public decimal Minimum { get; set; } = 5m;
    public decimal Maximum { get; set; } = 10000m;
    public decimal BasicDaily { get; set; } = 5000m;
    public decimal VerifiedDaily { get; set; } = 30000m;
    public int MaxAttempts { get; set; } = 5;
    public int WindowSeconds { get; set; } = 60;
    public int BlockMinutes { get; set; } = 10;
}

public sealed class FraudAttempt
{
    public Guid PaymentId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset At { get; set; }
    public string? RejectionReason { get; set; }
}

public sealed class FraudLimitsMap : IEntityTypeConfiguration<FraudLimits>
{
    public void Configure(EntityTypeBuilder<FraudLimits> b)
    {
        b.ToTable("fraud_limits");
        b.HasKey(x => x.Id);
        b.Property(x => x.Minimum).HasPrecision(18, 2);
        b.Property(x => x.Maximum).HasPrecision(18, 2);
        b.Property(x => x.BasicDaily).HasPrecision(18, 2);
        b.Property(x => x.VerifiedDaily).HasPrecision(18, 2);
        b.HasData(new FraudLimits());
    }
}

public sealed class FraudAttemptMap : IEntityTypeConfiguration<FraudAttempt>
{
    public void Configure(EntityTypeBuilder<FraudAttempt> b)
    {
        b.ToTable("fraud_attempts");
        b.HasKey(x => x.PaymentId);
        b.HasIndex(x => new { x.AccountId, x.At });
        b.Property(x => x.RejectionReason).HasMaxLength(64);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId);
    }
}

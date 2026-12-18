using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Checkout.Payments;

public sealed class BillInquiryConfiguration : IEntityTypeConfiguration<BillInquiry>
{
    public void Configure(EntityTypeBuilder<BillInquiry> builder)
    {
        builder.ToTable("bill_inquiries");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ConsumedByPaymentId).IsUnique().HasFilter("[ConsumedByPaymentId] IS NOT NULL");
        builder.Property(x => x.BillerCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ServiceCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Subscriber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Fee).HasPrecision(18, 2);
        builder.Property(x => x.Commission).HasPrecision(18, 2);
        builder.Property(x => x.CreatedAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.ExpiresAt).HasColumnType("datetimeoffset");
        builder.Ignore(x => x.Total);
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.InquiryId).IsUnique();
        builder.HasIndex(x => x.Reference).IsUnique();
        builder.HasIndex(x => new { x.BillerCode, x.CreatedAt });
        builder.HasIndex(x => new { x.State, x.CallbackDeadlineAt });
        builder.Property(x => x.Reference).HasMaxLength(64).IsRequired();
        builder.Property(x => x.BillerCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ServiceCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Subscriber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.BillAmount).HasPrecision(18, 2);
        builder.Property(x => x.ServiceFee).HasPrecision(18, 2);
        builder.Property(x => x.AgentCommission).HasPrecision(18, 2);
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.State).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Version).IsRowVersion();
        builder.Property(x => x.BillerReference).HasMaxLength(100);
        builder.Property(x => x.FailureReason).HasMaxLength(255);
        builder.Property(x => x.CreatedAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.DispatchedAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.CallbackDeadlineAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.CompletedAt).HasColumnType("datetimeoffset");
        builder.HasMany(x => x.History).WithOne().HasForeignKey(h => h.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PaymentHistoryEntryConfiguration : IEntityTypeConfiguration<PaymentHistoryEntry>
{
    public void Configure(EntityTypeBuilder<PaymentHistoryEntry> builder)
    {
        builder.ToTable("payment_history");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.PaymentId, x.SequenceNo }).IsUnique();
        builder.Property(x => x.State).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Actor).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(255).IsRequired();
        builder.Property(x => x.OccurredAt).HasColumnType("datetimeoffset");
    }
}

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_records");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.AccountId, x.IdempotencyKey }).IsUnique();
        builder.HasIndex(x => x.PaymentId).IsUnique().HasFilter("[PaymentId] IS NOT NULL");
        builder.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ResponseBody).HasMaxLength(8000);
        builder.Property(x => x.CreatedAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.ExpiresAt).HasColumnType("datetimeoffset");
    }
}

public sealed class PaymentResolutionSourceConfiguration : IEntityTypeConfiguration<PaymentResolutionSource>
{
    public void Configure(EntityTypeBuilder<PaymentResolutionSource> builder)
    {
        builder.ToTable("payment_resolution_sources");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.PaymentId, x.SourceId }).IsUnique();
        builder.Property(x => x.SourceId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RecordedAt).HasColumnType("datetimeoffset");
    }
}

public sealed class PaymentRetryJobConfiguration : IEntityTypeConfiguration<PaymentRetryJob>
{
    public void Configure(EntityTypeBuilder<PaymentRetryJob> builder)
    {
        builder.ToTable("payment_retry_jobs");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.PaymentId).IsUnique();
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.Property(x => x.Reference).HasMaxLength(64).IsRequired();
        builder.Property(x => x.BillerCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.UnknownEnteredAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.NextAttemptAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.LastAttemptAt).HasColumnType("datetimeoffset");
        builder.Property(x => x.LastError).HasMaxLength(255);
    }
}

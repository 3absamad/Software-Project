using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Accounts.Wallet;

public sealed class TopUpRecord
{
    public Guid Id { get; set; }
    public Guid ActorId { get; set; }
    public Guid AccountId { get; set; }
    public Guid LedgerId { get; set; }
    public decimal Amount { get; set; }
    public TopUpSource Source { get; set; }
    public DateTimeOffset At { get; set; }
}

public sealed class TopUpRecordMap : IEntityTypeConfiguration<TopUpRecord>
{
    public void Configure(EntityTypeBuilder<TopUpRecord> b)
    {
        b.ToTable("wallet_top_ups");
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Source).HasConversion<string>().HasMaxLength(16);
        b.HasOne<LedgerTransaction>().WithMany().HasForeignKey(x => x.LedgerId);
        b.HasIndex(x => x.LedgerId).IsUnique();
    }
}

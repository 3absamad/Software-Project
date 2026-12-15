using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Accounts.Wallet;
public sealed class WalletAccount { public Guid Id { get; set; } }
public sealed class LedgerTransaction { public Guid Id { get; set; } public Guid? PaymentId { get; set; } public decimal? Principal { get; set; } public string Operation { get; set; } = ""; public DateTimeOffset At { get; set; } }
public sealed class LedgerEntry { public Guid Id { get; set; } public Guid TransactionId { get; set; } public Guid? AccountId { get; set; } public string Bucket { get; set; } = ""; public decimal Amount { get; set; } }
public sealed class WalletAccountMap : IEntityTypeConfiguration<WalletAccount> { public void Configure(EntityTypeBuilder<WalletAccount> b) { b.ToTable("wallets"); b.HasKey(x => x.Id); b.HasOne<Account>().WithOne().HasForeignKey<WalletAccount>(x => x.Id).OnDelete(DeleteBehavior.Restrict); } }
public sealed class LedgerTransactionMap : IEntityTypeConfiguration<LedgerTransaction> { public void Configure(EntityTypeBuilder<LedgerTransaction> b) { b.ToTable("ledger_transactions"); b.HasKey(x => x.Id); b.Property(x => x.Principal).HasPrecision(18, 2); b.Property(x => x.Operation).HasMaxLength(32); b.HasIndex(x => new { x.PaymentId, x.Operation }).IsUnique().HasFilter("[PaymentId] IS NOT NULL"); } }
public sealed class LedgerEntryMap : IEntityTypeConfiguration<LedgerEntry> { public void Configure(EntityTypeBuilder<LedgerEntry> b) { b.ToTable("ledger_entries"); b.HasKey(x => x.Id); b.Property(x => x.Amount).HasPrecision(18, 2); b.Property(x => x.Bucket).HasMaxLength(32); b.HasOne<LedgerTransaction>().WithMany().HasForeignKey(x => x.TransactionId); b.HasOne<WalletAccount>().WithMany().HasForeignKey(x => x.AccountId); b.HasIndex(x => new { x.AccountId, x.Bucket }); } }

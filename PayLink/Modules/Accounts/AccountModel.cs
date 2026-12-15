
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PayLink.Modules.Accounts;

public enum AccountRole
{
    Customer,
    Agent,
    Admin,
    Support
}

public sealed class Account
{
    public Guid Id { get; set; }
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public AccountRole Role { get; set; }
    public bool IsBlocked { get; set; }
    public DateTimeOffset? BlockedUntil { get; set; }
    public DateTimeOffset? VelocityResetAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CustomerProfile
{
    public Guid AccountId { get; set; }
    public bool IsVerified { get; set; }
}

public sealed class AgentProfile
{
    public Guid AccountId { get; set; }
    public bool IsAuthorized { get; set; }
}

public sealed class AccountMap : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("accounts");
        b.HasKey(x => x.Id);

        b.Property(x => x.Phone)
            .HasMaxLength(32)
            .IsRequired();

        b.HasIndex(x => x.Phone).IsUnique();

        b.Property(x => x.PasswordHash)
            .HasMaxLength(512)
            .IsRequired();

        b.Property(x => x.Role)
            .HasConversion<string>()
            .HasMaxLength(16);
    }
}

public sealed class CustomerProfileMap
    : IEntityTypeConfiguration<CustomerProfile>
{
    public void Configure(EntityTypeBuilder<CustomerProfile> b)
    {
        b.ToTable("customer_profiles");
        b.HasKey(x => x.AccountId);

        b.HasOne<Account>()
            .WithOne()
            .HasForeignKey<CustomerProfile>(x => x.AccountId);
    }
}

public sealed class AgentProfileMap
    : IEntityTypeConfiguration<AgentProfile>
{
    public void Configure(EntityTypeBuilder<AgentProfile> b)
    {
        b.ToTable("agent_profiles");
        b.HasKey(x => x.AccountId);

        b.HasOne<Account>()
            .WithOne()
            .HasForeignKey<AgentProfile>(x => x.AccountId);
    }
}

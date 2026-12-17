using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Modules.Accounts.Audit;

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public string? Role { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Reference { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset At { get; set; }
    public Guid? LedgerId { get; set; }
}

public sealed class AuditLogMap : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_logs", t => t.UseSqlOutputClause(false));
        b.Property(x => x.Role).HasMaxLength(32);
        b.HasKey(x => x.Id);
        b.Property(x => x.Actor).HasMaxLength(128);
        b.Property(x => x.Action).HasMaxLength(64);
        b.Property(x => x.Reference).HasMaxLength(256);
        b.HasOne<LedgerTransaction>().WithMany().HasForeignKey(x => x.LedgerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.LedgerId, x.Action }).IsUnique().HasFilter("[LedgerId] IS NOT NULL");
    }
}

public sealed class AuditService(PayLinkDbContext db, IHttpContextAccessor? context = null) : IAudit
{
    public void Record(AuditItem item) => Record(item, null);

    public void Record(AuditItem item, Guid? ledgerId, string? role = null)
    {
        var user = context?.HttpContext?.User;
        if (item.Actor == "system") role = "System";
        else if (role is null && user?.Identity?.IsAuthenticated == true &&
            user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value == item.Actor)
            role = user.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        db.Set<AuditLog>().Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            Actor = item.Actor,
            Role = role,
            Action = item.Action,
            Reference = item.Reference,
            Reason = item.Reason,
            At = item.At.ToUniversalTime(),
            LedgerId = ledgerId
        });
    }
}

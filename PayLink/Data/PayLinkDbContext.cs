using Microsoft.EntityFrameworkCore;

namespace PayLink.Data;

public sealed class PayLinkDbContext(DbContextOptions<PayLinkDbContext> options) : DbContext(options)
{
    private void CheckAuditChanges()
    {
        if (ChangeTracker.Entries<PayLink.Modules.Accounts.Audit.AuditLog>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Audit log is append only.");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CheckAuditChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CheckAuditChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PayLinkDbContext).Assembly);
    }
}

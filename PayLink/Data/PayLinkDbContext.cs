using Microsoft.EntityFrameworkCore;

namespace PayLink.Data;

public sealed class PayLinkDbContext(DbContextOptions<PayLinkDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PayLinkDbContext).Assembly);
    }
}

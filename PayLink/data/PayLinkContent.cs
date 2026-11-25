using Microsoft.EntityFrameworkCore;

public class PayLinkDbContext : DbContext
{
    public PayLinkDbContext(DbContextOptions<PayLinkDbContext> options)
        : base(options)
    {
    }
}
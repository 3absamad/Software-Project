using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;

namespace PayLink.Modules.Billers.Catalog.Admin;

public interface ICatalogWriteStore
{
    Task<Biller?> FindBillerAsync(string code, CancellationToken ct);
    Task<BillerService?> FindServiceAsync(string code, CancellationToken ct);
    void Add(Biller biller);
    void Add(BillerService service);
    void Remove(ServiceInputField field);
    Task<bool> TrySaveAsync(CancellationToken ct);
}

internal sealed class CatalogWriteStore(PayLinkDbContext db) : ICatalogWriteStore
{
    public Task<Biller?> FindBillerAsync(string code, CancellationToken ct) =>
        db.Set<Biller>().SingleOrDefaultAsync(b => b.Code == code, ct);

    public Task<BillerService?> FindServiceAsync(string code, CancellationToken ct) =>
        db.Set<BillerService>().Include(s => s.Fields).SingleOrDefaultAsync(s => s.Code == code, ct);

    public void Add(Biller biller) => db.Add(biller);
    public void Add(BillerService service) => db.Add(service);
    public void Remove(ServiceInputField field) => db.Remove(field);

    public async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            // IAudit stages its record in this same scoped context.
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // The unique index also covers concurrent requests that passed the initial lookup.
            return false;
        }
    }
}

using Microsoft.EntityFrameworkCore;
using PayLink.Data;

namespace PayLink.Modules.Billers.Catalog;

public sealed record InputFieldInfo(string FieldName, string FieldLabel, string FieldType,
    bool IsRequired, string? ValidationRegex);

public sealed record ServiceInfo(string Code, string Name, decimal MinAmount, decimal MaxAmount,
    IReadOnlyList<InputFieldInfo> Fields);

public sealed record BillerInfo(string Code, string Name, IReadOnlyList<ServiceInfo> Services);

public interface IBillerCatalog
{
    Task<IReadOnlyList<BillerInfo>> ListAsync(CancellationToken ct);
    Task<BillerInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed class BillerCatalog(PayLinkDbContext db) : IBillerCatalog
{
    public async Task<IReadOnlyList<BillerInfo>> ListAsync(CancellationToken ct) =>
        await ActiveDirectory(db.Set<Biller>().AsNoTracking()).ToListAsync(ct);

    public Task<BillerInfo?> FindAsync(string code, CancellationToken ct) =>
        ActiveDirectory(db.Set<Biller>().AsNoTracking().Where(b => b.Code == code)).SingleOrDefaultAsync(ct);

    public static IQueryable<BillerInfo> ActiveDirectory(IQueryable<Biller> billers) =>
        billers.Where(b => b.Status == CatalogStatus.ACTIVE)
            .OrderBy(b => b.Code)
            .Select(b => new BillerInfo(b.Code, b.Name, b.Services
                .Where(s => s.Status == CatalogStatus.ACTIVE)
                .OrderBy(s => s.Code)
                .Select(s => new ServiceInfo(s.Code, s.Name, s.MinAmount, s.MaxAmount, s.Fields
                    .OrderBy(f => f.FieldName)
                    .Select(f => new InputFieldInfo(f.FieldName, f.FieldLabel, f.FieldType,
                        f.IsRequired, f.ValidationRegex))
                    .ToList()))
                .ToList()));
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Billers.Catalog;

namespace PayLink.Tests.Billers;

public class BillerCatalogTests
{
    // Use the SQL Server provider to inspect the relational model without opening a connection.
    private static PayLinkDbContext Context() => new(
        new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseSqlServer("Server=localhost;Database=CatalogModelOnly;Integrated Security=true")
            .Options);

    [Fact]
    public void Shared_context_discovers_catalog_tables_keys_and_seed_inserts()
    {
        using var db = Context();
        var sql = db.Database.GenerateCreateScript();

        foreach (var table in new[] { "billers", "biller_services", "service_input_fields" })
        {
            Assert.Contains($"CREATE TABLE [{table}]", sql);
            Assert.Contains($"INSERT INTO [{table}]", sql);
        }
        Assert.Contains("FOREIGN KEY ([biller_id]) REFERENCES [billers] ([id])", sql);
        Assert.Contains("FOREIGN KEY ([service_id]) REFERENCES [biller_services] ([id])", sql);
        Assert.Contains("[min_amount] decimal(18,2)", sql);
        Assert.Contains("[max_amount] decimal(18,2)", sql);
        Assert.Contains("CK_biller_services_limits", sql);
        Assert.Contains("ON [service_input_fields] ([service_id], [field_name])", sql);
    }

    [Theory]
    [InlineData("ElectroCo", "electricity", "meter_number", "^[0-9]{10}$")]
    [InlineData("AquaCo", "water", "invoice_reference", null)]
    [InlineData("TopUpNet", "mobile", "phone_number", "^[0-9]{11}$")]
    public void Seed_links_each_active_service_to_its_required_input(
        string billerCode, string serviceCode, string fieldName, string? pattern)
    {
        using var db = Context();
        var model = db.GetService<IDesignTimeModel>().Model;
        var biller = model.FindEntityType(typeof(Biller))!.GetSeedData().Single(b => (string?)b["Code"] == billerCode);
        var service = model.FindEntityType(typeof(BillerService))!.GetSeedData()
            .Single(s => Equals(s["BillerId"], biller["Id"]) && (string?)s["Code"] == serviceCode);
        var field = model.FindEntityType(typeof(ServiceInputField))!.GetSeedData()
            .Single(f => Equals(f["ServiceId"], service["Id"]) && (string?)f["FieldName"] == fieldName);

        Assert.Equal(CatalogStatus.ACTIVE, biller["Status"]);
        Assert.Equal(CatalogStatus.ACTIVE, service["Status"]);
        Assert.Equal(5m, service["MinAmount"]);
        Assert.Equal(10000m, service["MaxAmount"]);
        Assert.Equal(true, field["IsRequired"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)field["FieldLabel"]));
        Assert.Equal("string", field["FieldType"]);
        Assert.Equal(pattern, field["ValidationRegex"]);
    }

    [Fact]
    public void Directory_omits_disabled_billers_and_services_and_preserves_input_metadata()
    {
        var active = new Biller { Code = "GasCo", Name = "Gas", Status = CatalogStatus.ACTIVE };
        var disabled = new Biller { Code = "OldCo", Name = "Old", Status = CatalogStatus.DISABLED };
        var gas = new BillerService
        {
            Code = "gas",
            Name = "Gas bill",
            Status = CatalogStatus.ACTIVE,
            MinAmount = 10m,
            MaxAmount = 500m
        };
        gas.Fields.Add(new ServiceInputField
        {
            FieldName = "meter_code",
            FieldLabel = "Meter code",
            FieldType = "string",
            ValidationRegex = "^[0-9]{5}$"
        });
        active.Services.Add(gas);
        active.Services.Add(new BillerService { Code = "old", Name = "Old", Status = CatalogStatus.DISABLED });

        var directory = BillerCatalog.ActiveDirectory(new[] { disabled, active }.AsQueryable());

        var biller = Assert.Single(directory);
        Assert.Equal("GasCo", biller.Code);
        var service = Assert.Single(biller.Services);
        Assert.Equal("gas", service.Code);
        Assert.Equal(10m, service.MinAmount);
        Assert.Equal(500m, service.MaxAmount);
        Assert.Equal(new InputFieldInfo("meter_code", "Meter code", "string", true, "^[0-9]{5}$"),
            Assert.Single(service.Fields));
    }

    [Fact]
    public void Directory_projection_translates_to_SQL_Server()
    {
        using var db = Context();
        var sql = BillerCatalog.ActiveDirectory(db.Set<Biller>().Where(b => b.Code == "AquaCo")).ToQueryString();

        Assert.Contains("[billers]", sql);
        Assert.Contains("[biller_services]", sql);
        Assert.Contains("[service_input_fields]", sql);
        Assert.Contains("[validation_regex]", sql);
        Assert.Contains("ACTIVE", sql);
    }

    [Fact]
    public void Catalog_resolves_in_the_callers_scope()
    {
        var services = new ServiceCollection();
        services.AddDbContext<PayLinkDbContext>(options => options.UseSqlServer());
        services.AddBillers(new ConfigurationBuilder().Build());
        using var root = services.BuildServiceProvider(validateScopes: true);
        using var scope = root.CreateScope();

        var catalog = scope.ServiceProvider.GetRequiredService<IBillerCatalog>();

        Assert.IsType<BillerCatalog>(catalog);
        Assert.Same(catalog, scope.ServiceProvider.GetRequiredService<IBillerCatalog>());
    }

    [Fact]
    public async Task Missing_or_disabled_biller_returns_404()
    {
        var controller = new BillersController(new EmptyCatalog());

        var result = await controller.Services("Unknown", CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(404, problem.StatusCode);
        Assert.IsType<ProblemDetails>(problem.Value);
    }

    private sealed class EmptyCatalog : IBillerCatalog
    {
        public Task<IReadOnlyList<BillerInfo>> ListAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<BillerInfo>>([]);

        public Task<BillerInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<BillerInfo?>(null);
    }
}

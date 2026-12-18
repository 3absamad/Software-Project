using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PayLink.Contracts;
using PayLink.Modules.Billers.Catalog;
using PayLink.Modules.Billers.Catalog.Admin;

namespace PayLink.Tests.Billers;

// Run MVC routing, authorization, input binding and the real controller in process.
// Replace only the identity source, audit sink and persistence. No SQL connection is opened.
public sealed class CatalogAdminTests : IAsyncLifetime
{
    private const string Actor = "12345678-1111-2222-3333-1234567890ab";
    private const string BillerPath = "/api/v1/admin/billers";
    private const string BillerJson = """
        {"code":"GasCo","name":"Gas Co","protocol":"REST_JSON","timeoutSeconds":10}
        """;
    private const string ServiceJson = """
        {"code":"gas","name":"Natural Gas Bill","minAmount":5,"maxAmount":10000,
         "fields":[{"fieldName":"meter_code","fieldLabel":"Meter code","fieldType":"string",
                    "isRequired":true,"validationRegex":"^[0-9]{5}$"}]}
        """;

    private readonly TestStore store = new();
    private readonly TestAudit audit = new();
    private readonly WebApplication app;
    private readonly RequestDelegate pipeline;

    public CatalogAdminTests()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(CatalogAdminController).Assembly.GetName().Name
        });
        builder.Logging.ClearProviders();
        builder.Services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ICatalogWriteStore>(store);
        builder.Services.AddSingleton<IAudit>(audit);
        app = builder.Build();
        var http = new ApplicationBuilder(app.Services);
        http.UseRouting();
        http.UseAuthorization();
        http.UseEndpoints(routes => routes.MapControllers());
        pipeline = http.Build();
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => app.DisposeAsync().AsTask();

    [Fact]
    public async Task Create_biller_and_initial_service_in_one_audited_save()
    {
        var body = BillerJson[..^1] + ",\"service\":" + ServiceJson + "}";

        Assert.Equal(201, await Send("POST", BillerPath, body));

        var biller = Assert.Single(BillerCatalog.ActiveDirectory(store.Billers.AsQueryable()));
        Assert.Equal("GasCo", biller.Code);
        var service = Assert.Single(biller.Services);
        Assert.Equal("gas", service.Code);
        Assert.Equal("meter_code", Assert.Single(service.Fields).FieldName);
        Assert.Equal(1, store.Saves);
        Assert.Equal(2, audit.Records.Count);
        Assert.All(audit.Records, item => Assert.Equal(Actor, item.Actor));
        Assert.Contains(audit.Records, item => item.Action == "Biller.Created" && item.Reference == "GasCo");
        Assert.Contains(audit.Records, item => item.Action == "Service.Created" && item.Reference == "gas");
    }

    [Fact]
    public async Task Partial_updates_preserve_fields_and_disable_entries_without_deletion()
    {
        await CreateCatalog();
        var biller = Assert.Single(store.Billers);
        var service = Assert.Single(biller.Services);
        var field = Assert.Single(service.Fields);

        Assert.Equal(204, await Send("PATCH", "/api/v1/admin/services/gas", """
            {"name":"Gas payment","minAmount":7.50,"status":"DISABLED"}
            """));
        Assert.Equal("Gas payment", service.Name);
        Assert.Equal(7.50m, service.MinAmount);
        Assert.Equal(10000m, service.MaxAmount);
        Assert.Same(field, Assert.Single(service.Fields));
        Assert.Empty(Assert.Single(BillerCatalog.ActiveDirectory(store.Billers.AsQueryable())).Services);

        Assert.Equal(204, await Send("PATCH", BillerPath + "/GasCo", """
            {"status":"DISABLED","name":"Gas Company"}
            """));
        Assert.Equal("Gas Company", biller.Name);
        Assert.Equal(10, biller.TimeoutSeconds);
        Assert.Empty(BillerCatalog.ActiveDirectory(store.Billers.AsQueryable()));
        Assert.Equal(4, store.Saves);
        Assert.Equal(4, audit.Records.Count);
        Assert.Contains(audit.Records, item => item.Action == "Biller.Updated" && item.Reason.Contains("DISABLED"));
        Assert.Contains(audit.Records, item => item.Action == "Service.Updated" && item.Reason.Contains("DISABLED"));
    }

    [Fact]
    public async Task Schema_replacement_updates_matching_rows_and_removes_obsolete_fields()
    {
        await CreateCatalog();
        var fields = store.Billers.Single().Services.Single().Fields;
        var original = Assert.Single(fields);
        Assert.Equal(204, await Send("PATCH", "/api/v1/admin/services/gas", """
            {"fields":[{"fieldName":"meter_code","fieldLabel":"New meter","fieldType":"string","isRequired":true},
                       {"fieldName":"area","fieldLabel":"Area","fieldType":"string","isRequired":false}]}
            """));
        Assert.Equal("New meter", original.FieldLabel);
        Assert.Contains(original, fields);
        Assert.Equal(2, fields.Count);
        Assert.Equal(204, await Send("PATCH", "/api/v1/admin/services/gas", """
            {"fields":[{"fieldName":"area","fieldLabel":"Area","fieldType":"string","isRequired":true}]}
            """));
        Assert.Same(original, Assert.Single(store.Removed));
        Assert.True(Assert.Single(fields).IsRequired);
    }

    [Theory]
    [InlineData("Customer", "POST", "/api/v1/admin/billers")]
    [InlineData("Agent", "PATCH", "/api/v1/admin/billers/GasCo")]
    [InlineData("Support", "POST", "/api/v1/admin/billers/GasCo/services")]
    [InlineData("Customer", "PATCH", "/api/v1/admin/services/gas")]
    public async Task Forbidden_attempt_is_audited_before_body_binding(string role, string verb, string path)
    {
        Assert.Equal(403, await Send(verb, path, "invalid json", role));
        var item = Assert.Single(audit.Records);
        Assert.Equal("Catalog.AccessDenied", item.Action);
        Assert.Equal(Actor, item.Actor);
        Assert.Empty(store.Billers);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task Admin_without_an_account_identifier_cannot_write()
    {
        Assert.Equal(403, await Send("POST", BillerPath, BillerJson, actor: null));
        Assert.Empty(store.Billers);
        Assert.Equal("Catalog.AccessDenied", Assert.Single(audit.Records).Action);
    }

    [Fact]
    public async Task Duplicate_codes_and_missing_targets_have_no_success_audit()
    {
        await CreateCatalog();
        Assert.Equal(409, await Send("POST", BillerPath, BillerJson));
        Assert.Equal(409, await Send("POST", BillerPath + "/GasCo/services", ServiceJson));
        Assert.Equal(404, await Send("POST", BillerPath + "/Unknown/services", ServiceJson));
        Assert.Equal(404, await Send("PATCH", "/api/v1/admin/services/unknown", """{"name":"New"}"""));
        Assert.Equal(404, await Send("PATCH", BillerPath + "/Unknown", """{"name":"New"}"""));
        Assert.Equal(2, audit.Records.Count);
        Assert.Equal(2, store.Saves);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"name":" "}""")]
    [InlineData("""{"status":99}""")]
    [InlineData("""{"minAmount":0}""")]
    [InlineData("""{"maxAmount":4.99}""")]
    [InlineData("""{"minAmount":5.005}""")]
    [InlineData("""{"fields":[]}""")]
    [InlineData("""{"fields":[{"fieldName":"x","fieldLabel":"A","fieldType":"string","validationRegex":"["}]}""")]
    [InlineData("""{"fields":[{"fieldName":"x","fieldLabel":"A","fieldType":"string"},{"fieldName":"X","fieldLabel":"B","fieldType":"string"}]}""")]
    public async Task Invalid_patch_does_not_change_tracked_service(string body)
    {
        await CreateCatalog();

        Assert.Equal(400, await Send("PATCH", "/api/v1/admin/services/gas", body));
        var service = store.Billers.Single().Services.Single();
        Assert.Equal(5m, service.MinAmount);
        Assert.Equal("meter_code", Assert.Single(service.Fields).FieldName);
        Assert.Equal(2, store.Saves);
        Assert.Equal(2, audit.Records.Count);
    }

    [Fact]
    public async Task Invalid_initial_service_does_not_create_a_partial_biller()
    {
        var body = BillerJson[..^1] + ",\"service\":" + ServiceJson.Replace("10000", "1") + "}";
        Assert.Equal(400, await Send("POST", BillerPath, body));
        Assert.Empty(store.Billers);
        Assert.Empty(audit.Records);
        Assert.Equal(0, store.Saves);
    }

    private async Task CreateCatalog()
    {
        Assert.Equal(201, await Send("POST", BillerPath, BillerJson));
        Assert.Equal(201, await Send("POST", BillerPath + "/GasCo/services", ServiceJson));
    }

    private async Task<int> Send(string method, string path, string body, string role = "Admin", string? actor = Actor)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var identity = new ClaimsIdentity("Test");
        identity.AddClaim(new Claim(ClaimTypes.Role, role));
        if (actor is not null)
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, actor));

        var http = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new ClaimsPrincipal(identity)
        };
        http.Request.Method = method;
        http.Request.Path = path;
        http.Request.ContentType = "application/json";
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        http.Request.ContentLength = http.Request.Body.Length;
        http.Features.Set<IHttpRequestBodyDetectionFeature>(new BodyDetection());
        http.Response.Body = new MemoryStream();
        await pipeline(http);
        return http.Response.StatusCode;
    }

    private sealed class BodyDetection : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    private sealed class TestAudit : IAudit
    {
        public List<AuditItem> Records { get; } = [];
        public void Record(AuditItem item) => Records.Add(item);
    }

    private sealed class TestStore : ICatalogWriteStore
    {
        public List<Biller> Billers { get; } = [];
        public List<ServiceInputField> Removed { get; } = [];
        public int Saves { get; private set; }

        public Task<Biller?> FindBillerAsync(string code, CancellationToken ct) =>
            Task.FromResult(Billers.SingleOrDefault(b => b.Code == code));

        public Task<BillerService?> FindServiceAsync(string code, CancellationToken ct) =>
            Task.FromResult(Billers.SelectMany(b => b.Services).SingleOrDefault(s => s.Code == code));

        public void Add(Biller biller) => Billers.Add(biller);
        public void Add(BillerService service) => Billers.Single(b => b.Id == service.BillerId).Services.Add(service);
        public void Remove(ServiceInputField field) => Removed.Add(field);

        public Task<bool> TrySaveAsync(CancellationToken ct)
        {
            Saves++;
            return Task.FromResult(true);
        }
    }
}

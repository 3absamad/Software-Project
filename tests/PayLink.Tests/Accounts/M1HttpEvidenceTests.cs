using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Accounts;

namespace PayLink.Tests.Accounts;

public sealed class M1HttpEvidenceTests
{
    [Fact]
    public async Task Cookie_csrf_roles_and_wallet_ownership_over_http()
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL") ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL.");
        var sql = new SqlConnectionStringBuilder(connection) { InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N") };
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AccountsController).Assembly.GetName().Name,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews();
        builder.Services.AddDbContext<PayLinkDbContext>(o => o.UseSqlServer(sql.ConnectionString));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddAuthorization();
        builder.Services.AddAccounts(builder.Configuration);
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
        try
        {
            await db.Database.EnsureCreatedAsync();
            await app.StartAsync();
            using var a = Client(app.Urls.Single());
            using var b = Client(app.Urls.Single());
            Assert.Equal(HttpStatusCode.Unauthorized, (await a.GetAsync("/api/v1/wallet")).StatusCode);
            var credentials = new { phone = "01012345678", password = "TestPassword123!" };
            Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/v1/accounts", credentials)).StatusCode);
            await Csrf(a);
            var registration = await a.PostAsJsonAsync("/api/v1/accounts", credentials);
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
            var account = await registration.Content.ReadFromJsonAsync<JsonElement>();
            var id = account.GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.Unauthorized, (await a.PostAsJsonAsync("/api/v1/sessions", new { credentials.phone, password = "WrongPassword123!" })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync("/api/v1/sessions", credentials)).StatusCode);
            a.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
            a.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/v1/wallet/top-ups", new { amount = 500m, source = 0 })).StatusCode);
            await Csrf(a);
            Assert.Equal(HttpStatusCode.OK, (await a.PostAsJsonAsync("/api/v1/wallet/top-ups", new { amount = 500m, source = 0 })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await a.PatchAsJsonAsync($"/api/v1/admin/accounts/{id}/verification", new { isVerified = true })).StatusCode);
            await Csrf(b);
            var other = new { phone = "01012345679", password = "TestPassword123!" };
            Assert.Equal(HttpStatusCode.Created, (await b.PostAsJsonAsync("/api/v1/accounts", other)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await b.PostAsJsonAsync("/api/v1/sessions", other)).StatusCode);
            await Csrf(b);
            b.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.Forbidden, (await b.PostAsJsonAsync("/api/v1/wallet/top-ups", new { amount = 10m, source = 0, customerAccountId = id })).StatusCode);
            Assert.Equal(500m, (await a.GetFromJsonAsync<JsonElement>("/api/v1/wallet")).GetProperty("available").GetDecimal());
            Assert.Equal(0m, (await b.GetFromJsonAsync<JsonElement>("/api/v1/wallet")).GetProperty("available").GetDecimal());
        }
        finally
        {
            await app.StopAsync();
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static HttpClient Client(string address) => new(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() }) { BaseAddress = new Uri(address) };

    private static async Task Csrf(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        var response = await client.GetFromJsonAsync<JsonElement>("/api/v1/sessions/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", response.GetProperty("token").GetString());
    }
}

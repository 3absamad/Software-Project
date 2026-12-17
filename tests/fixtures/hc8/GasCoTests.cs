using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Contracts;
using PayLink.Modules;
using PayLink.Modules.Billers.Catalog;
using PayLink.Modules.Billers.Integration;

namespace PayLink.Tests.Billers;

public class GasCoTests
{
    [Fact]
    public async Task Registered_provider_uses_existing_gateway_and_only_sends_principal()
    {
        using var root = Build(true);
        using var scope = root.CreateScope();
        var gateway = scope.ServiceProvider.GetRequiredService<IBillers>();
        var inquiry = new Inquiry("GasCo", "gas", "G-0001", null);
        Assert.Equal(new Bill(75.50m, 1m, 500m), await gateway.InquireAsync(inquiry, default));
        var order = new Order(Guid.NewGuid(), "G1", Guid.NewGuid(), null, "GasCo", "gas", "G-0001",
            new Quote(75.50m, 2.50m, 0m));
        var paid = await gateway.SendAsync(order, default);
        Assert.Equal(new Outcome(BillerOutcome.Confirmed, "R1", null), paid);
        Assert.Equal(paid, await gateway.QueryAsync("GasCo", "G1", default));
        Assert.Equal(BillerOutcome.Inconclusive, (await gateway.QueryAsync("GasCo", "G2", default)).Status);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            gateway.InquireAsync(inquiry with { Subscriber = "bad" }, default));
    }

    [Fact]
    public void Configuration_is_required_even_when_adapter_is_present()
    {
        using var root = Build(false);
        using var scope = root.CreateScope();
        Assert.Null(scope.ServiceProvider.GetKeyedService<IBillerTransport>("GasCo"));
    }

    [Theory]
    [InlineData("{}", BillerOutcome.Inconclusive)]
    [InlineData("invalid", BillerOutcome.Inconclusive)]
    [InlineData("{\"id\":\"G1\",\"state\":\"paid\"}", BillerOutcome.Inconclusive)]
    [InlineData("{\"id\":\"G1\",\"state\":\"declined\",\"reason\":\"Closed\"}", BillerOutcome.Refused)]
    public void Gas_responses_are_mapped_by_the_configured_adapter(string body, BillerOutcome status)
    {
        using var root = Build(true);
        using var scope = root.CreateScope();
        var adapter = scope.ServiceProvider.GetRequiredKeyedService<IPaymentResponseAdapter>("GasCo");
        Assert.Equal(status, adapter.MapPaymentResponse(body).Status);
    }

    private static ServiceProvider Build(bool enabled)
    {
        var config = new ConfigurationBuilder();
        if (enabled)
            config.AddJsonFile(Environment.GetEnvironmentVariable("HC8_CONFIG")!);

        var services = new ServiceCollection();
        services.AddBillers(config.Build());
        services.AddSingleton<IBillerCatalog>(new Catalog());
        services.AddHttpClient("GasCo").ConfigurePrimaryHttpMessageHandler(() => new Provider());
        return services.BuildServiceProvider(validateScopes: true);
    }

    private sealed class Catalog : IBillerCatalog
    {
        public Task<IReadOnlyList<BillerInfo>> ListAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<BillerInfo?> FindAsync(string code, CancellationToken ct)
        {
            var field = new InputFieldInfo("meter_code", "Meter code", "string", true, "^G-[0-9]{4}$");
            var gas = new ServiceInfo("gas", "Natural Gas Bill", 1m, 500m, [field]);
            return Task.FromResult<BillerInfo?>(code == "GasCo" ? new BillerInfo(code, "GasCo", [gas]) : null);
        }
    }

    private sealed class Provider : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("gasco.invalid", request.RequestUri!.Host);
            if (request.Method == HttpMethod.Get && request.RequestUri.AbsolutePath == "/meters/G-0001")
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { meterCode = "G-0001", balance = 75.50m })
                };

            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal("/charges", request.RequestUri.AbsolutePath);
                using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                Assert.Equal(75.50m, json.RootElement.GetProperty("principal").GetDecimal());
                Assert.Equal("G-0001", json.RootElement.GetProperty("meterCode").GetString());
                Assert.Equal("G1", json.RootElement.GetProperty("id").GetString());
            }
            else
            {
                Assert.Contains(request.RequestUri.AbsolutePath, new[] { "/charges/G1", "/charges/G2" });
            }

            // G2 deliberately receives a reply belonging to G1.
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = "G1", state = "paid", token = "R1" })
            };
        }
    }
}

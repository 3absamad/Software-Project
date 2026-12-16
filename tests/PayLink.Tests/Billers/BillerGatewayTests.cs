using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Contracts;
using PayLink.Modules;
using PayLink.Modules.Billers.Catalog;
using PayLink.Modules.Billers.Integration;
using PayLink.Modules.Billers.Integration.ElectroCo;

namespace PayLink.Tests.Billers;

public class BillerGatewayTests
{
    private const string Meter = "0123456789";
    private static readonly Inquiry Inquiry = new("ElectroCo", "electricity", Meter, null);
    private static readonly Order Order = new(Guid.NewGuid(), "PL-1", Guid.NewGuid(), null,
        "ElectroCo", "electricity", Meter, new Quote(350m, 2.50m, 0m));

    [Theory]
    [InlineData("")]
    [InlineData("123456789")]
    [InlineData("123456789x")]
    [InlineData("0123456789\n")]
    public async Task Invalid_subscriber_never_reaches_the_provider(string value)
    {
        var gateway = new BillerGateway(new Catalog(), _ => throw new InvalidOperationException());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            gateway.InquireAsync(Inquiry with { Subscriber = value }, default));
        var reply = await gateway.SendAsync(Order with { Subscriber = value }, default);
        Assert.Equal(BillerOutcome.Refused, reply.Status);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("4.99")]
    [InlineData("10000.01")]
    [InlineData("7.005")]
    public async Task Invalid_amount_is_blocked_before_transport(string text)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var gateway = new BillerGateway(new Catalog(), _ => throw new InvalidOperationException());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            gateway.InquireAsync(Inquiry with { Amount = amount }, default));
        var result = await gateway.SendAsync(Order with { Price = new Quote(amount, 0, 0) }, default);
        Assert.Equal(BillerOutcome.Refused, result.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10000)]
    public async Task Inquiry_keeps_zero_debt_and_inclusive_bounds(int amount)
    {
        var client = new Client(_ => Json($$"""{"meter":"0123456789","amount":{{amount}}}"""));
        var gateway = new BillerGateway(new Catalog(), _ => new ElectroCoAdapter(client));
        Assert.Equal(new Bill(amount, 5m, 10000m), await gateway.InquireAsync(Inquiry, default));
    }

    [Fact]
    public async Task Disabled_after_inquiry_blocks_payment_but_keeps_status_lookup()
    {
        var catalog = new Catalog();
        var client = new Client(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            return request.RequestUri!.PathAndQuery switch
            {
                "/v1/inquiries/0123456789" => Json("""{"meter":"0123456789","amount":350}"""),
                "/v1/payments?reference=PL-1" => Json("""{"reference":"PL-1","status":"confirmed","confirmation":"E1"}"""),
                _ => throw new InvalidOperationException()
            };
        });
        var gateway = new BillerGateway(catalog, _ => new ElectroCoAdapter(client));
        await gateway.InquireAsync(Inquiry, default);
        catalog.Enabled = false;
        var refused = await gateway.SendAsync(Order, default);
        Assert.Equal(BillerOutcome.Refused, refused.Status);
        Assert.Contains("unavailable", refused.Reason);
        var status = await gateway.QueryAsync("ElectroCo", "PL-1", default);
        Assert.Equal(BillerOutcome.Confirmed, status.Status);
        Assert.Equal(2, client.Calls);
    }

    [Fact]
    public async Task Payment_sends_only_the_principal_with_the_original_reference()
    {
        var client = new Client(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/v1/payments", request.RequestUri!.AbsolutePath);
            return Json("""{"reference":"PL-1","status":"confirmed","confirmation":"EC-1"}""");
        });
        var gateway = new BillerGateway(new Catalog(), _ => new ElectroCoAdapter(client));
        var outcome = await gateway.SendAsync(Order, default);
        Assert.Equal(new Outcome(BillerOutcome.Confirmed, "EC-1", null), outcome);
        using var json = JsonDocument.Parse(client.Body!);
        Assert.Equal(350m, json.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal(Meter, json.RootElement.GetProperty("meter").GetString());
        Assert.Equal(Order.Reference, json.RootElement.GetProperty("reference").GetString());
        Assert.Equal(3, json.RootElement.EnumerateObject().Count());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"status":"confirmed","reference":"PL-1"}""")]
    [InlineData("""{"status":"refused","reference":"wrong"}""")]
    [InlineData("""{"status":"refused","reference":"PL-1","confirmation":"EC-9"}""")]
    public async Task Ambiguous_responses_do_not_authorize_release(string body)
    {
        var client = new Client(_ => Json(body));
        var gateway = new BillerGateway(new Catalog(), _ => new ElectroCoAdapter(client));
        Assert.Equal(BillerOutcome.Inconclusive, (await gateway.SendAsync(Order, default)).Status);
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public async Task Timeout_never_reposts_or_converts_to_refusal()
    {
        var client = new Client(_ => throw new TaskCanceledException());
        var gateway = new BillerGateway(new Catalog(), _ => new ElectroCoAdapter(client));
        Assert.Equal(BillerOutcome.Inconclusive, (await gateway.SendAsync(Order, default)).Status);
        Assert.Equal(1, client.Calls);
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => gateway.SendAsync(Order, source.Token));
        Assert.Equal(1, client.Calls);
    }

    [Fact]
    public void Configured_transport_and_gateway_resolve_through_the_existing_registry()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Billers:Adapters:ElectroCo"] = "ElectroCo"
        }).Build();
        var services = new ServiceCollection();
        services.AddBillers(config);
        services.AddSingleton<IBillerCatalog>(new Catalog());
        using var root = services.BuildServiceProvider(validateScopes: true);
        using var scope = root.CreateScope();
        Assert.IsType<BillerGateway>(scope.ServiceProvider.GetRequiredService<IBillers>());
        Assert.IsType<ElectroCoAdapter>(scope.ServiceProvider.GetKeyedService<IBillerTransport>("ElectroCo"));
        Assert.Null(scope.ServiceProvider.GetKeyedService<IBillerTransport>("Unknown"));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
    };

    private sealed class Client(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls { get; private set; }
        public string? Body { get; private set; }

        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri("http://localhost/") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            if (request.Content is not null)
                Body = await request.Content.ReadAsStringAsync(ct);
            return reply(request);
        }
    }

    private sealed class Catalog : IBillerCatalog
    {
        public bool Enabled { get; set; } = true;
        public Task<IReadOnlyList<BillerInfo>> ListAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<BillerInfo?> FindAsync(string code, CancellationToken ct)
        {
            var field = new InputFieldInfo("meter_number", "Meter number", "string", true, "^[0-9]{10}$");
            var service = new ServiceInfo("electricity", "Power", 5m, 10000m, [field]);
            return Task.FromResult<BillerInfo?>(Enabled ? new BillerInfo("ElectroCo", "Power", [service]) : null);
        }
    }
}

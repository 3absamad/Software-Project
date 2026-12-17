using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Billers.Integration;
using PayLink.Modules.Billers.Integration.AquaCo;
using PayLink.Modules.Billers.Integration.TopUpNet;

namespace PayLink.Tests.Billers;

public class ProviderFlowTests
{
    private readonly string secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly Inbox inbox = new();
    private readonly Payments payments = new();

    [Theory]
    [InlineData("CONFIRMED", "P1", "receipt", BillerOutcome.Confirmed)]
    [InlineData("CONFIRMED", "P2", "receipt", BillerOutcome.Inconclusive)]
    [InlineData("CONFIRMED", "P1", "", BillerOutcome.Inconclusive)]
    [InlineData("REJECTED", "P2", "", BillerOutcome.Inconclusive)]
    [InlineData("REJECTED", "P1", "receipt", BillerOutcome.Inconclusive)]
    [InlineData("REJECTED", "P1", "", BillerOutcome.Refused)]
    public async Task Water_response_must_match_the_payment(string status, string reference, string receipt, BillerOutcome expected)
    {
        using var client = new Transport($"""
            <s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/" xmlns="urn:paylink:aquaco:v1">
              <s:Body><PaymentResponse>
              <Status>{status}</Status><Reference>{reference}</Reference><Confirmation>{receipt}</Confirmation>
              </PaymentResponse></s:Body>
            </s:Envelope>
            """);
        var result = await new AquaCoAdapter(client).PayAsync("P1", "A&B", 350.25m, default);
        Assert.Equal(expected, result.Status);
        var xml = XElement.Parse(client.Sent!);
        XNamespace w = "urn:paylink:aquaco:v1";
        Assert.Equal("A&B", xml.Descendants(w + "Invoice").Single().Value);
        Assert.Equal("350.25", xml.Descendants(w + "Amount").Single().Value);
    }

    [Theory]
    [InlineData("accepted", "P1", BillerOutcome.Accepted)]
    [InlineData("success", "P1", BillerOutcome.Confirmed)]
    [InlineData("failed", "P1", BillerOutcome.Refused)]
    [InlineData("failed", "OTHER", BillerOutcome.Inconclusive)]
    [InlineData("unknown", "P1", BillerOutcome.Inconclusive)]
    public async Task Mobile_status_is_correlated(string status, string reference, BillerOutcome expected)
    {
        using var client = new Transport(JsonSerializer.Serialize(new { reference, status, callback_reference = "D1" }));
        Assert.Equal(expected, (await new TopUpNetAdapter(client).QueryAsync("P1", default)).Status);
    }

    [Fact]
    public void Water_and_mobile_resolve_independently()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Billers:Adapters:AquaCo"] = "AquaCo",
            ["Billers:Adapters:TopUpNet"] = "TopUpNet"
        }).Build();
        using var root = new ServiceCollection().AddBillers(config).BuildServiceProvider();
        using var scope = root.CreateScope();
        Assert.IsType<AquaCoAdapter>(scope.ServiceProvider.GetKeyedService<IBillerTransport>("AquaCo"));
        Assert.IsType<TopUpNetAdapter>(scope.ServiceProvider.GetKeyedService<IBillerTransport>("TopUpNet"));
    }

    [Fact]
    public void Callback_key_is_unique_per_biller_in_the_shared_model()
    {
        using var db = new PayLinkDbContext(new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=true").Options);
        var entity = db.Model.FindEntityType(typeof(BillerCallback))!;
        Assert.Equal("biller_callbacks", entity.GetTableName());
        Assert.Contains(entity.GetIndexes(), i => i.IsUnique &&
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "BillerId", "CallbackReference" }));
        Assert.Contains("CREATE TABLE [biller_callbacks]", db.Database.GenerateCreateScript());
    }

    [Fact]
    public async Task Overlapping_deliveries_acknowledge_both_and_resolve_once_with_a_test_inbox()
    {
        var replies = await Task.WhenAll(Receive(), Receive());
        Assert.All(replies, r => Assert.Equal(200, r));
        Assert.Equal(1, payments.Calls);
        Assert.Equal(BillerOutcome.Confirmed, payments.Last?.Status);
        Assert.Equal(409, await Receive("failed"));
        Assert.Equal(1, payments.Calls);
    }

    [Fact]
    public async Task Retry_after_interruption_uses_the_same_source_id()
    {
        payments.Interrupt = true;
        Assert.Equal(503, await Receive("failed"));
        Assert.Equal(200, await Receive("failed"));
        Assert.Equal(BillerOutcome.Refused, payments.Last?.Status);
        Assert.Equal(new[] { "TopUpNet:D1", "TopUpNet:D1" }, payments.Sources);
    }

    [Theory]
    [InlineData("success", "ElectroCo", true, 409)]
    [InlineData("pending", "TopUpNet", true, 400)]
    [InlineData("success", "TopUpNet", false, 401)]
    public async Task Invalid_callback_cannot_resolve(string status, string biller, bool signed, int code)
    {
        payments.Biller = biller;
        Assert.Equal(code, await Receive(status, signed));
        Assert.Equal(0, payments.Calls);
    }

    private async Task<int> Receive(string status = "success", bool signed = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Billers:TopUpNet:CallbackSecret"] = secret
        }).Build();
        var http = new DefaultHttpContext();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new TopUpCallback("P1", "D1", status));
        http.Request.Body = new MemoryStream(bytes);
        http.Request.Headers["X-TopUpNet-Signature"] = Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(signed ? secret : "wrong"), bytes));
        var controller = new TopUpCallbackController(config, inbox, NullLogger<TopUpCallbackController>.Instance, payments)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        return Assert.IsAssignableFrom<StatusCodeResult>(await controller.Receive(default)).StatusCode;
    }

    private sealed class Transport(string reply) : HttpMessageHandler, IHttpClientFactory
    {
        public string? Sent { get; private set; }
        public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new Uri("http://localhost/") };
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Content is not null)
                Sent = await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply) };
        }
    }

    private sealed class Inbox : ICallbackInbox
    {
        private readonly SemaphoreSlim gate = new(1);
        private TopUpCallback? applied;
        public async Task<Delivery> ProcessAsync(TopUpCallback message, Guid id, Func<Task<bool>> apply, CancellationToken ct)
        {
            await gate.WaitAsync(ct);
            try
            {
                if (applied is not null)
                    return applied == message ? Delivery.Duplicate : Delivery.Conflict;
                if (!await apply())
                    return Delivery.Retry;

                applied = message;
                return Delivery.Applied;
            }
            finally
            {
                gate.Release();
            }
        }
    }

    private sealed class Payments : IPayments
    {
        private readonly Guid id = Guid.NewGuid();
        public string Biller { get; set; } = "TopUpNet";
        public bool Interrupt { get; set; }
        public List<string> Sources { get; } = [];
        public int Calls => Sources.Count;
        public Outcome? Last { get; private set; }
        private PaymentView View(PaymentState state) => new(new Order(id, "P1", Guid.NewGuid(), null,
            Biller, "mobile", "01000000000", new Quote(20, 1, 0)), state, DateTimeOffset.UtcNow, null);

        public Task<PaymentView?> FindAsync(string reference, CancellationToken ct) =>
            Task.FromResult<PaymentView?>(View(PaymentState.SentToBiller));

        public async Task<PaymentView?> ResolveAsync(string reference, Outcome outcome, string sourceId, CancellationToken ct)
        {
            Sources.Add(sourceId);
            Last = outcome;
            await Task.Yield();
            if (Interrupt)
            {
                Interrupt = false;
                return null;
            }
            return View(outcome.Status == BillerOutcome.Confirmed ? PaymentState.Completed : PaymentState.Refunded);
        }

        public Task<IReadOnlyList<PaymentView>> ListAsync(string billerCode, DateOnly day, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PayLink.Contracts;
using PayLink.Modules.Billers.Catalog;
using PayLink.Modules.Billers.Integration;

sealed class WireCheck(string version) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (!path.StartsWith($"/v{version}/", StringComparison.Ordinal))
            throw new InvalidOperationException($"Expected v{version}, observed {path}.");

        if (path == "/v2/payments")
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsByteArrayAsync(ct));
            var body = json.RootElement;
            if (body.EnumerateObject().Count() != 3 || body.GetProperty("meterId").GetString() != "0123456789"
                || body.GetProperty("paymentRef").GetString() != "EC-TEST"
                || body.GetProperty("amountPiasters").GetInt64() != 35000)
                throw new InvalidOperationException("Unexpected ElectroCo v2 payment fields or amount.");

            Console.WriteLine("PASS EGP 350.00 -> 35000 piasters, EGP 2.50 fee excluded");
        }

        return await base.SendAsync(request, ct);
    }
}

static class ElectroContract
{
    public static async Task Run(IBillerTransport transport, string url, string key, string version)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        const string meter = "0123456789";
        var order = new Order(Guid.NewGuid(), "EC-TEST", Guid.NewGuid(), null, "ElectroCo", "electricity",
            meter, new Quote(350m, 2.50m, 0m));
        var gateway = new BillerGateway(new Catalog(), _ => transport);
        var bill = await gateway.InquireAsync(new Inquiry("ElectroCo", "electricity", meter, null), ct);
        Check(bill == new Bill(350m, 5m, 10000m), $"v{version} invoice in EGP");
        var result = await gateway.SendAsync(order, ct);
        Check(result.Status == BillerOutcome.Confirmed, "principal confirmed");
        Check(await gateway.QueryAsync("ElectroCo", order.Reference, ct) == result, "receipt matches query");
        Check(await gateway.SendAsync(order, ct) == result, "replay returns original receipt");
        Check(await transport.InquireAsync(meter, null, ct) == 0m, "settled meter has no debt");

        using var http = new HttpClient { BaseAddress = new Uri(url) };
        foreach (var route in new[] { "inquiries", "payments", "status" })
        {
            using var unsigned = await http.PostAsJsonAsync("v2/" + route, new { }, ct);
            Check(unsigned.StatusCode == HttpStatusCode.Unauthorized, $"unsigned {route} rejected");
        }

        const string path = "/v2/payments";
        const string data = """{"paymentRef":"OTHER","meterId":"2222222222","amountPiasters":35000}""";
        var source = Encoding.UTF8.GetBytes("POST\n" + path + "\n" + data);
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), source);
        using var changed = new HttpRequestMessage(HttpMethod.Post, path);
        changed.Headers.Add("X-ElectroCo-Signature", Convert.ToHexString(mac));
        changed.Content = new StringContent(data.Replace("35000", "35001"), Encoding.UTF8, "application/json");
        using var reply = await http.SendAsync(changed, ct);
        Check(reply.StatusCode == HttpStatusCode.Unauthorized, "altered signed amount rejected");

        if (version == "2")
        {
            try
            {
                await transport.PayAsync("FRACTION", meter, 350.001m, ct);
                throw new InvalidOperationException("Fractional piasters were accepted.");
            }
            catch (ArgumentOutOfRangeException)
            {
                Console.WriteLine("PASS fractional piasters rejected");
            }
            try
            {
                await transport.PayAsync("OVERFLOW", meter, decimal.MaxValue, ct);
                throw new InvalidOperationException("Overflow was ignored.");
            }
            catch (OverflowException)
            {
                Console.WriteLine("PASS checked conversion");
            }
        }
    }

    private static void Check(bool ok, string step)
    {
        if (!ok)
            throw new InvalidOperationException(step);
        Console.WriteLine("PASS " + step);
    }

    private sealed class Catalog : IBillerCatalog
    {
        public Task<IReadOnlyList<BillerInfo>> ListAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<BillerInfo?> FindAsync(string code, CancellationToken ct)
        {
            var field = new InputFieldInfo("meter_number", "Meter number", "string", true, "^[0-9]{10}$");
            var service = new ServiceInfo("electricity", "Power", 5m, 10000m, [field]);
            return Task.FromResult<BillerInfo?>(new BillerInfo("ElectroCo", "Power", [service]));
        }
    }
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.ElectroCo;

[ResponseAdapter("ElectroCo")]
public sealed class ElectroCoAdapter(IHttpClientFactory clients, IConfiguration? configuration = null) : IBillerTransport, IPaymentResponseAdapter
{
    // Preserve the original one-argument v1 client. The configured API defaults to v2.
    private readonly bool signed = configuration is not null && configuration["Billers:ElectroCo:Version"] switch
    {
        null or "2" => true,
        "1" => false,
        _ => throw new InvalidOperationException("Invalid ElectroCo version.")
    };
    private readonly string? signingKey = configuration?["Billers:ElectroCo:SigningKey"];
    private sealed record SignedInvoice(string MeterId, long? DuePiasters);
    private sealed record SignedReply(string PaymentRef, string Result, string? ReceiptId, string? Error);
    private sealed record Invoice(string Meter, decimal? Amount);
    private sealed record Reply(string Reference, string Status, string? Confirmation, string? Reason);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Outcome Unknown = new(BillerOutcome.Inconclusive, null, "Unrecognized ElectroCo response.");

    public async Task<decimal> InquireAsync(string subscriber, decimal? amount, CancellationToken ct)
    {
        using var client = clients.CreateClient("ElectroCo");
        using var response = signed
            ? await PostSignedAsync(client, "v2/inquiries", new { meterId = subscriber }, ct)
            : await client.GetAsync($"v1/inquiries/{Uri.EscapeDataString(subscriber)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new KeyNotFoundException("Meter not found.");

        response.EnsureSuccessStatusCode();
        if (signed)
        {
            var bill = await response.Content.ReadFromJsonAsync<SignedInvoice>(Json, ct);
            if (bill?.MeterId != subscriber || bill?.DuePiasters is not long piasters || piasters < 0)
                throw new InvalidDataException("Invalid ElectroCo v2 invoice.");

            return piasters / 100m;
        }

        var invoice = await response.Content.ReadFromJsonAsync<Invoice>(ct);
        if (invoice?.Meter != subscriber || invoice.Amount is not decimal due)
            throw new InvalidDataException("Invalid ElectroCo invoice.");

        return due;
    }

    public async Task<Outcome> PayAsync(string reference, string subscriber, decimal principal, CancellationToken ct)
    {
        using var client = clients.CreateClient("ElectroCo");
        if (signed)
        {
            var scaled = checked(principal * 100m);
            if (scaled <= 0 || scaled != decimal.Truncate(scaled))
                throw new ArgumentOutOfRangeException(nameof(principal), "Expected a positive whole number of piasters.");

            var payment = new { paymentRef = reference, meterId = subscriber, amountPiasters = checked((long)scaled) };
            using var result = await PostSignedAsync(client, "v2/payments", payment, ct);
            return await ReadAsync(result, reference, ct);
        }

        var body = new { reference, meter = subscriber, amount = principal };
        using var response = await client.PostAsJsonAsync("v1/payments", body, ct);
        return await ReadAsync(response, reference, ct);
    }

    public async Task<Outcome> QueryAsync(string reference, CancellationToken ct)
    {
        using var client = clients.CreateClient("ElectroCo");
        using var response = signed
            ? await PostSignedAsync(client, "v2/status", new { paymentRef = reference }, ct)
            : await client.GetAsync($"v1/payments?reference={Uri.EscapeDataString(reference)}", ct);
        return await ReadAsync(response, reference, ct);
    }

    public Outcome MapPaymentResponse(string payload) => Map(payload, null);

    private async Task<HttpResponseMessage> PostSignedAsync(HttpClient client, string path, object payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(signingKey))
            throw new InvalidOperationException("ElectroCo v2 requires a signing key.");

        var uri = new Uri(client.BaseAddress!, path);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, Json);
        var prefix = Encoding.UTF8.GetBytes($"POST\n{uri.PathAndQuery}\n");
        byte[] data = [.. prefix, .. bytes];
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), data);
        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Add("X-ElectroCo-Signature", Convert.ToHexString(signature));
        request.Content = new ByteArrayContent(bytes);
        request.Content.Headers.ContentType = new("application/json");
        return await client.SendAsync(request, ct);
    }

    private async Task<Outcome> ReadAsync(HttpResponseMessage response, string reference, CancellationToken ct) =>
        response.IsSuccessStatusCode ? Map(await response.Content.ReadAsStringAsync(ct), reference) : Unknown;

    private Outcome Map(string payload, string? expected)
    {
        try
        {
            Reply? reply;
            if (signed)
            {
                var result = JsonSerializer.Deserialize<SignedReply>(payload, Json);
                if (result is null || result.Result == "confirmed" && !string.IsNullOrWhiteSpace(result.Error))
                    return Unknown;

                reply = new Reply(result.PaymentRef, result.Result, result.ReceiptId, result.Error);
            }
            else
            {
                reply = JsonSerializer.Deserialize<Reply>(payload, Json);
            }

            if (reply is null || string.IsNullOrWhiteSpace(reply.Reference)
                || expected is not null && reply.Reference != expected)
                return Unknown;

            return reply.Status switch
            {
                "confirmed" when !string.IsNullOrWhiteSpace(reply.Confirmation) =>
                    new Outcome(BillerOutcome.Confirmed, reply.Confirmation, null),
                "refused" when string.IsNullOrWhiteSpace(reply.Confirmation) =>
                    new Outcome(BillerOutcome.Refused, null, reply.Reason ?? "ElectroCo refused the payment."),
                _ => Unknown
            };
        }
        catch (JsonException)
        {
            return Unknown;
        }
    }
}

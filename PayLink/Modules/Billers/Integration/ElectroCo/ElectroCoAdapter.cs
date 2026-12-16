using System.Net;
using System.Text.Json;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.ElectroCo;

[ResponseAdapter("ElectroCo")]
public sealed class ElectroCoAdapter(IHttpClientFactory clients) : IBillerTransport, IPaymentResponseAdapter
{
    private sealed record Invoice(string Meter, decimal? Amount);
    private sealed record Reply(string Reference, string Status, string? Confirmation, string? Reason);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Outcome Unknown = new(BillerOutcome.Inconclusive, null, "Unrecognized ElectroCo response.");

    public async Task<decimal> InquireAsync(string subscriber, decimal? amount, CancellationToken ct)
    {
        using var client = clients.CreateClient("ElectroCo");
        using var response = await client.GetAsync($"v1/inquiries/{Uri.EscapeDataString(subscriber)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new KeyNotFoundException("Meter not found.");

        response.EnsureSuccessStatusCode();
        var invoice = await response.Content.ReadFromJsonAsync<Invoice>(ct);
        if (invoice?.Meter != subscriber || invoice.Amount is not decimal due)
            throw new InvalidDataException("Invalid ElectroCo invoice.");

        return due;
    }

    public async Task<Outcome> PayAsync(string reference, string subscriber, decimal principal, CancellationToken ct)
    {
        using var client = clients.CreateClient("ElectroCo");
        var body = new { reference, meter = subscriber, amount = principal };
        using var response = await client.PostAsJsonAsync("v1/payments", body, ct);
        return await ReadAsync(response, reference, ct);
    }

    public async Task<Outcome> QueryAsync(string reference, CancellationToken ct)
    {
        using var client = clients.CreateClient("ElectroCo");
        using var response = await client.GetAsync($"v1/payments?reference={Uri.EscapeDataString(reference)}", ct);
        return await ReadAsync(response, reference, ct);
    }

    public Outcome MapPaymentResponse(string payload) => Map(payload, null);

    private static async Task<Outcome> ReadAsync(HttpResponseMessage response, string reference, CancellationToken ct) =>
        response.IsSuccessStatusCode ? Map(await response.Content.ReadAsStringAsync(ct), reference) : Unknown;

    private static Outcome Map(string payload, string? expected)
    {
        try
        {
            var reply = JsonSerializer.Deserialize<Reply>(payload, Json);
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

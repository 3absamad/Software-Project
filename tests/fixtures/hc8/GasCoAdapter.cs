using System.Text.Json;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.GasCo;

[ResponseAdapter("GasCo")]
public sealed class GasCoAdapter(IHttpClientFactory clients) : IBillerTransport, IPaymentResponseAdapter
{
    private sealed record Invoice(string MeterCode, decimal? Balance);
    private sealed record Reply(string Id, string State, string? Token, string? Reason);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Outcome Unknown = new(BillerOutcome.Inconclusive, null, "Unverified GasCo response.");

    public async Task<decimal> InquireAsync(string subscriber, decimal? amount, CancellationToken ct)
    {
        using var client = clients.CreateClient("GasCo");
        var bill = await client.GetFromJsonAsync<Invoice>("meters/" + Uri.EscapeDataString(subscriber), ct);
        if (bill?.MeterCode != subscriber || bill?.Balance is not decimal due || due < 0)
            throw new InvalidDataException("Invalid GasCo invoice.");

        return due;
    }

    public async Task<Outcome> PayAsync(string reference, string subscriber, decimal principal, CancellationToken ct)
    {
        using var client = clients.CreateClient("GasCo");
        var body = new { id = reference, meterCode = subscriber, principal };
        using var reply = await client.PostAsJsonAsync("charges", body, ct);
        return await ReadAsync(reply, reference, ct);
    }

    public async Task<Outcome> QueryAsync(string reference, CancellationToken ct)
    {
        using var client = clients.CreateClient("GasCo");
        using var reply = await client.GetAsync("charges/" + Uri.EscapeDataString(reference), ct);
        return await ReadAsync(reply, reference, ct);
    }

    public Outcome MapPaymentResponse(string payload) => Map(payload, null);

    private static async Task<Outcome> ReadAsync(HttpResponseMessage reply, string reference, CancellationToken ct) =>
        reply.IsSuccessStatusCode ? Map(await reply.Content.ReadAsStringAsync(ct), reference) : Unknown;

    private static Outcome Map(string payload, string? expected)
    {
        try
        {
            var reply = JsonSerializer.Deserialize<Reply>(payload, Json);
            if (reply is null || string.IsNullOrWhiteSpace(reply.Id) || expected != null && reply.Id != expected)
                return Unknown;

            return reply.State switch
            {
                "paid" when !string.IsNullOrWhiteSpace(reply.Token) && reply.Reason is null =>
                    new Outcome(BillerOutcome.Confirmed, reply.Token, null),
                "declined" when reply.Token is null && !string.IsNullOrWhiteSpace(reply.Reason) =>
                    new Outcome(BillerOutcome.Refused, null, reply.Reason),
                _ => Unknown
            };
        }
        catch (JsonException)
        {
            return Unknown;
        }
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.TopUpNet;

[ResponseAdapter("TopUpNet")]
public sealed class TopUpNetAdapter(IHttpClientFactory clients) : IPaymentResponseAdapter, IBillerTransport
{
    private sealed record QuoteResponse(string Phone, decimal? Amount);
    private sealed record Reply(string Reference, string Status,
        [property: JsonPropertyName("callback_reference")] string? CallbackReference);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Outcome Unknown = new(BillerOutcome.Inconclusive, null, "Unrecognized TopUpNet response.");

    public async Task<decimal> InquireAsync(string subscriber, decimal? amount, CancellationToken ct)
    {
        if (amount is null or <= 0)
            throw new ArgumentException("A top-up amount is required.");

        using var client = clients.CreateClient("TopUpNet");
        using var response = await client.PostAsJsonAsync("inquiries", new { phone = subscriber, amount }, ct);
        response.EnsureSuccessStatusCode();
        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>(ct);
        if (quote is null || quote.Phone != subscriber || quote.Amount != amount)
            throw new InvalidDataException("Invalid TopUpNet quote.");

        return amount.Value;
    }

    public async Task<Outcome> PayAsync(string reference, string subscriber, decimal principal, CancellationToken ct)
    {
        using var client = clients.CreateClient("TopUpNet");
        using var response = await client.PostAsJsonAsync("payments", new { reference, phone = subscriber, amount = principal }, ct);
        return await ReadAsync(response, reference, ct);
    }

    public async Task<Outcome> QueryAsync(string reference, CancellationToken ct)
    {
        using var client = clients.CreateClient("TopUpNet");
        using var response = await client.GetAsync($"payments?reference={Uri.EscapeDataString(reference)}", ct);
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
            if (reply is null || string.IsNullOrWhiteSpace(reply.Reference) || string.IsNullOrWhiteSpace(reply.CallbackReference)
                || expected is not null && reply.Reference != expected)
                return Unknown;

            return reply.Status switch
            {
                "accepted" => new Outcome(BillerOutcome.Accepted, reply.CallbackReference, null),
                "success" => new Outcome(BillerOutcome.Confirmed, reply.CallbackReference, null),
                "failed" => new Outcome(BillerOutcome.Refused, reply.CallbackReference, "Mobile top-up failed."),
                _ => Unknown
            };
        }
        catch (JsonException)
        {
            return Unknown;
        }
    }
}

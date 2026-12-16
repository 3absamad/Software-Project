using System.Globalization;
using System.Text;
using System.Xml.Linq;
using PayLink.Contracts;
using static PayLink.Modules.Billers.Integration.AquaCo.AquaCoPaymentResponse;

namespace PayLink.Modules.Billers.Integration.AquaCo;

[ResponseAdapter("AquaCo")]
public sealed class AquaCoAdapter(IHttpClientFactory? clients = null) : IPaymentResponseAdapter, IBillerTransport
{
    private static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly Outcome Unknown = new(BillerOutcome.Inconclusive, null, "Unrecognized AquaCo response.");

    public async Task<decimal> InquireAsync(string subscriber, decimal? amount, CancellationToken ct)
    {
        var payload = await PostAsync(new XElement(Water + "Inquire", new XElement(Water + "Invoice", subscriber)), ct);
        var body = ReadBody(payload, "InquiryResponse");
        if (body is null || body.Element(Water + "Invoice")?.Value != subscriber
            || !decimal.TryParse(body.Element(Water + "Due")?.Value, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var due))
            throw new InvalidDataException("Invalid AquaCo invoice.");

        return due;
    }

    public async Task<Outcome> PayAsync(string reference, string subscriber, decimal principal, CancellationToken ct)
    {
        var request = new XElement(Water + "Pay", new XElement(Water + "Reference", reference),
            new XElement(Water + "Invoice", subscriber), new XElement(Water + "Amount", principal));
        return Map(await PostAsync(request, ct), reference);
    }

    public async Task<Outcome> QueryAsync(string reference, CancellationToken ct)
    {
        var request = new XElement(Water + "Query", new XElement(Water + "Reference", reference));
        return Map(await PostAsync(request, ct), reference);
    }

    private async Task<string> PostAsync(XElement operation, CancellationToken ct)
    {
        var envelope = new XElement(Soap + "Envelope", new XElement(Soap + "Body", operation));
        using var client = clients?.CreateClient("AquaCo") ?? throw new InvalidOperationException("Missing HTTP client.");
        using var content = new StringContent(envelope.ToString(), Encoding.UTF8, "text/xml");
        using var response = await client.PostAsync("soap", content, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    public Outcome MapPaymentResponse(string payload) => Map(payload, null);

    private static Outcome Map(string payload, string? expected)
    {
        var response = Parse(payload);
        if (response is null || expected is not null && response.Reference != expected)
            return Unknown;

        if (response is { Status: "CONFIRMED", Confirmation: not null, ErrorCode: null, Reference: not null })
            return new Outcome(BillerOutcome.Confirmed, response.Confirmation, null);

        if (response is not { Status: "REJECTED", Confirmation: null })
            return Unknown;

        var reason = response.Reason ?? response.ErrorCode ?? "AquaCo rejected the payment.";
        return new Outcome(BillerOutcome.Refused, null, reason);
    }
}

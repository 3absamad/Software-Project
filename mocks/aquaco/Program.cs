using System.Xml;
using System.Xml.Linq;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/";
XNamespace water = "urn:paylink:aquaco:v1";
var latency = Math.Clamp(builder.Configuration.GetValue("DelayMs", 2000), 2000, 4000);
var adjusted = builder.Configuration["AdjustedInvoice"];
var payments = new Dictionary<string, (string Invoice, decimal Amount, XElement Reply)>();
var balances = new Dictionary<string, decimal>();
var gate = new object();

IResult Xml(XElement body) => Results.Text(
    new XElement(soap + "Envelope", new XElement(soap + "Body", body)).ToString(), "text/xml");
decimal Due(string invoice) => balances.GetValueOrDefault(invoice, 350m);
XElement Value(string name, object value) => new(water + name, value);

app.MapGet("/health", () => Results.Ok(new { status = "up" }));
app.MapPost("/soap", async Task<IResult> (HttpRequest request, CancellationToken ct) =>
{
    XElement envelope;
    try
    {
        var settings = new XmlReaderSettings
        {
            Async = true,
            DtdProcessing = DtdProcessing.Prohibit,
            MaxCharactersInDocument = 65536
        };
        using var reader = XmlReader.Create(request.Body, settings);
        envelope = await XElement.LoadAsync(reader, LoadOptions.None, ct);
    }
    catch (XmlException)
    {
        return Results.BadRequest();
    }

    if (envelope.Name != soap + "Envelope" || envelope.Elements(soap + "Body").ToArray() is not [var body]
        || body.Elements().ToArray() is not [var op] || op.Name.Namespace != water
        || op.Elements().Any(e => e.HasElements) || op.Elements().GroupBy(e => e.Name).Any(g => g.Count() > 1))
        return Results.BadRequest();

    var reference = op.Element(water + "Reference")?.Value;
    var invoice = op.Element(water + "Invoice")?.Value;
    await Task.Delay(latency, ct);
    lock (gate)
    {
        if (op.Name == water + "Query")
            return reference != null && payments.TryGetValue(reference, out var saved)
                ? Xml(saved.Reply) : Results.NotFound();

        if (string.IsNullOrWhiteSpace(invoice))
            return Results.BadRequest();

        if (op.Name == water + "Inquire")
        {
            var due = Due(invoice);
            // A local-only scenario simulates a partial settlement after the quote.
            if (invoice == adjusted && !balances.ContainsKey(invoice))
                balances[invoice] = 300m;

            return Xml(new XElement(water + "InquiryResponse", Value("Invoice", invoice), Value("Due", due)));
        }

        if (op.Name != water + "Pay" || string.IsNullOrWhiteSpace(reference)
            || !decimal.TryParse(op.Element(water + "Amount")?.Value, System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var amount)
            || amount <= 0 || amount != decimal.Round(amount, 2))
            return Results.BadRequest();

        if (payments.TryGetValue(reference, out var original))
            return original.Invoice == invoice && original.Amount == amount ? Xml(original.Reply) : Results.Conflict();

        var result = new XElement(water + "PaymentResponse", Value("Reference", reference));
        if (amount > Due(invoice))
        {
            result.Add(Value("Status", "REJECTED"), Value("ErrorCode", "OVERPAYMENT"),
                Value("Reason", "Payment exceeds the outstanding balance."));
        }
        else
        {
            balances[invoice] = Due(invoice) - amount;
            result.Add(Value("Status", "CONFIRMED"), Value("Confirmation", $"AQ-{Guid.NewGuid():N}"));
        }

        payments.Add(reference, (invoice, amount, result));
        return Xml(result);
    }
});

app.Run();

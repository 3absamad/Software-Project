var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var delay = builder.Configuration.GetValue<int>("PaymentDelaySeconds");
var payments = new Dictionary<string, Payment>(StringComparer.Ordinal);
var settled = new HashSet<string>(StringComparer.Ordinal);
var gate = new object();

bool Valid(string? meter) => meter is { Length: 10 } && meter.All(char.IsAsciiDigit) && meter != "9999999999";

app.MapGet("/health", () => Results.Ok(new { status = "up" }));
app.MapGet("/v1/inquiries/{meter}", IResult (string meter) =>
{
    if (!Valid(meter))
        return Results.NotFound();

    lock (gate)
    {
        var amount = meter == "0000000000" || settled.Contains(meter) ? 0m : 350m;
        return Results.Ok(new { meter, amount });
    }
});

app.MapPost("/v1/payments", async Task<IResult> (Request request) =>
{
    if (string.IsNullOrWhiteSpace(request.Reference) || !Valid(request.Meter))
        return Results.BadRequest();

    Payment payment;
    lock (gate)
    {
        if (payments.TryGetValue(request.Reference, out var prior))
            return prior.Request == request ? Results.Ok(prior.Reply) : Results.Conflict();

        var paid = request.Amount == 350m && request.Meter != "0000000000" && settled.Add(request.Meter);
        var reply = paid
            ? new Reply(request.Reference, "confirmed", $"EC-{Guid.NewGuid():N}", null)
            : new Reply(request.Reference, "refused", null, "Incorrect amount or bill already paid.");
        payment = new Payment(request, reply);
        payments.Add(request.Reference, payment);
    }

    // The payment survives a lost response. Only the mock can enable this scenario.
    if (delay > 0)
        await Task.Delay(TimeSpan.FromSeconds(delay));
    return Results.Ok(payment.Reply);
});

app.MapGet("/v1/payments", IResult (string reference) =>
{
    lock (gate)
        return payments.TryGetValue(reference, out var payment) ? Results.Ok(payment.Reply) : Results.NotFound();
});

app.Run();

record Request(string Reference, string Meter, decimal Amount);
record Reply(string Reference, string Status, string? Confirmation, string? Reason);
record Payment(Request Request, Reply Reply);

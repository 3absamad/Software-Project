using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 8192);
var app = builder.Build();
var key = builder.Configuration["SigningKey"];
var onlyV2 = builder.Configuration.GetValue<bool>("OnlyV2");
if (onlyV2 && string.IsNullOrWhiteSpace(key))
    throw new InvalidOperationException("SigningKey is required for v2.");

app.Use(async (context, next) =>
{
    var request = context.Request;
    if (onlyV2 && request.Path.StartsWithSegments("/v1"))
    {
        context.Response.StatusCode = 404;
        return;
    }
    if (request.Path.StartsWithSegments("/v2"))
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            context.Response.StatusCode = 503;
            return;
        }
        var signature = request.Headers["X-ElectroCo-Signature"].ToString();
        request.EnableBuffering();
        using var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(key));
        mac.AppendData(Encoding.UTF8.GetBytes($"{request.Method}\n{request.Path}{request.QueryString}\n"));
        using var bytes = new MemoryStream();
        await request.Body.CopyToAsync(bytes, context.RequestAborted);
        request.Body.Position = 0;
        mac.AppendData(bytes.ToArray());
        if (signature.Length != 64 || !signature.All(char.IsAsciiHexDigit)
            || !CryptographicOperations.FixedTimeEquals(mac.GetHashAndReset(), Convert.FromHexString(signature)))
        {
            context.Response.StatusCode = 401;
            return;
        }
    }

    await next(context);
});

var delay = builder.Configuration.GetValue<int>("PaymentDelaySeconds");
var payments = new Dictionary<string, Payment>(StringComparer.Ordinal);
var settled = new HashSet<string>(StringComparer.Ordinal);
var gate = new object();

bool Valid(string? meter) => meter is { Length: 10 } && meter.All(char.IsAsciiDigit) && meter != "9999999999";

app.MapGet("/health", () => Results.Ok(new { status = "up" }));
app.MapGet("/v1/inquiries/{meter}", (string meter) => Inquire(meter, false));
app.MapPost("/v2/inquiries", (MeterInput input) => Inquire(input.MeterId, true));
app.MapPost("/v1/payments", (Request request) => Pay(request, false));
app.MapPost("/v2/payments", async Task<IResult> (V2Request input) =>
{
    if (input.AmountPiasters <= 0)
        return Results.BadRequest();

    return await Pay(new Request(input.PaymentRef, input.MeterId, input.AmountPiasters / 100m), true);
});
app.MapGet("/v1/payments", (string reference) => Query(reference, false));
app.MapPost("/v2/status", (StatusInput input) => Query(input.PaymentRef, true));
app.Run();

IResult Inquire(string meter, bool v2)
{
    if (!Valid(meter))
        return Results.NotFound();

    lock (gate)
    {
        var amount = meter == "0000000000" || settled.Contains(meter) ? 0m : 350m;
        return v2 ? Results.Ok(new { meterId = meter, duePiasters = checked((long)(amount * 100m)) })
            : Results.Ok(new { meter, amount });
    }
}

async Task<IResult> Pay(Request request, bool v2)
{
    if (string.IsNullOrWhiteSpace(request.Reference) || !Valid(request.Meter))
        return Results.BadRequest();

    Payment payment;
    lock (gate)
    {
        if (payments.TryGetValue(request.Reference, out var prior))
            return prior.Request == request ? Format(prior.Reply, v2) : Results.Conflict();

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
    return Format(payment.Reply, v2);
}

IResult Query(string reference, bool v2)
{
    if (string.IsNullOrWhiteSpace(reference))
        return Results.BadRequest();

    lock (gate)
        return payments.TryGetValue(reference, out var payment) ? Format(payment.Reply, v2) : Results.NotFound();
}

static IResult Format(Reply reply, bool v2) => v2
    ? Results.Ok(new { paymentRef = reply.Reference, result = reply.Status, receiptId = reply.Confirmation, error = reply.Reason })
    : Results.Ok(reply);

record MeterInput(string MeterId);
record StatusInput(string PaymentRef);
record V2Request(string PaymentRef, string MeterId, long AmountPiasters);

record Request(string Reference, string Meter, decimal Amount);
record Reply(string Reference, string Status, string? Confirmation, string? Reason);
record Payment(Request Request, Reply Reply);

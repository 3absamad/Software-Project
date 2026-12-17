using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var config = builder.Configuration;
var secret = config["CallbackSecret"];
if (string.IsNullOrWhiteSpace(secret))
    throw new InvalidOperationException("Supply CallbackSecret through the mock environment.");

var callback = new Uri(config["CallbackUrl"] ?? "http://api:8080/api/v1/callbacks/topupnet");
var delay = TimeSpan.FromSeconds(config.GetValue("CallbackDelaySeconds", 60));
var duplicate = config.GetValue("DuplicateCallback", false);
var failed = config.GetValue("FailCallback", false);
var orders = new Dictionary<string, TopUp>();
var queue = Channel.CreateUnbounded<TopUp>();
var gate = new object();
using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
var stopped = app.Lifetime.ApplicationStopping;

app.MapGet("/health", () => Results.Ok(new { status = "up" }));
app.MapPost("/inquiries", IResult (Inquiry input) => Valid(input.Phone, input.Amount)
    ? Results.Ok(new { input.Phone, input.Amount }) : Results.BadRequest());

app.MapPost("/payments", IResult (Request request) =>
{
    if (!Valid(request.Phone, request.Amount) || string.IsNullOrWhiteSpace(request.Reference))
        return Results.BadRequest();

    lock (gate)
    {
        if (orders.TryGetValue(request.Reference, out var prior))
            return prior.Request == request ? Results.Accepted(value: prior.Reply()) : Results.Conflict();

        var order = new TopUp(request, $"TN-{Guid.NewGuid():N}");
        orders.Add(request.Reference, order);
        queue.Writer.TryWrite(order);
        return Results.Accepted(value: order.Reply());
    }
});

app.MapGet("/payments", IResult (string reference) =>
{
    lock (gate)
        return orders.TryGetValue(reference, out var order) ? Results.Ok(order.Reply()) : Results.NotFound();
});

async Task Deliver(TopUp order)
{
    await Task.Delay(delay, stopped);
    lock (gate)
        order.Status = failed ? "failed" : "success";

    var payload = new
    {
        paylink_reference = order.Request.Reference,
        callback_reference = order.Id,
        status = order.Status
    };
    var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload);
    var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), bytes));
    for (var copy = 0; copy < (duplicate ? 2 : 1); copy++)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, callback);
                message.Content = new ByteArrayContent(bytes);
                message.Content.Headers.ContentType = new("application/json");
                message.Headers.Add("X-TopUpNet-Signature", signature);
                using var result = await client.SendAsync(message, stopped);
                if (result.IsSuccessStatusCode)
                    break;

                app.Logger.LogWarning("Callback returned {Code}", result.StatusCode);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                app.Logger.LogWarning("Callback transport unavailable");
            }
            await Task.Delay(TimeSpan.FromSeconds(1 << attempt), stopped);
        }
    }
}

var worker = Parallel.ForEachAsync(queue.Reader.ReadAllAsync(stopped),
    new ParallelOptions { MaxDegreeOfParallelism = 128, CancellationToken = stopped },
    async (order, _) => await Deliver(order));
await app.RunAsync();
try
{
    await worker;
}
catch (OperationCanceledException) when (stopped.IsCancellationRequested)
{
    // Normal server shutdown.
}

static bool Valid(string? phone, decimal amount) =>
    phone is { Length: 11 } && phone.All(char.IsAsciiDigit) && amount > 0 && decimal.Round(amount, 2) == amount;

record Inquiry(string Phone, decimal Amount);
record Request(string Reference, string Phone, decimal Amount);
record TopUp(Request Request, string Id)
{
    public string Status { get; set; } = "accepted";
    public object Reply() => new { Request.Reference, callback_reference = Id, status = Status };
}

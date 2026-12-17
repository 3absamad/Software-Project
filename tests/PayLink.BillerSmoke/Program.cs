using System.Diagnostics;
using System.Security.Cryptography;
using PayLink.Contracts;
using PayLink.Modules;
using PayLink.Modules.Billers.Integration;
using PayLink.Modules.Billers.Integration.TopUpNet;

// Test-only host. Use the actual adapters, provider HTTP endpoints and callback controller.
// The payment resolver and inbox are isolated doubles. No real wallets or database are used.
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.UseUrls("http://127.0.0.1:0");
var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
builder.Configuration["Billers:TopUpNet:CallbackSecret"] = secret;
builder.Services.AddControllers().AddApplicationPart(typeof(TopUpCallbackController).Assembly);
builder.Services.AddAuthorization();
builder.Configuration["Billers:Adapters:AquaCo"] = "AquaCo";
builder.Configuration["Billers:Adapters:TopUpNet"] = "TopUpNet";
builder.Configuration["Billers:Adapters:ElectroCo"] = "ElectroCo";
var signingKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
builder.Configuration["Billers:ElectroCo:SigningKey"] = signingKey;
var scenario = Environment.GetEnvironmentVariable("M3_ELECTRO_CHECK");
builder.Services.AddBillers(builder.Configuration);
if (scenario is "1" or "2")
{
    builder.Configuration["Billers:ElectroCo:Version"] = scenario;
    builder.Services.AddHttpClient("ElectroCo").AddHttpMessageHandler(() => new WireCheck(scenario));
}
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<PayLink.Data.PayLinkDbContext>();
var test = new TestPayments();
builder.Services.AddSingleton<IPayments>(test);
builder.Services.AddSingleton<ICallbackInbox>(test);
await using var app = builder.Build();
app.MapControllers();
await app.StartAsync();
using var power = await Start("ElectroCo", new()
{
    ["PaymentDelaySeconds"] = "0",
    ["SigningKey"] = signingKey,
    ["OnlyV2"] = scenario == "2" ? "true" : "false"
});
builder.Configuration["Billers:ElectroCo:BaseUrl"] = power.Url;
if (scenario is "1" or "2")
{
    using var isolated = app.Services.CreateScope();
    var transport = isolated.ServiceProvider.GetRequiredKeyedService<IBillerTransport>("ElectroCo");
    await ElectroContract.Run(transport, power.Url, signingKey, scenario);
    await app.StopAsync();
    return;
}
using var water = await Start("AquaCo", new() { ["AdjustedInvoice"] = "W-ADJUST" });
using var mobile = await Start("TopUpNet", new()
{
    ["CallbackSecret"] = secret,
    ["CallbackUrl"] = app.Urls.Single() + "/api/v1/callbacks/topupnet",
    ["CallbackDelaySeconds"] = "1",
    ["DuplicateCallback"] = "true",
    ["FailCallback"] = "false"
});
builder.Configuration["Billers:AquaCo:BaseUrl"] = water.Url;
builder.Configuration["Billers:TopUpNet:BaseUrl"] = mobile.Url;
using var scope = app.Services.CreateScope();
var electro = scope.ServiceProvider.GetRequiredKeyedService<IBillerTransport>("ElectroCo");
var aqua = scope.ServiceProvider.GetRequiredKeyedService<IBillerTransport>("AquaCo");
var top = scope.ServiceProvider.GetRequiredKeyedService<IBillerTransport>("TopUpNet");
using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
var ct = deadline.Token;

Check(await aqua.InquireAsync("W-ADJUST", null, ct) == 350, "water inquiry");
var rejected = await aqua.PayAsync("A-1", "W-ADJUST", 350, ct);
Check(rejected.Status == BillerOutcome.Refused && rejected.Reason?.Contains("exceeds") == true, "overpayment");
Check(await aqua.QueryAsync("A-1", ct) == rejected, "refusal lookup");
var paid = await aqua.PayAsync("A-2", "W&2", 350, ct);
Check(paid.Status == BillerOutcome.Confirmed, "water confirmation");
Check(await aqua.PayAsync("A-2", "W&2", 350, ct) == paid, "same water receipt on replay");

water.Dispose();
try
{
    await aqua.QueryAsync("A-1", ct);
    throw new InvalidOperationException("Water outage did not occur.");
}
catch (HttpRequestException)
{
    Console.WriteLine("PASS water outage");
}

Check(await electro.InquireAsync("1234567890", null, ct) == 350m, "electricity inquiry");
var electricity = await electro.PayAsync("E-1", "1234567890", 350m, ct);
Check(electricity.Status == BillerOutcome.Confirmed, "electricity payment during water outage");
Check(await electro.QueryAsync("E-1", ct) == electricity, "electricity receipt lookup");
Check(await top.InquireAsync("01000000000", 35m, ct) == 35m, "mobile inquiry during water outage");
var sent = await top.PayAsync("T-1", "01000000000", 35m, ct);
Check(sent.Status == BillerOutcome.Accepted, "async acceptance");
await test.Delivered.Task.WaitAsync(ct);
Check(test.Calls == 1 && test.Receipts == 2, "two signed callbacks, one resolver call (test inbox)");
var final = await top.QueryAsync("T-1", ct);
Check(final.Status == BillerOutcome.Confirmed && final.ExternalReference == sent.ExternalReference, "mobile status");
await app.StopAsync();

static void Check(bool valid, string step)
{
    if (!valid)
        throw new InvalidOperationException(step);
    Console.WriteLine($"PASS {step}");
}

static async Task<Mock> Start(string name, Dictionary<string, string> options)
{
    var info = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, UseShellExecute = false };
    info.ArgumentList.Add($"mocks/{name.ToLowerInvariant()}/bin/Release/net8.0/{name}.Mock.dll");
    info.ArgumentList.Add("--urls");
    info.ArgumentList.Add("http://127.0.0.1:0");
    info.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
    foreach (var entry in options)
        info.Environment[entry.Key] = entry.Value;

    var process = Process.Start(info)!;
    try
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (await process.StandardOutput.ReadLineAsync(timeout.Token) is string line)
        {
            const string marker = "Now listening on: ";
            var offset = line.IndexOf(marker, StringComparison.Ordinal);
            if (offset < 0)
                continue;

            var url = line[(offset + marker.Length)..].Trim() + "/";
            _ = process.StandardOutput.ReadToEndAsync();
            using var client = new HttpClient();
            using var response = await client.GetAsync(url + "health", timeout.Token);
            response.EnsureSuccessStatusCode();
            return new Mock(process, url);
        }
        throw new InvalidOperationException($"Failed to start {name}.");
    }
    catch
    {
        if (!process.HasExited)
            process.Kill();
        process.Dispose();
        throw;
    }
}

sealed class Mock(Process process, string url) : IDisposable
{
    private bool disposed;
    public string Url => url;

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (!process.HasExited)
            process.Kill();
        process.WaitForExit();
        process.Dispose();
    }
}

sealed class TestPayments : IPayments, ICallbackInbox
{
    private readonly Order order = new(Guid.NewGuid(), "T-1", Guid.NewGuid(), null, "TopUpNet", "mobile",
        "01000000000", new Quote(35, 1, 0));
    private TopUpCallback? receipt;
    public TaskCompletionSource Delivered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int Calls { get; private set; }
    public int Receipts { get; private set; }

    public async Task<Delivery> ProcessAsync(TopUpCallback message, Guid id, Func<Task<bool>> apply, CancellationToken ct)
    {
        Receipts++;
        if (receipt == message)
        {
            Delivered.TrySetResult();
            return Delivery.Duplicate;
        }

        if (!await apply())
            return Delivery.Retry;
        receipt = message;
        return Delivery.Applied;
    }

    public Task<PaymentView?> FindAsync(string reference, CancellationToken ct) =>
        Task.FromResult<PaymentView?>(new PaymentView(order, PaymentState.SentToBiller, DateTimeOffset.UtcNow, null));

    public Task<PaymentView?> ResolveAsync(string reference, Outcome outcome, string sourceId, CancellationToken ct)
    {
        Calls++;
        if (reference != order.Reference || outcome.Status != BillerOutcome.Confirmed)
            throw new InvalidOperationException("Unexpected callback.");
        return Task.FromResult<PaymentView?>(new PaymentView(order, PaymentState.Completed, DateTimeOffset.UtcNow, null));
    }

    public Task<IReadOnlyList<PaymentView>> ListAsync(string code, DateOnly day, CancellationToken ct) =>
        throw new NotSupportedException();
}

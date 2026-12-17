using System.Text.RegularExpressions;
using PayLink.Contracts;
using PayLink.Modules.Billers.Catalog;

namespace PayLink.Modules.Billers.Integration;

public interface IBillerTransport
{
    Task<decimal> InquireAsync(string subscriber, decimal? amount, CancellationToken ct);
    Task<Outcome> PayAsync(string reference, string subscriber, decimal principal, CancellationToken ct);
    Task<Outcome> QueryAsync(string reference, CancellationToken ct);
}

public sealed class BillerGateway(IBillerCatalog catalog, Func<string, IBillerTransport?> resolve) : IBillers
{
    public async Task<Bill> InquireAsync(Inquiry request, CancellationToken ct)
    {
        var service = await FindAsync(request.BillerCode, request.ServiceCode, ct);
        if (service is null)
            throw new InvalidOperationException("Biller or service temporarily unavailable.");
        if (!ValidSubscriber(service, request.Subscriber))
            throw new ArgumentException("Invalid subscriber identifier.");
        if (request.Amount is decimal amount && !InRange(service, amount))
            throw new ArgumentOutOfRangeException(nameof(request), "Amount outside the service limits.");

        var adapter = resolve(request.BillerCode)
            ?? throw new InvalidOperationException("Biller integration unavailable.");
        var due = await adapter.InquireAsync(request.Subscriber, request.Amount, ct);
        // A settled invoice is a valid inquiry, but cannot be submitted for payment.
        if (due != 0 && !InRange(service, due))
            throw new InvalidDataException("Biller amount outside the service limits.");

        return new Bill(due, service.MinAmount, service.MaxAmount);
    }

    public async Task<Outcome> SendAsync(Order order, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(order.Reference))
            throw new ArgumentException("Payment reference required.");

        // Re-read the active catalog in case an administrator changed it after the quote.
        var service = await FindAsync(order.BillerCode, order.ServiceCode, ct);
        if (service is null)
            return new Outcome(BillerOutcome.Refused, null, "Biller or service temporarily unavailable.");
        if (!ValidSubscriber(service, order.Subscriber) || !InRange(service, order.Price.Amount))
            return new Outcome(BillerOutcome.Refused, null, "Invalid subscriber or amount.");

        var adapter = resolve(order.BillerCode);
        if (adapter is null)
            return new Outcome(BillerOutcome.Refused, null, "Biller integration unavailable.");

        return await ObserveAsync(() => adapter.PayAsync(order.Reference, order.Subscriber, order.Price.Amount, ct), ct);
    }

    public Task<Outcome> QueryAsync(string billerCode, string reference, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // Disabling new payments must never prevent checking an existing payment.
        if (string.IsNullOrWhiteSpace(reference) || resolve(billerCode) is not { } adapter)
            return Task.FromResult(new Outcome(BillerOutcome.Inconclusive, null, "Status unavailable."));

        return ObserveAsync(() => adapter.QueryAsync(reference, ct), ct);
    }

    private async Task<ServiceInfo?> FindAsync(string billerCode, string serviceCode, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var biller = await catalog.FindAsync(billerCode, ct);
        return biller?.Code == billerCode ? biller?.Services.SingleOrDefault(s => s.Code == serviceCode) : null;
    }

    private static bool InRange(ServiceInfo service, decimal value) =>
        value > 0 && value >= service.MinAmount && value <= service.MaxAmount && decimal.Round(value, 2) == value;

    private static bool ValidSubscriber(ServiceInfo service, string subscriber)
    {
        if (string.IsNullOrWhiteSpace(subscriber) || service.Fields.Count == 0)
            return false;

        // The shared Inquiry contract carries one identifier, including any leading zeroes.
        var required = service.Fields.Where(f => f.IsRequired).ToArray();
        if (required.Length > 1 || (required.Length == 0 && service.Fields.Count != 1))
            return false;
        var field = required.FirstOrDefault() ?? service.Fields[0];
        if (field.ValidationRegex is not { } pattern)
            return true;

        try
        {
            var match = Regex.Match(subscriber, pattern, RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(100));
            return match.Success && match.Index == 0 && match.Length == subscriber.Length;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static async Task<Outcome> ObserveAsync(Func<Task<Outcome>> call, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return await call();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TimeoutException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return new Outcome(BillerOutcome.Inconclusive, null, "No definitive biller response.");
        }
    }
}

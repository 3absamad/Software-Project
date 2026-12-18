using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Modules.Checkout.Payments;

public sealed record CreateInquiryRequest(
    string BillerCode,
    string ServiceCode,
    string Subscriber,
    decimal? Amount = null,
    Guid? CustomerAccountId = null);

public sealed record CreateInquiryResponse(
    Guid InquiryId,
    decimal Amount,
    decimal Fee,
    decimal Total);

public sealed class InquiryService(
    ICheckoutStore store,
    IPricing pricing,
    TimeProvider clock,
    IOptions<Pricing.CheckoutPricingOptions> options,
    IBillers? billers = null)
{
    private readonly Pricing.CheckoutPricingOptions _options = options.Value;

    public async Task<CreateInquiryResponse> CreateAsync(
        Guid callerAccountId,
        bool isAgent,
        CreateInquiryRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (billers is null)
        {
            throw new InvalidOperationException("Biller gateway is unavailable.");
        }

        if (string.IsNullOrWhiteSpace(request.BillerCode)
            || string.IsNullOrWhiteSpace(request.ServiceCode)
            || string.IsNullOrWhiteSpace(request.Subscriber))
        {
            throw new ArgumentException("BillerCode, ServiceCode, and Subscriber are required.");
        }

        if (!isAgent && request.CustomerAccountId.HasValue && request.CustomerAccountId.Value != callerAccountId)
        {
            throw new UnauthorizedAccessException("Customers can only create inquiries for their own account.");
        }

        var customerAccountId = isAgent && request.CustomerAccountId.HasValue
            ? request.CustomerAccountId.Value
            : callerAccountId;

        Guid? agentAccountId = isAgent && request.CustomerAccountId.HasValue && request.CustomerAccountId.Value != callerAccountId
            ? callerAccountId
            : null;

        var billerCode = request.BillerCode.Trim();
        var serviceCode = request.ServiceCode.Trim();
        var subscriber = request.Subscriber.Trim();

        var inquiry = new Inquiry(billerCode, serviceCode, subscriber, request.Amount);
        var bill = await billers.InquireAsync(inquiry, ct);

        if (bill.Amount < 0m)
        {
            throw new InvalidDataException("Biller returned a negative bill amount.");
        }

        var quote = bill.Amount == 0m
            ? new Quote(0m, 0m, 0m)
            : await pricing.QuoteAsync(inquiry, bill.Amount, agentAccountId, ct);

        var now = clock.GetUtcNow();
        var entity = new BillInquiry
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccountId,
            AgentAccountId = agentAccountId,
            BillerCode = billerCode,
            ServiceCode = serviceCode,
            Subscriber = subscriber,
            Amount = quote.Amount,
            Fee = quote.Fee,
            Commission = quote.Commission,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_options.InquiryTtlMinutes)
        };

        await store.AddInquiryAsync(entity, ct);
        return new CreateInquiryResponse(entity.Id, entity.Amount, entity.Fee, entity.Total);
    }
}

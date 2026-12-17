using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Checkout.Controllers;
using PayLink.Modules.Checkout.Payments;
using PayLink.Modules.Checkout.Pricing;
using PayLink.Tests.Checkout.Fakes;

namespace PayLink.Tests.Checkout;

public sealed class CheckoutControllerTests
{
    private readonly InMemoryPricingStore _pricingStore = new();
    private readonly InMemoryCheckoutStore _checkoutStore = new();
    private readonly FakeWallet _wallet = new();
    private readonly FakeBillers _billers = new();
    private readonly FakeEventOutbox _outbox = new();
    private readonly FakeAudit _audit = new();
    private readonly TestTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.Zero));

    private (InquiriesController Inquiries, PaymentsController Payments, PricingAdminController Admin) CreateControllers(
        Guid userId,
        string role)
    {
        var options = Options.Create(new CheckoutPricingOptions());
        var resolver = new FeeStrategyResolver([new FixedFeeStrategy(), new PercentageFeeStrategy(), new TieredFeeStrategy()]);
        var pricing = new PricingService(_pricingStore, resolver, _clock, options, _audit);
        var inquiryService = new InquiryService(_checkoutStore, pricing, _clock, options, _billers);
        var orchestrator = new PaymentOrchestrator(
            _checkoutStore,
            new PaymentStateMachine(),
            _clock,
            options,
            NullLogger<PaymentOrchestrator>.Instance,
            _wallet,
            _billers,
            _outbox,
            _audit);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], "TestAuth"));
        var context = new ControllerContext { HttpContext = new DefaultHttpContext { User = principal } };

        return (
            new InquiriesController(inquiryService) { ControllerContext = context },
            new PaymentsController(orchestrator) { ControllerContext = context },
            new PricingAdminController(pricing) { ControllerContext = context });
    }

    [Fact]
    public async Task End_to_end_controller_flow_enforces_ownership_and_returns_expected_status_codes()
    {
        var customerId = Guid.NewGuid();
        var otherCustomerId = Guid.NewGuid();
        var supportId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        _wallet.Seed(customerId, 500.00m);

        var (inquiries, payments, _) = CreateControllers(customerId, "Customer");
        var inquiryAction = Assert.IsType<OkObjectResult>(
            await inquiries.Create(new CreateInquiryRequest("ElectroCo", "electricity", "1234567890"), CancellationToken.None));
        var quote = Assert.IsType<CreateInquiryResponse>(inquiryAction.Value);

        var payAction = Assert.IsType<ObjectResult>(
            await payments.Pay(new CreatePaymentRequest(quote.InquiryId), Guid.NewGuid().ToString(), CancellationToken.None));
        Assert.Equal(200, payAction.StatusCode);
        var paid = Assert.IsType<PaymentApiResponse>(payAction.Value);
        Assert.Equal(PaymentState.Completed, paid.State);

        // Other customer cannot view status.
        var (_, otherPayments, _) = CreateControllers(otherCustomerId, "Customer");
        var forbidden = Assert.IsType<ObjectResult>(await otherPayments.GetStatus(paid.Reference, CancellationToken.None));
        Assert.Equal(403, forbidden.StatusCode);

        // Support can view history.
        var (_, supportPayments, _) = CreateControllers(supportId, "Support");
        var historyResult = Assert.IsType<OkObjectResult>(await supportPayments.GetSupportHistory(paid.Reference, CancellationToken.None));
        var history = Assert.IsType<PaymentHistoryDto>(historyResult.Value);
        Assert.Equal(paid.Reference, history.Reference);
        Assert.Equal(4, history.History.Count);

        // Admin updates fee rule.
        var (_, _, adminController) = CreateControllers(adminId, "Admin");
        var feeResult = Assert.IsType<OkObjectResult>(await adminController.UpdateFeeRule(
            "electricity",
            new UpdateFeeRuleRequest(FeeRuleType.Fixed, 3.50m, 0m, 0m, 0m, 0m, 0m, "Tariff update"),
            CancellationToken.None));
        var updatedRule = Assert.IsType<FeeRule>(feeResult.Value);
        Assert.Equal(3.50m, updatedRule.FixedAmount);
    }

    [Fact]
    public void Support_and_admin_endpoints_enforce_strict_role_attributes()
    {
        var historyMethod = typeof(PaymentsController).GetMethod(nameof(PaymentsController.GetSupportHistory))!;
        var historyAuth = historyMethod.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();
        Assert.Equal("Support", historyAuth.Roles);

        var adminAuth = typeof(PricingAdminController).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();
        Assert.Equal("Admin", adminAuth.Roles);
    }
}

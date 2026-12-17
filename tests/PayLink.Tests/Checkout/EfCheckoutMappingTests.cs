using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Checkout.Payments;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Tests.Checkout;

public sealed class EfCheckoutMappingTests
{
    private static PayLinkDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseSqlServer("Server=localhost;Database=CheckoutModelOnly;Integrated Security=true")
            .Options);

    [Fact]
    public void Shared_context_discovers_all_checkout_tables_indexes_and_seeded_fee_rules()
    {
        using var db = CreateContext();
        var sql = db.Database.GenerateCreateScript();

        string[] tables =
        [
            "fee_rules",
            "promotions",
            "agent_commissions",
            "bill_inquiries",
            "payments",
            "payment_history",
            "idempotency_records",
            "payment_resolution_sources",
            "payment_retry_jobs"
        ];

        foreach (var table in tables)
        {
            Assert.Contains($"CREATE TABLE [{table}]", sql);
        }

        Assert.Contains("[Version] rowversion NOT NULL", sql);
        Assert.Contains("[TotalAmount] decimal(18,2) NOT NULL", sql);
        Assert.Contains("[CreatedAt] datetimeoffset NOT NULL", sql);
        Assert.Contains("ON [idempotency_records] ([AccountId], [IdempotencyKey])", sql);
        Assert.Contains("WHERE [PaymentId] IS NOT NULL", sql);
        Assert.Contains("WHERE [ConsumedByPaymentId] IS NOT NULL", sql);
        Assert.Contains("ON [payment_history] ([PaymentId], [SequenceNo])", sql);
        Assert.Contains("ON [payment_resolution_sources] ([PaymentId], [SourceId])", sql);

        var model = db.GetService<IDesignTimeModel>().Model;
        var seeds = model.FindEntityType(typeof(FeeRule))!.GetSeedData().ToList();
        Assert.Equal(4, seeds.Count);
        Assert.Contains(seeds, s => (string?)s["ServiceCode"] == "electricity" && (decimal)s["FixedAmount"]! == 2.50m);
        Assert.Contains(seeds, s => (string?)s["ServiceCode"] == "water" && (decimal)s["FixedAmount"]! == 2.50m);
        Assert.Contains(seeds, s => (string?)s["ServiceCode"] == "mobile" && (decimal)s["PercentageRate"]! == 0.0150m);
        Assert.Contains(seeds, s => (string?)s["ServiceCode"] == "internet" && (decimal)s["TieredThreshold"]! == 200.00m);
    }

    [Fact]
    public void Checkout_registration_wires_module_services_without_requiring_unavailable_external_modules()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<PayLinkDbContext>(o => o.UseSqlServer());
        services.AddCheckout(new ConfigurationBuilder().Build());

        using var root = services.BuildServiceProvider(validateScopes: true);
        using var scope = root.CreateScope();

        Assert.IsType<PricingService>(scope.ServiceProvider.GetRequiredService<IPricing>());
        Assert.IsType<PaymentOrchestrator>(scope.ServiceProvider.GetRequiredService<IPayments>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<InquiryService>());
    }
}

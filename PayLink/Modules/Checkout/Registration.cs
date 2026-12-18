using PayLink.Contracts;
using PayLink.Modules.Checkout.Payments;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Modules;

public static class CheckoutRegistration
{
    public static IServiceCollection AddCheckout(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CheckoutPricingOptions>(configuration.GetSection(CheckoutPricingOptions.SectionName));

        services.AddSingleton<IFeeCalculationStrategy, FixedFeeStrategy>();
        services.AddSingleton<IFeeCalculationStrategy, PercentageFeeStrategy>();
        services.AddSingleton<IFeeCalculationStrategy, TieredFeeStrategy>();
        services.AddSingleton<FeeStrategyResolver>();

        services.AddScoped<IPricingStore, EfPricingStore>();
        services.AddScoped<PricingService>();
        services.AddScoped<IPricing>(sp => sp.GetRequiredService<PricingService>());

        services.AddSingleton<PaymentStateMachine>();
        services.AddScoped<ICheckoutStore, EfCheckoutStore>();
        services.AddScoped<InquiryService>();
        services.AddScoped<PaymentOrchestrator>();
        services.AddScoped<IPayments>(sp => sp.GetRequiredService<PaymentOrchestrator>());

        if (configuration.GetValue<bool>("PayLink:Checkout:RetryWorkerEnabled"))
        {
            services.AddHostedService<PaymentRetryWorker>();
        }

        return services;
    }
}

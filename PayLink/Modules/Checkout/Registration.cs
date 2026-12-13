namespace PayLink.Modules;

public static class CheckoutRegistration
{
    public static IServiceCollection AddCheckout(this IServiceCollection services, IConfiguration configuration)
    {
        // Register only this module's implementations here.
        return services;
    }
}

namespace PayLink.Modules;

public static class BillersRegistration
{
    public static IServiceCollection AddBillers(this IServiceCollection services, IConfiguration configuration)
    {
        // Register only this module's implementations here.
        return services;
    }
}

namespace PayLink.Modules;

public static class AccountsRegistration
{
    public static IServiceCollection AddAccounts(this IServiceCollection services, IConfiguration configuration)
    {
        // Register only this module's implementations here.
        return services;
    }
}

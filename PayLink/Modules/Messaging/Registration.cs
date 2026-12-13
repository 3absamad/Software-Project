namespace PayLink.Modules;

public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        // Register only this module's implementations here.
        return services;
    }
}

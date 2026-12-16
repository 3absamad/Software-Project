namespace PayLink.Modules;

public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PayLink.Modules.Messaging.Notifications.NotificationRetryOptions>(
            configuration.GetSection("PayLink:Notifications"));
        services.AddScoped<PayLink.Modules.Messaging.Notifications.INotificationStore,
            PayLink.Modules.Messaging.Notifications.EfNotificationStore>();
        services.AddScoped<PayLink.Modules.Messaging.Notifications.NotificationDeliveryService>();
        services.AddScoped<PayLink.Modules.Messaging.Notifications.IPaymentEventConsumer,
            PayLink.Modules.Messaging.Notifications.PaymentNotificationHandler>();
        services.AddScoped<PayLink.Modules.Messaging.Notifications.INotificationRecipientResolver,
            PayLink.Modules.Messaging.Notifications.AccountIdNotificationRecipientResolver>();

        foreach (var channel in Enum.GetValues<PayLink.Modules.Messaging.Notifications.NotificationChannel>())
        {
            services.AddSingleton<PayLink.Modules.Messaging.Notifications.INotificationTransport>(provider =>
                new PayLink.Modules.Messaging.Notifications.SimulatedNotificationTransport(
                    channel,
                    provider.GetRequiredService<ILogger<PayLink.Modules.Messaging.Notifications.SimulatedNotificationTransport>>()));
        }

        return services;
    }
}


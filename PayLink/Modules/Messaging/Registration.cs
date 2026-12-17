using PayLink.Modules.Messaging.Notifications;
using PayLink.Modules.Messaging.Outbox;
using PayLink.Modules.Messaging.Reconciliation;

namespace PayLink.Modules;

public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<NotificationRetryOptions>(configuration.GetSection("PayLink:Notifications"));
        services.AddScoped<INotificationStore, EfNotificationStore>();
        services.AddScoped<NotificationDeliveryService>();
        services.AddScoped<IPaymentEventConsumer, PaymentNotificationHandler>();
        services.AddScoped<INotificationRecipientResolver, AccountIdNotificationRecipientResolver>();
        services.AddScoped<PayLink.Contracts.IEventOutbox, EfEventOutbox>();
        services.AddScoped<IReconciliationStore, EfReconciliationStore>();
        // Checkout registers IPayments before Messaging once the payment module is integrated.
        var hasPayments = services.Any(service => service.ServiceType == typeof(PayLink.Contracts.IPayments));
        if (hasPayments)
            services.AddScoped<IReconciliationService, ReconciliationService>();
        services.AddScoped<IPaymentEventConsumer, ReconciliationPaymentEventConsumer>();
        services.Configure<ReconciliationScheduleOptions>(configuration.GetSection("PayLink:Reconciliation"));

        if (hasPayments && configuration.GetValue<bool>("PayLink:Reconciliation:NightlyEnabled"))
            services.AddHostedService<NightlySettlementFileWorker>();
        if (configuration.GetValue<bool>("PayLink:Outbox:Enabled"))
        {
            if (configuration.GetValue<bool>("PayLink:Rabbit:Enabled"))
            {
                services.AddSingleton<RabbitPublisher>();
                services.AddHostedService<RabbitConsumer<PaymentNotificationHandler>>();
                services.AddHostedService<RabbitConsumer<ReconciliationPaymentEventConsumer>>();
            }
            services.AddHostedService<InProcessOutboxWorker>();
        }

        foreach (var channel in Enum.GetValues<NotificationChannel>())
        {
            services.AddSingleton<INotificationTransport>(provider => new SimulatedNotificationTransport(
                channel,
                configuration,
                provider.GetRequiredService<ILogger<SimulatedNotificationTransport>>()));
        }
        return services;
    }
}

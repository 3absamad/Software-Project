using PayLink.Contracts;

namespace PayLink.Modules.Messaging.Notifications;

public interface INotificationRecipientResolver
{
    Task<string?> ResolveAsync(Guid accountId, NotificationChannel channel, CancellationToken cancellationToken);
}

public interface IPaymentEventConsumer
{
    Task ConsumeAsync(PaymentEvent message, CancellationToken cancellationToken);
}

public sealed class PaymentNotificationHandler(INotificationRecipientResolver recipients, NotificationDeliveryService delivery) : IPaymentEventConsumer
{
    public async Task ConsumeAsync(PaymentEvent message, CancellationToken cancellationToken)
    {
        var payment = message.Payment;
        if (payment.State is not (PaymentState.Completed or PaymentState.Failed or PaymentState.Unknown)) return;
        var sms = await recipients.ResolveAsync(payment.Order.AccountId, NotificationChannel.Sms, cancellationToken);
        if (sms is not null)
            await delivery.DeliverAsync(new NotificationRequest(message.EventId, payment.Order.PaymentId, NotificationChannel.Sms, sms, Format(payment)), cancellationToken);
        if (payment.State is PaymentState.Completed or PaymentState.Failed)
        {
            var push = await recipients.ResolveAsync(payment.Order.AccountId, NotificationChannel.Push, cancellationToken);
            if (push is not null)
                await delivery.DeliverAsync(new NotificationRequest(message.EventId, payment.Order.PaymentId, NotificationChannel.Push, push, Format(payment)), cancellationToken);
        }
    }

    private static string Format(PaymentView payment) => payment.State switch
    {
        PaymentState.Completed => $"Payment {payment.Order.Reference} completed. Total: {payment.Order.Price.Total:0.00} EGP.",
        PaymentState.Failed => $"Payment {payment.Order.Reference} failed: {payment.Reason ?? "Please contact support."}",
        PaymentState.Unknown => $"Payment {payment.Order.Reference} is still processing. The amount remains on hold.",
        _ => throw new ArgumentOutOfRangeException(nameof(payment))
    };
}

// The account module can replace this simulated address source when its contact model is ready.
public sealed class AccountIdNotificationRecipientResolver : INotificationRecipientResolver
{
    public Task<string?> ResolveAsync(Guid accountId, NotificationChannel channel, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<string?>(accountId.ToString());
    }
}

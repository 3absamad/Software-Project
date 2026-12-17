using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Modules.Messaging.Notifications;

namespace PayLink.Tests.Messaging;

public sealed class NotificationDeliveryTests
{
    [Fact]
    public async Task Sms_failure_is_retried_three_times_and_does_not_stop_push_or_change_payment()
    {
        var accountId = Guid.NewGuid();
        var payment = new PaymentView(
            new Order(Guid.NewGuid(), "PL-123", accountId, null, "ElectroCo", "electricity", "meter-1", new Quote(350m, 2.50m, 0m)),
            PaymentState.Completed, DateTimeOffset.Parse("2026-12-16T10:00:00Z"), null);
        var message = new PaymentEvent(Guid.NewGuid(), payment);
        var store = new TestNotificationStore();
        var sms = new TestTransport(NotificationChannel.Sms, fail: true);
        var push = new TestTransport(NotificationChannel.Push, fail: false);
        var service = new NotificationDeliveryService(store, [sms, push], TimeProvider.System,
            Options.Create(new NotificationRetryOptions { RetryDelays = [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero] }));
        var handler = new PaymentNotificationHandler(new TestRecipientResolver(), service);

        await handler.ConsumeAsync(message, CancellationToken.None);

        Assert.Equal(4, sms.Calls);
        Assert.Equal(1, push.Calls);
        Assert.Equal(NotificationDeliveryStatus.Undelivered, store.Statuses[NotificationChannel.Sms]);
        Assert.Equal(NotificationDeliveryStatus.Delivered, store.Statuses[NotificationChannel.Push]);
        Assert.Equal(PaymentState.Completed, message.Payment.State);
    }

    [Theory]
    [InlineData(PaymentState.Unknown, 1, 0)]
    [InlineData(PaymentState.Failed, 1, 1)]
    [InlineData(PaymentState.Completed, 1, 1)]
    [InlineData(PaymentState.Refunded, 0, 0)]
    public async Task Duplicate_event_does_not_repeat_delivery(PaymentState state, int smsCount, int pushCount)
    {
        var sms = new TestTransport(NotificationChannel.Sms, false);
        var push = new TestTransport(NotificationChannel.Push, false);
        var handler = new PaymentNotificationHandler(new AccountIdNotificationRecipientResolver(),
            new NotificationDeliveryService(new TestNotificationStore(), [sms, push], TimeProvider.System,
                Options.Create(new NotificationRetryOptions())));
        var order = new Order(Guid.NewGuid(), "P", Guid.NewGuid(), null, "AquaCo", "water", "meter", new Quote(50, 2.5m, 0));
        var message = new PaymentEvent(Guid.NewGuid(), new PaymentView(order, state, DateTimeOffset.UtcNow, "Refused"));

        await handler.ConsumeAsync(message, default);
        await handler.ConsumeAsync(message, default);

        Assert.Equal(smsCount, sms.Calls);
        Assert.Equal(pushCount, push.Calls);
    }

    private sealed class TestTransport(NotificationChannel channel, bool fail) : INotificationTransport
    {
        public int Calls { get; private set; }
        public NotificationChannel Channel => channel;
        public Task SendAsync(string recipient, string body, CancellationToken cancellationToken)
        {
            Calls++;
            if (fail) throw new InvalidOperationException("Provider unavailable");
            return Task.CompletedTask;
        }
    }

    private sealed class TestRecipientResolver : INotificationRecipientResolver
    {
        public Task<string?> ResolveAsync(Guid accountId, NotificationChannel channel, CancellationToken cancellationToken)
            => Task.FromResult<string?>(channel == NotificationChannel.Sms ? "+201000000000" : accountId.ToString());
    }

    private sealed class TestNotificationStore : INotificationStore
    {
        private readonly Dictionary<NotificationChannel, (Guid Id, int Attempts)> records = [];
        public Dictionary<NotificationChannel, NotificationDeliveryStatus> Statuses { get; } = [];

        public Task<NotificationCheckpoint> BeginAsync(NotificationRequest request, DateTimeOffset createdAt, CancellationToken cancellationToken)
        {
            if (records.TryGetValue(request.Channel, out var existing))
                return Task.FromResult(new NotificationCheckpoint(existing.Id, Statuses[request.Channel], existing.Attempts, IsNew: false));
            var id = Guid.NewGuid();
            records.Add(request.Channel, (id, 0));
            Statuses[request.Channel] = NotificationDeliveryStatus.Pending;
            return Task.FromResult(new NotificationCheckpoint(id, NotificationDeliveryStatus.Pending, 0, IsNew: true));
        }

        public Task RecordAttemptAsync(Guid deliveryId, int attemptNumber, bool succeeded, string? errorCode, DateTimeOffset attemptedAt, CancellationToken cancellationToken)
        {
            var channel = records.Single(item => item.Value.Id == deliveryId).Key;
            records[channel] = (deliveryId, attemptNumber);
            return Task.CompletedTask;
        }

        public Task SetStatusAsync(Guid deliveryId, NotificationDeliveryStatus status, DateTimeOffset completedAt, CancellationToken cancellationToken)
        {
            var channel = records.Single(item => item.Value.Id == deliveryId).Key;
            Statuses[channel] = status;
            return Task.CompletedTask;
        }
    }
}

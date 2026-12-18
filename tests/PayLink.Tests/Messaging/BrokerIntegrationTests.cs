using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Messaging.Notifications;
using PayLink.Modules.Messaging.Outbox;
using PayLink.Modules.Messaging.Reconciliation;

namespace PayLink.Tests.Messaging;

public sealed class BrokerIntegrationTests
{
    private sealed class ComposeFactAttribute : FactAttribute
    {
        public ComposeFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("PAYLINK_ISOLATED_CI") != "1")
                Skip = "Requires isolated SQL Server and RabbitMQ containers.";
        }
    }

    [ComposeFact]
    [Trait("Category", "IsolatedCompose")]
    public async Task Committed_event_reaches_both_queues_during_sms_outage()
    {
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = "sql",
            InitialCatalog = "MessagingFixture_" + Guid.NewGuid().ToString("N"),
            UserID = "sa",
            Password = File.ReadAllText("/run/paylink/sa-password").Trim(),
            TrustServerCertificate = true
        };
        var prefix = "fixture." + Guid.NewGuid().ToString("N");
        using var host = CreateHost(connection.ConnectionString, prefix);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
        var outbox = scope.ServiceProvider.GetRequiredService<IEventOutbox>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(150));
        var ct = timeout.Token;
        var order = new Order(Guid.NewGuid(), "CI-PAY", Guid.NewGuid(), null,
            "ElectroCo", "electricity", "demo", new Quote(350m, 2.5m, 0m));
        var message = new PaymentEvent(Guid.NewGuid(), new PaymentView(order, PaymentState.Completed, DateTimeOffset.UtcNow, null));

        // This unique disposable database is independent of the team's migration history.
        await db.Database.EnsureCreatedAsync(ct);
        await host.StartAsync(ct);
        try
        {
            await using (var tx = await db.Database.BeginTransactionAsync(ct))
            {
                outbox.Enqueue(message with { EventId = Guid.NewGuid() });
                await db.SaveChangesAsync(ct);
                await tx.RollbackAsync(ct);
            }
            db.ChangeTracker.Clear();
            Assert.False(await db.Set<OutboxMessage>().AnyAsync(ct));
            outbox.Enqueue(message);
            await db.SaveChangesAsync(ct);
            while (await db.Set<OutboxConsumerReceipt>().CountAsync(ct) < 2)
                await Task.Delay(500, ct);

            var notices = await db.Set<NotificationDelivery>().AsNoTracking().ToListAsync(ct);
            Assert.Equal(2, notices.Count);
            var sms = notices.Single(n => n.Channel == NotificationChannel.Sms);
            Assert.Equal(NotificationDeliveryStatus.Undelivered, sms.Status);
            Assert.Equal(4, await db.Set<NotificationAttempt>().CountAsync(a => a.DeliveryId == sms.Id, ct));
            Assert.Equal(NotificationDeliveryStatus.Delivered, notices.Single(n => n.Channel == NotificationChannel.Push).Status);
            Assert.Equal(PaymentState.Completed, (await db.Set<ReconciliationPaymentSnapshot>().SingleAsync(ct)).State);
        }
        finally
        {
            await host.StopAsync();
        }

        // Republish while both workers are stopped. A later event on the same
        // channel acts as a FIFO barrier for each queue after the restart.
        using var restarted = CreateHost(connection.ConnectionString, prefix);
        var publisher = restarted.Services.GetRequiredService<RabbitPublisher>();
        publisher.Publish(await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(ct));
        var barrier = new PaymentEvent(Guid.NewGuid(), message.Payment with
        {
            State = PaymentState.Refunded,
            Order = order with { PaymentId = Guid.NewGuid(), Reference = "CI-BARRIER" }
        });
        publisher.Publish(new OutboxMessage { EventId = barrier.EventId, Payload = PaymentEventSerializer.Serialize(barrier) });
        await restarted.StartAsync(ct);
        try
        {
            while (await db.Set<OutboxConsumerReceipt>().CountAsync(r => r.EventId == barrier.EventId, ct) < 2)
                await Task.Delay(500, ct);

            Assert.Equal(4, await db.Set<OutboxConsumerReceipt>().CountAsync(ct));
            Assert.Equal(2, await db.Set<ReconciliationPaymentSnapshot>().CountAsync(ct));
            Assert.Equal(2, await db.Set<NotificationDelivery>().CountAsync(ct));
            Assert.Equal(5, await db.Set<NotificationAttempt>().CountAsync(ct));
        }
        finally
        {
            await restarted.StopAsync();
        }
    }

    private static IHost CreateHost(string connection, string prefix)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["PayLink:Outbox:Enabled"] = "true";
        builder.Configuration["PayLink:Rabbit:Namespace"] = prefix;
        builder.Configuration["PayLink:Rabbit:Enabled"] = "true";
        builder.Configuration["PayLink:Rabbit:PasswordFile"] = "/run/broker/sa-password";
        builder.Configuration["PayLink:Notifications:SmsOffline"] = "true";
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddDbContext<PayLinkDbContext>(o => o.UseSqlServer(connection));
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IAudit, PayLink.Modules.Accounts.Audit.AuditService>();
        builder.Services.AddMessaging(builder.Configuration);
        return builder.Build();
    }
}

using System.Text;
using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Messaging.Notifications;
using PayLink.Modules.Messaging.Reconciliation;
using RabbitMQ.Client;

namespace PayLink.Modules.Messaging.Outbox;

internal static class RabbitTopology
{
    public static string Exchange(IConfiguration config) =>
        config["PayLink:Rabbit:Namespace"] ?? "paylink.payments";

    public static string Queue(IConfiguration config, bool notifications)
    {
        var prefix = config["PayLink:Rabbit:Namespace"] ?? "paylink";
        return prefix + (notifications ? ".notifications" : ".reconciliation");
    }

    public static IConnection Connect(IConfiguration config)
    {
        var file = config["PayLink:Rabbit:PasswordFile"];
        var factory = new ConnectionFactory
        {
            HostName = config["PayLink:Rabbit:Host"] ?? "rabbit",
            UserName = "paylink",
            Password = file is null ? config["PayLink:Rabbit:Password"]
                ?? throw new InvalidOperationException("Missing RabbitMQ password.") : File.ReadAllText(file).Trim(),
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        };
        return factory.CreateConnection();
    }

    public static void Declare(IModel channel, IConfiguration config)
    {
        channel.ExchangeDeclare(Exchange(config), ExchangeType.Fanout, durable: true);
        foreach (var queue in new[] { Queue(config, true), Queue(config, false) })
        {
            channel.QueueDeclare(queue + ".dead", true, false, false);
            channel.QueueDeclare(queue, true, false, false, new Dictionary<string, object>
            {
                ["x-queue-type"] = "quorum",
                ["x-delivery-limit"] = 10,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = queue + ".dead"
            });
            channel.QueueBind(queue, Exchange(config), "");
        }
    }
}

// Only the single outbox worker uses this channel.
public sealed class RabbitPublisher(IConfiguration configuration) : IDisposable
{
    private IConnection? connection;
    private IModel? channel;

    public void Publish(OutboxMessage row)
    {
        try
        {
            if (channel is null)
            {
                connection = RabbitTopology.Connect(configuration);
                channel = connection.CreateModel();
                RabbitTopology.Declare(channel, configuration);
                channel.ConfirmSelect();
            }
            var properties = channel.CreateBasicProperties();
            properties.Persistent = true;
            properties.MessageId = row.EventId.ToString();
            channel.BasicPublish(RabbitTopology.Exchange(configuration), "", properties, Encoding.UTF8.GetBytes(row.Payload));
            channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(10));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        channel?.Dispose();
        connection?.Dispose();
        channel = null;
        connection = null;
    }
}

public sealed class RabbitConsumer<T>(IServiceScopeFactory scopes, IConfiguration config,
    TimeProvider clock, ILogger<RabbitConsumer<T>> logger) : BackgroundService where T : IPaymentEventConsumer
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();
        var queue = RabbitTopology.Queue(config, typeof(T) == typeof(PaymentNotificationHandler));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var connection = RabbitTopology.Connect(config);
                using var channel = connection.CreateModel();
                RabbitTopology.Declare(channel, config);
                while (!ct.IsCancellationRequested)
                {
                    var delivery = channel.BasicGet(queue, autoAck: false);
                    if (delivery is null)
                    {
                        await Task.Delay(250, ct);
                        continue;
                    }

                    PaymentEvent message;
                    try
                    {
                        message = PaymentEventSerializer.Deserialize(Encoding.UTF8.GetString(delivery.Body.Span));
                        if (message.Payment?.Order?.Price is null || message.EventId == Guid.Empty
                            || message.EventId.ToString() != delivery.BasicProperties.MessageId)
                            throw new InvalidDataException();
                    }
                    catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException or InvalidOperationException)
                    {
                        channel.BasicReject(delivery.DeliveryTag, requeue: false);
                        logger.LogError("Rejected invalid payment event in {Queue}", queue);
                        continue;
                    }

                    await using var scope = scopes.CreateAsyncScope();
                    await EventDispatch.DeliverAsync(scope.ServiceProvider, typeof(T), message, clock, ct);
                    channel.BasicAck(delivery.DeliveryTag, multiple: false);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Closing the channel returns any unacknowledged delivery to its queue.
                logger.LogWarning("Retrying {Queue} after {Error}", queue, ex.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }
}

internal static class EventDispatch
{
    public static async Task DeliverAsync(IServiceProvider services, Type type, PaymentEvent message,
        TimeProvider clock, CancellationToken ct)
    {
        var db = services.GetRequiredService<PayLinkDbContext>();
        var name = type.FullName!;
        var receipts = db.Set<OutboxConsumerReceipt>();
        if (await receipts.AnyAsync(r => r.EventId == message.EventId && r.Consumer == name, ct))
            return;

        var consumer = services.GetServices<IPaymentEventConsumer>().Single(c => c.GetType() == type);
        await consumer.ConsumeAsync(message, ct);
        receipts.Add(new OutboxConsumerReceipt
        {
            Id = Guid.NewGuid(),
            EventId = message.EventId,
            Consumer = name,
            CompletedAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync(ct);
    }
}

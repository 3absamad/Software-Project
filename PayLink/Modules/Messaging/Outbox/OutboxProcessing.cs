using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Messaging.Notifications;

namespace PayLink.Modules.Messaging.Outbox;

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public string Payload { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? DeadLetteredAt { get; set; }
    public int Attempts { get; set; }
    public string? LastErrorCode { get; set; }
    public Guid? LockToken { get; set; }
    public DateTimeOffset? LockExpiresAt { get; set; }
}

public sealed class OutboxConsumerReceipt
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public string Consumer { get; set; } = string.Empty;
    public DateTimeOffset CompletedAt { get; set; }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("event_outbox");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => item.EventId).IsUnique();
        builder.HasIndex(item => new { item.ProcessedAt, item.DeadLetteredAt, item.LockExpiresAt, item.CreatedAt });
        builder.Property(item => item.Payload).HasMaxLength(12000).IsRequired();
        builder.Property(item => item.LastErrorCode).HasMaxLength(80);
        builder.Property(item => item.CreatedAt).HasColumnType("datetimeoffset");
        builder.Property(item => item.ProcessedAt).HasColumnType("datetimeoffset");
        builder.Property(item => item.DeadLetteredAt).HasColumnType("datetimeoffset");
        builder.Property(item => item.LockExpiresAt).HasColumnType("datetimeoffset");
    }
}

public sealed class OutboxConsumerReceiptConfiguration : IEntityTypeConfiguration<OutboxConsumerReceipt>
{
    public void Configure(EntityTypeBuilder<OutboxConsumerReceipt> builder)
    {
        builder.ToTable("outbox_consumer_receipts");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => new { item.EventId, item.Consumer }).IsUnique();
        builder.Property(item => item.Consumer).HasMaxLength(200).IsRequired();
        builder.Property(item => item.CompletedAt).HasColumnType("datetimeoffset");
    }
}

public static class PaymentEventSerializer
{
    public static string Serialize(PaymentEvent message) => JsonSerializer.Serialize(message);

    public static PaymentEvent Deserialize(string payload) =>
        JsonSerializer.Deserialize<PaymentEvent>(payload)
        ?? throw new InvalidOperationException("The outbox event payload is empty.");
}

public sealed class EfEventOutbox(PayLinkDbContext dbContext, TimeProvider timeProvider) : IEventOutbox
{
    public void Enqueue(PaymentEvent message)
    {
        dbContext.Set<OutboxMessage>().Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = message.EventId,
            Payload = PaymentEventSerializer.Serialize(message),
            CreatedAt = timeProvider.GetUtcNow()
        });
    }
}

public sealed class InProcessOutboxWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<InProcessOutboxWorker> logger) : BackgroundService
{
    private const int MaximumAttempts = 10;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await ProcessOneAsync(stoppingToken))
                    await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The in-process outbox worker failed.");
                await Task.Delay(TimeSpan.FromSeconds(5), timeProvider, stoppingToken);
            }
        }
    }

    private async Task<bool> ProcessOneAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
        var now = timeProvider.GetUtcNow();
        var candidateIds = await dbContext.Set<OutboxMessage>()
            .AsNoTracking()
            .Where(item => item.ProcessedAt == null && item.DeadLetteredAt == null
                && (item.LockExpiresAt == null || item.LockExpiresAt <= now))
            .OrderBy(item => item.CreatedAt)
            .Select(item => item.Id)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var candidateId in candidateIds)
        {
            var lease = Guid.NewGuid();
            var claimed = await dbContext.Set<OutboxMessage>()
                .Where(item => item.Id == candidateId && item.ProcessedAt == null && item.DeadLetteredAt == null
                    && (item.LockExpiresAt == null || item.LockExpiresAt <= now))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(item => item.LockToken, lease)
                    .SetProperty(item => item.LockExpiresAt, now.AddMinutes(1)), cancellationToken);
            if (claimed == 0)
                continue;

            var outboxMessage = await dbContext.Set<OutboxMessage>().SingleAsync(item => item.Id == candidateId, cancellationToken);
            var consumers = scope.ServiceProvider.GetServices<IPaymentEventConsumer>().ToArray();
            if (consumers.Length == 0)
            {
                outboxMessage.LockExpiresAt = now.AddSeconds(5);
                await dbContext.SaveChangesAsync(cancellationToken);
                return true;
            }

            try
            {
                var paymentEvent = PaymentEventSerializer.Deserialize(outboxMessage.Payload);
                outboxMessage.Attempts++;
                await dbContext.SaveChangesAsync(cancellationToken);

                foreach (var consumer in consumers)
                {
                    var consumerName = consumer.GetType().FullName ?? consumer.GetType().Name;
                    var receiptExists = await dbContext.Set<OutboxConsumerReceipt>()
                        .AnyAsync(item => item.EventId == outboxMessage.EventId && item.Consumer == consumerName, cancellationToken);
                    if (receiptExists)
                        continue;

                    await consumer.ConsumeAsync(paymentEvent, cancellationToken);
                    dbContext.Set<OutboxConsumerReceipt>().Add(new OutboxConsumerReceipt
                    {
                        Id = Guid.NewGuid(),
                        EventId = outboxMessage.EventId,
                        Consumer = consumerName,
                        CompletedAt = timeProvider.GetUtcNow()
                    });
                    await dbContext.SaveChangesAsync(cancellationToken);
                }

                outboxMessage.ProcessedAt = timeProvider.GetUtcNow();
                outboxMessage.LockToken = null;
                outboxMessage.LockExpiresAt = null;
                outboxMessage.LastErrorCode = null;
                await dbContext.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                outboxMessage.LastErrorCode = exception.GetType().Name;
                outboxMessage.DeadLetteredAt = outboxMessage.Attempts >= MaximumAttempts ? timeProvider.GetUtcNow() : null;
                outboxMessage.LockExpiresAt = outboxMessage.DeadLetteredAt is null
                    ? timeProvider.GetUtcNow().AddSeconds(5)
                    : null;
                await dbContext.SaveChangesAsync(cancellationToken);
                if (outboxMessage.DeadLetteredAt is null)
                    logger.LogError(exception, "Outbox event {EventId} will be retried.", outboxMessage.EventId);
                else
                    logger.LogCritical(exception, "Outbox event {EventId} was dead-lettered after {Attempts} attempts.", outboxMessage.EventId, outboxMessage.Attempts);
                return true;
            }
        }

        return false;
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Options;
using PayLink.Contracts;
using PayLink.Data;

namespace PayLink.Modules.Messaging.Notifications;

public enum NotificationChannel { Sms, Email, Push }
public enum NotificationDeliveryStatus { Pending, Delivered, Undelivered }
public sealed record NotificationRequest(Guid EventId, Guid PaymentId, NotificationChannel Channel, string Recipient, string Body);
public sealed record NotificationCheckpoint(Guid DeliveryId, NotificationDeliveryStatus Status, int Attempts, bool IsNew);
public sealed record NotificationDeliveryResult(NotificationDeliveryStatus Status, int Attempts, bool WasDuplicate);

public interface INotificationTransport
{
    NotificationChannel Channel { get; }
    Task SendAsync(string recipient, string body, CancellationToken cancellationToken);
}

public interface INotificationStore
{
    Task<NotificationCheckpoint> BeginAsync(NotificationRequest request, DateTimeOffset createdAt, CancellationToken cancellationToken);
    Task RecordAttemptAsync(Guid deliveryId, int attemptNumber, bool succeeded, string? errorCode, DateTimeOffset attemptedAt, CancellationToken cancellationToken);
    Task SetStatusAsync(Guid deliveryId, NotificationDeliveryStatus status, DateTimeOffset completedAt, CancellationToken cancellationToken);
}

public sealed class NotificationRetryOptions
{
    public TimeSpan[] RetryDelays { get; set; } = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)];
}

public sealed class NotificationDeliveryService(
    INotificationStore store,
    IEnumerable<INotificationTransport> transports,
    TimeProvider timeProvider,
    IOptions<NotificationRetryOptions> options)
{
    public async Task<NotificationDeliveryResult> DeliverAsync(NotificationRequest request, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Recipient);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Body);
        var checkpoint = await store.BeginAsync(request, timeProvider.GetUtcNow(), cancellationToken);
        if (!checkpoint.IsNew && checkpoint.Status != NotificationDeliveryStatus.Pending)
            return new NotificationDeliveryResult(checkpoint.Status, checkpoint.Attempts, WasDuplicate: true);

        var transport = transports.SingleOrDefault(item => item.Channel == request.Channel)
            ?? throw new InvalidOperationException($"No transport is registered for {request.Channel}.");
        var retryDelays = options.Value.RetryDelays;
        var maximumAttempts = retryDelays.Length + 1;
        var attempts = checkpoint.Attempts;
        while (attempts < maximumAttempts)
        {
            if (attempts > 0)
                await Task.Delay(retryDelays[attempts - 1], timeProvider, cancellationToken);
            attempts++;
            string? errorCode = null;
            var succeeded = false;
            try
            {
                await transport.SendAsync(request.Recipient, request.Body, cancellationToken);
                succeeded = true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                errorCode = exception.GetType().Name;
            }
            await store.RecordAttemptAsync(checkpoint.DeliveryId, attempts, succeeded, errorCode, timeProvider.GetUtcNow(), cancellationToken);
            if (succeeded)
            {
                await store.SetStatusAsync(checkpoint.DeliveryId, NotificationDeliveryStatus.Delivered, timeProvider.GetUtcNow(), cancellationToken);
                return new NotificationDeliveryResult(NotificationDeliveryStatus.Delivered, attempts, WasDuplicate: false);
            }
        }
        await store.SetStatusAsync(checkpoint.DeliveryId, NotificationDeliveryStatus.Undelivered, timeProvider.GetUtcNow(), cancellationToken);
        return new NotificationDeliveryResult(NotificationDeliveryStatus.Undelivered, attempts, WasDuplicate: false);
    }
}

public sealed class NotificationDelivery
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid PaymentId { get; set; }
    public NotificationChannel Channel { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public NotificationDeliveryStatus Status { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class NotificationAttempt
{
    public Guid Id { get; set; }
    public Guid DeliveryId { get; set; }
    public int AttemptNumber { get; set; }
    public bool Succeeded { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }
}

public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("notification_deliveries");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => new { item.EventId, item.Channel }).IsUnique();
        builder.Property(item => item.Recipient).HasMaxLength(320).IsRequired();
        builder.Property(item => item.Body).HasMaxLength(2000).IsRequired();
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.CreatedAt).HasColumnType("datetimeoffset");
        builder.Property(item => item.CompletedAt).HasColumnType("datetimeoffset");
    }
}

public sealed class NotificationAttemptConfiguration : IEntityTypeConfiguration<NotificationAttempt>
{
    public void Configure(EntityTypeBuilder<NotificationAttempt> builder)
    {
        builder.ToTable("notification_attempts");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => new { item.DeliveryId, item.AttemptNumber }).IsUnique();
        builder.Property(item => item.ErrorCode).HasMaxLength(80);
        builder.Property(item => item.AttemptedAt).HasColumnType("datetimeoffset");
        builder.HasOne<NotificationDelivery>().WithMany().HasForeignKey(item => item.DeliveryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EfNotificationStore(PayLinkDbContext dbContext) : INotificationStore
{
    public async Task<NotificationCheckpoint> BeginAsync(NotificationRequest request, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        var existing = await dbContext.Set<NotificationDelivery>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.EventId == request.EventId && item.Channel == request.Channel, cancellationToken);
        if (existing is not null)
            return new NotificationCheckpoint(existing.Id, existing.Status, existing.Attempts, IsNew: false);
        var delivery = new NotificationDelivery
        {
            Id = Guid.NewGuid(),
            EventId = request.EventId,
            PaymentId = request.PaymentId,
            Channel = request.Channel,
            Recipient = request.Recipient,
            Body = request.Body,
            Status = NotificationDeliveryStatus.Pending,
            CreatedAt = createdAt
        };
        dbContext.Set<NotificationDelivery>().Add(delivery);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return new NotificationCheckpoint(delivery.Id, delivery.Status, delivery.Attempts, IsNew: true);
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(delivery).State = EntityState.Detached;
            var raced = await dbContext.Set<NotificationDelivery>().AsNoTracking()
                .SingleOrDefaultAsync(item => item.EventId == request.EventId && item.Channel == request.Channel, cancellationToken);
            if (raced is null) throw;
            return new NotificationCheckpoint(raced.Id, raced.Status, raced.Attempts, IsNew: false);
        }
    }

    public async Task RecordAttemptAsync(Guid deliveryId, int attemptNumber, bool succeeded, string? errorCode, DateTimeOffset attemptedAt, CancellationToken cancellationToken)
    {
        var delivery = await dbContext.Set<NotificationDelivery>().SingleAsync(item => item.Id == deliveryId, cancellationToken);
        delivery.Attempts = attemptNumber;
        if (succeeded)
        {
            delivery.Status = NotificationDeliveryStatus.Delivered;
            delivery.CompletedAt = attemptedAt;
        }
        dbContext.Set<NotificationAttempt>().Add(new NotificationAttempt
        {
            Id = Guid.NewGuid(),
            DeliveryId = deliveryId,
            AttemptNumber = attemptNumber,
            Succeeded = succeeded,
            ErrorCode = errorCode,
            AttemptedAt = attemptedAt
        });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SetStatusAsync(Guid deliveryId, NotificationDeliveryStatus status, DateTimeOffset completedAt, CancellationToken cancellationToken)
    {
        var delivery = await dbContext.Set<NotificationDelivery>().SingleAsync(item => item.Id == deliveryId, cancellationToken);
        delivery.Status = status;
        delivery.CompletedAt = completedAt;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class SimulatedNotificationTransport(NotificationChannel channel, IConfiguration config, ILogger<SimulatedNotificationTransport> logger) : INotificationTransport
{
    public NotificationChannel Channel => channel;
    public Task SendAsync(string recipient, string body, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (channel == NotificationChannel.Sms && config.GetValue<bool>("PayLink:Notifications:SmsOffline"))
            throw new IOException("Simulated SMS outage.");
        logger.LogInformation("Simulated {Channel} notification delivery", channel);
        return Task.CompletedTask;
    }
}

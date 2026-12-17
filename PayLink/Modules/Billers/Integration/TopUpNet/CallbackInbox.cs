using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PayLink.Data;
using PayLink.Modules.Billers.Catalog;

namespace PayLink.Modules.Billers.Integration.TopUpNet;

public sealed class BillerCallback
{
    public Guid Id { get; init; }
    public Guid BillerId { get; init; }
    public required string CallbackReference { get; init; }
    public Guid? PaymentId { get; init; }
    public required string PayloadSnapshot { get; init; }
    public required string Status { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
}

internal sealed class BillerCallbackMapping : IEntityTypeConfiguration<BillerCallback>
{
    public void Configure(EntityTypeBuilder<BillerCallback> b)
    {
        b.ToTable("biller_callbacks");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.BillerId).HasColumnName("biller_id");
        b.HasOne<Biller>().WithMany().HasForeignKey(x => x.BillerId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.CallbackReference).HasColumnName("callback_reference").HasMaxLength(100);
        b.Property(x => x.PaymentId).HasColumnName("payment_id");
        b.Property(x => x.PayloadSnapshot).HasColumnName("payload_snapshot");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20);
        b.Property(x => x.ReceivedAt).HasColumnName("received_at");
        b.HasIndex(x => new { x.BillerId, x.CallbackReference }).IsUnique();
    }
}

public enum Delivery { Applied, Duplicate, Conflict, Retry }

public interface ICallbackInbox
{
    Task<Delivery> ProcessAsync(TopUpCallback message, Guid paymentId, Func<Task<bool>> apply, CancellationToken ct);
}

internal sealed class CallbackInbox(DbContextOptions<PayLinkDbContext> options, TimeProvider clock) : ICallbackInbox
{
    public async Task<Delivery> ProcessAsync(TopUpCallback message, Guid paymentId, Func<Task<bool>> apply, CancellationToken ct)
    {
        // This context owns only the receipt transaction. M2 owns its separate financial transaction.
        await using var db = new PayLinkDbContext(options);
        var id = await db.Set<Biller>().Where(b => b.Code == "TopUpNet").Select(b => b.Id).SingleOrDefaultAsync(ct);
        if (id == Guid.Empty)
            return Delivery.Retry;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Lock the unique key range, including a missing key, until the receipt commits.
        var prior = await db.Set<BillerCallback>()
            .FromSqlInterpolated($@"SELECT * FROM [biller_callbacks] WITH (UPDLOCK, HOLDLOCK)
                WHERE [biller_id] = {id} AND [callback_reference] = {message.CallbackReference}")
            .SingleOrDefaultAsync(ct);
        if (prior != null)
            return prior.PaymentId == paymentId && prior.Status == message.Status
                && prior.CallbackReference == message.CallbackReference ? Delivery.Duplicate : Delivery.Conflict;

        if (!await apply())
            return Delivery.Retry;

        db.Add(new BillerCallback
        {
            Id = Guid.NewGuid(),
            BillerId = id,
            PaymentId = paymentId,
            CallbackReference = message.CallbackReference,
            Status = message.Status,
            PayloadSnapshot = System.Text.Json.JsonSerializer.Serialize(message),
            ReceivedAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Delivery.Applied;
    }
}

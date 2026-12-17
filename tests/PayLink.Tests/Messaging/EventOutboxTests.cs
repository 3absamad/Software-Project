using Microsoft.EntityFrameworkCore;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Messaging.Outbox;

namespace PayLink.Tests.Messaging;

public sealed class EventOutboxTests
{
    [Fact]
    public void Enqueue_stages_the_event_in_the_callers_context_without_saving_it()
    {
        var options = new DbContextOptionsBuilder<PayLinkDbContext>()
            .UseSqlServer("Server=localhost;Database=unused;User Id=sa;Password=NotARealPassword123!;TrustServerCertificate=True")
            .Options;
        using var dbContext = new PayLinkDbContext(options);
        var message = SampleEvent();
        var outbox = new EfEventOutbox(dbContext, TimeProvider.System);

        outbox.Enqueue(message);

        var entry = Assert.Single(dbContext.ChangeTracker.Entries<OutboxMessage>());
        Assert.Equal(EntityState.Added, entry.State);
        Assert.Equal(message.EventId, entry.Entity.EventId);
        Assert.Equal(message, PaymentEventSerializer.Deserialize(entry.Entity.Payload));
    }

    private static PaymentEvent SampleEvent()
    {
        var accountId = Guid.NewGuid();
        var payment = new PaymentView(
            new Order(Guid.NewGuid(), "PL-OUTBOX-1", accountId, null, "ElectroCo", "electricity", "meter", new Quote(100m, 2.50m, 0m)),
            PaymentState.Completed,
            DateTimeOffset.Parse("2026-12-16T12:00:00Z"),
            null);
        return new PaymentEvent(Guid.NewGuid(), payment);
    }
}

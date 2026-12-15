using Microsoft.EntityFrameworkCore;
using PayLink.Modules.Accounts.Audit;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Modules.Accounts.Fraud;

internal sealed class FraudAttemptHandler(PayLinkDbContext db, TimeProvider clock, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var account = await db.Set<Account>().FromSqlInterpolated($"SELECT * FROM [accounts] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {order.AccountId}").SingleOrDefaultAsync(ct);
        if (account is null)
            return new Decision(false, "account_not_found");
        var previous = await db.Set<FraudAttempt>().AsNoTracking().SingleOrDefaultAsync(x => x.PaymentId == order.PaymentId, ct);
        if (previous is not null)
            return new Decision(false, previous.AccountId == order.AccountId ? previous.RejectionReason ?? "payment_mismatch" : "payment_mismatch");
        var now = clock.GetUtcNow();
        var attempt = new FraudAttempt { PaymentId = order.PaymentId, AccountId = order.AccountId, At = now };
        db.Set<FraudAttempt>().Add(attempt);
        var result = await ForwardAsync(order, ct);
        attempt.RejectionReason = result.Reason;
        await db.SaveChangesAsync(ct);
        return result;
    }
}

internal sealed class BlockedAccountHandler(PayLinkDbContext db, TimeProvider clock, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var account = await db.Set<Account>().FindAsync(new object[] { order.AccountId }, ct);
        if (account is null || account.IsBlocked || account.BlockedUntil > clock.GetUtcNow())
            return new Decision(false, "account_blocked");
        return await ForwardAsync(order, ct);
    }
}

internal sealed class VelocityHandler(PayLinkDbContext db, TimeProvider clock, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var limits = await db.Set<FraudLimits>().AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        var now = clock.GetUtcNow();
        var since = now.AddSeconds(-limits.WindowSeconds);
        var reset = (await db.Set<Account>().FindAsync(new object[] { order.AccountId }, ct))!.VelocityResetAt;
        if (reset.HasValue && reset.Value > since) since = reset.Value;
        var count = await db.Set<FraudAttempt>().CountAsync(x => x.AccountId == order.AccountId && x.At > since && x.At <= now, ct);
        if (count >= limits.MaxAttempts)
        {
            var account = await db.Set<Account>().FindAsync(new object[] { order.AccountId }, ct);
            account!.BlockedUntil = now.AddMinutes(limits.BlockMinutes);
            new AuditService(db).Record(new AuditItem("system", "fraud_block", order.Reference, $"velocity_limit: {order.AccountId}", now));
            return new Decision(false, "velocity_limit");
        }
        return await ForwardAsync(order, ct);
    }
}

internal sealed class PaymentLimitHandler(PayLinkDbContext db, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var limits = await db.Set<FraudLimits>().AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        if (order.Price.Amount < limits.Minimum || order.Price.Amount > limits.Maximum)
            return new Decision(false, "payment_limit");
        return await ForwardAsync(order, ct);
    }
}

internal sealed class DailyLimitHandler(PayLinkDbContext db, TimeProvider clock, HoldHandler next) : HoldHandler(next)
{
    public override async Task<Decision> HandleAsync(Order order, CancellationToken ct)
    {
        var limits = await db.Set<FraudLimits>().AsNoTracking().SingleAsync(x => x.Id == 1, ct);
        var verified = await db.Set<CustomerProfile>().AnyAsync(x => x.AccountId == order.AccountId && x.IsVerified, ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var day = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).Date;
        DateTimeOffset Boundary(DateTime local)
        {
            while (zone.IsInvalidTime(local))
                local = local.AddMinutes(1);
            return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
        }
        var start = Boundary(day);
        var end = Boundary(day.AddDays(1));
        var transactions = db.Set<LedgerTransaction>();
        var used = await (from entry in db.Set<LedgerEntry>()
                          join hold in transactions on entry.TransactionId equals hold.Id
                          where entry.AccountId == order.AccountId && entry.Bucket == "held" && hold.Operation == "hold" && hold.At >= start && hold.At < end
                          && !transactions.Any(r => r.PaymentId == hold.PaymentId && r.Operation == "release")
                          select hold.Principal ?? entry.Amount).SumAsync(ct);
        if (used + order.Price.Amount > (verified ? limits.VerifiedDaily : limits.BasicDaily))
            return new Decision(false, "daily_limit");
        return await ForwardAsync(order, ct);
    }
}

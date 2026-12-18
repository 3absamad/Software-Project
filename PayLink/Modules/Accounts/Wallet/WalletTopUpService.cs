using Microsoft.EntityFrameworkCore;
using PayLink.Modules.Accounts.Audit;
using PayLink.Data;
using PayLink.Contracts;

namespace PayLink.Modules.Accounts.Wallet;

public enum TopUpSource { Card, AgentCash }

public sealed class WalletTopUpService(PayLinkDbContext db, TimeProvider clock)
{
    public async Task<Guid> TopUpAsync(Guid actorId, Guid accountId, Guid requestId, decimal amount, TopUpSource source, CancellationToken ct)
    {
        if (requestId == Guid.Empty || amount <= 0 || amount > 9999999999999999.99m || decimal.Round(amount, 2) != amount || !Enum.IsDefined(source))
            throw new ArgumentException("invalid_top_up");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var wallet = await db.Set<WalletAccount>().FromSqlInterpolated($"SELECT * FROM [wallets] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {accountId}").AsNoTracking().SingleOrDefaultAsync(ct);
        var actor = await db.Set<Account>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == actorId, ct);
        var target = await db.Set<Account>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, ct);
        if (actor is null || actor.IsBlocked || target is null || target.IsBlocked || target.Role != AccountRole.Customer || wallet is null)
            throw new UnauthorizedAccessException();
        if (source == TopUpSource.Card ? actorId != accountId : actor.Role != AccountRole.Agent || !await db.Set<AgentProfile>().AnyAsync(x => x.AccountId == actorId && x.IsAuthorized, ct))
            throw new UnauthorizedAccessException();

        var previous = await db.Set<TopUpRecord>().FromSqlInterpolated($"SELECT * FROM [wallet_top_ups] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {requestId}").AsNoTracking().SingleOrDefaultAsync(ct);
        if (previous is not null)
        {
            if (previous.ActorId != actorId || previous.AccountId != accountId || previous.Amount != amount || previous.Source != source)
                throw new InvalidOperationException("top_up_key_mismatch");
            await tx.CommitAsync(ct);
            return previous.LedgerId;
        }

        var id = Guid.NewGuid();
        var at = clock.GetUtcNow();
        db.Set<LedgerTransaction>().Add(new LedgerTransaction { Id = id, Operation = "top_up", At = at });
        db.Set<LedgerEntry>().AddRange(
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, AccountId = accountId, Bucket = "available", Amount = amount },
            new LedgerEntry { Id = Guid.NewGuid(), TransactionId = id, Bucket = source == TopUpSource.Card ? "card_clearing" : "agent_cash_clearing", Amount = -amount });
        db.Set<TopUpRecord>().Add(new TopUpRecord { Id = requestId, ActorId = actorId, AccountId = accountId, Amount = amount, Source = source, LedgerId = id, At = at });
        new AuditService(db).Record(new AuditItem(actorId.ToString(), "top_up", requestId.ToString(), source.ToString(), at), id, actor.Role.ToString());
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return id;
    }
}

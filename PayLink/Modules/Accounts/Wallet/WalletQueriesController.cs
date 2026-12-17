using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;

namespace PayLink.Modules.Accounts.Wallet;

[ApiController]
[Authorize(Roles = "Customer,Agent")]
[Route("api/v1/wallet")]
public sealed class WalletQueriesController(PayLinkDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Balance(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Unauthorized();
        if (!await db.Set<WalletAccount>().AnyAsync(x => x.Id == id, ct))
            return NotFound();
        var totals = await db.Set<LedgerEntry>().AsNoTracking()
            .Where(x => x.AccountId == id && (x.Bucket == "available" || x.Bucket == "held"))
            .GroupBy(x => x.Bucket)
            .Select(g => new { Bucket = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);
        return Ok(new WalletBalance(
            totals.SingleOrDefault(x => x.Bucket == "available")?.Amount ?? 0m,
            totals.SingleOrDefault(x => x.Bucket == "held")?.Amount ?? 0m, "EGP"));
    }

    [HttpGet("transactions")]
    public async Task<IActionResult> Transactions(CancellationToken ct, int page = 1, int pageSize = 20)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Unauthorized();
        if (page < 1 || pageSize < 1 || pageSize > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return Problem(statusCode: 400, title: "invalid_pagination");
        if (!await db.Set<WalletAccount>().AnyAsync(x => x.Id == id, ct))
            return NotFound();
        var query = from e in db.Set<LedgerEntry>().AsNoTracking()
                    join t in db.Set<LedgerTransaction>().AsNoTracking() on e.TransactionId equals t.Id
                    where e.AccountId == id
                    group e by new { t.Id, t.PaymentId, t.Operation, t.At } into g
                    select new
                    {
                        TransactionId = g.Key.Id,
                        g.Key.PaymentId,
                        g.Key.Operation,
                        g.Key.At,
                        AvailableChange = g.Sum(e => e.Bucket == "available" ? e.Amount : 0m),
                        HeldChange = g.Sum(e => e.Bucket == "held" ? e.Amount : 0m)
                    };
        var rows = await query.OrderByDescending(x => x.At).ThenByDescending(x => x.TransactionId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = rows.Select(x => new WalletTransaction(
            x.TransactionId, x.PaymentId, x.Operation, x.At,
            x.AvailableChange, x.HeldChange)).ToList();
        return Ok(new WalletHistory(page, pageSize, items));
    }
}

public sealed record WalletBalance(decimal Available, decimal Held, string Currency);
public sealed record WalletTransaction(Guid TransactionId, Guid? PaymentId, string Operation, DateTimeOffset At, decimal AvailableChange, decimal HeldChange);
public sealed record WalletHistory(int Page, int PageSize, IReadOnlyList<WalletTransaction> Items);

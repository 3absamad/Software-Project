using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules.Messaging.Notifications;
using PayLink.Modules.Messaging.Reconciliation;

namespace PayLink.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class MessagingController(PayLinkDbContext db) : ControllerBase
{
    [HttpGet("notifications")]
    public async Task<IActionResult> Inbox(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Forbid();

        var account = id.ToString();
        return Ok(await db.Set<NotificationDelivery>().AsNoTracking()
            .Where(n => n.Recipient == account)
            .OrderByDescending(n => n.CreatedAt).Take(100)
            .Select(n => new { n.Id, n.PaymentId, n.Channel, n.Body, n.Status, n.Attempts, n.CreatedAt })
            .ToListAsync(ct));
    }

    [Authorize(Roles = "Support,Admin")]
    [HttpGet("support/reconciliations/alerts")]
    public async Task<IActionResult> Alerts(CancellationToken ct)
    {
        var alerts = from finding in db.Set<ReconciliationFindingEntity>()
                     join batch in db.Set<ReconciliationBatchEntity>() on finding.BatchId equals batch.Id
                     where finding.Type != ReconciliationFindingType.LateResultApplied
                     orderby batch.CreatedAt descending
                     select new
                     {
                         finding.BatchId,
                         batch.BillerCode,
                         batch.SettlementDate,
                         finding.Reference,
                         finding.Type,
                         finding.Details,
                         Critical = finding.Type == ReconciliationFindingType.StateConflict
                     };
        return Ok(await alerts.Take(100).ToListAsync(ct));
    }
}

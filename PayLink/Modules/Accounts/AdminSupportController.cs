using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayLink.Modules.Accounts.Audit;
using PayLink.Data;
using PayLink.Contracts;
using PayLink.Modules.Accounts.Fraud;

namespace PayLink.Modules.Accounts;

public sealed record VerificationRequest(bool? IsVerified);
public sealed record LimitsRequest(decimal Minimum, decimal Maximum, decimal BasicDaily, decimal VerifiedDaily, int MaxAttempts, int WindowSeconds, int BlockMinutes);

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[ValidateAntiForgeryToken]
public sealed class AdminAccountsController(PayLinkDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpPatch("accounts/{id:guid}/verification")]
    public async Task<IActionResult> Verify(Guid id, VerificationRequest request, CancellationToken ct)
    {
        if (request.IsVerified is null) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await db.Set<Account>().FromSqlInterpolated($"SELECT * FROM [accounts] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);
        if (account is null) return NotFound();
        if (account.Role != AccountRole.Customer) return BadRequest();
        var profile = await db.Set<CustomerProfile>().SingleOrDefaultAsync(x => x.AccountId == id, ct);
        if (profile is null) return NotFound();
        var previous = profile.IsVerified;
        profile.IsVerified = request.IsVerified.Value;
        new AuditService(db).Record(new AuditItem(User.FindFirstValue(ClaimTypes.NameIdentifier)!, "verification", id.ToString(), $"{previous} -> {profile.IsVerified}", clock.GetUtcNow()), null, "Admin");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPut("limits")]
    public async Task<IActionResult> UpdateLimits(LimitsRequest request, CancellationToken ct)
    {
        static bool Money(decimal value) => value > 0 && value <= 9999999999999999.99m && decimal.Round(value, 2) == value;
        if (!Money(request.Minimum) || !Money(request.Maximum) || !Money(request.BasicDaily) || !Money(request.VerifiedDaily) ||
            request.Minimum > request.Maximum || request.BasicDaily < request.Minimum || request.VerifiedDaily < request.BasicDaily ||
            request.MaxAttempts <= 0 || request.WindowSeconds <= 0 || request.BlockMinutes <= 0)
            return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var limits = await db.Set<FraudLimits>().FromSqlRaw("SELECT * FROM [fraud_limits] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = 1").SingleAsync(ct);
        var previous = $"{limits.Minimum}/{limits.Maximum}/{limits.BasicDaily}/{limits.VerifiedDaily}/{limits.MaxAttempts}/{limits.WindowSeconds}/{limits.BlockMinutes}";
        limits.Minimum = request.Minimum;
        limits.Maximum = request.Maximum;
        limits.BasicDaily = request.BasicDaily;
        limits.VerifiedDaily = request.VerifiedDaily;
        limits.MaxAttempts = request.MaxAttempts;
        limits.WindowSeconds = request.WindowSeconds;
        limits.BlockMinutes = request.BlockMinutes;
        new AuditService(db).Record(new AuditItem(User.FindFirstValue(ClaimTypes.NameIdentifier)!, "limits_update", "1", $"{previous} -> {request}", clock.GetUtcNow()), null, "Admin");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/support/accounts")]
[Authorize(Roles = "Support")]
[ValidateAntiForgeryToken]
public sealed class SupportAccountsController(PayLinkDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpPost("{id:guid}/block")]
    public Task<IActionResult> Block(Guid id, CancellationToken ct) => ChangeBlock(id, true, ct);

    [HttpPost("{id:guid}/unblock")]
    public Task<IActionResult> Unblock(Guid id, CancellationToken ct) => ChangeBlock(id, false, ct);

    private async Task<IActionResult> ChangeBlock(Guid id, bool blocked, CancellationToken ct)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString()) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await db.Set<Account>().FromSqlInterpolated($"SELECT * FROM [accounts] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);
        if (account is null) return NotFound();
        if (account.Role is AccountRole.Admin or AccountRole.Support) return BadRequest();
        var previous = account.IsBlocked;
        account.IsBlocked = blocked;
        account.BlockedUntil = null;
        if (!blocked) account.VelocityResetAt = clock.GetUtcNow();
        new AuditService(db).Record(new AuditItem(User.FindFirstValue(ClaimTypes.NameIdentifier)!, blocked ? "block" : "unblock", id.ToString(), $"support_action: {previous} -> {blocked}", clock.GetUtcNow()), null, "Support");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}

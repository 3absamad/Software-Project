using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PayLink.Modules.Accounts.Wallet;

public sealed record TopUpRequest(decimal Amount, TopUpSource? Source, Guid? CustomerAccountId);

[ApiController]
[Authorize(Roles = "Customer,Agent")]
[Route("api/v1/wallet/top-ups")]
public sealed class WalletTopUpsController(WalletTopUpService service) : ControllerBase
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TopUp(TopUpRequest request, [FromHeader(Name = "Idempotency-Key")] string? key, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
            return Unauthorized();
        if (!Guid.TryParse(key, out var requestId) || request.Source is null || (request.Source == TopUpSource.AgentCash && request.CustomerAccountId is null))
            return Problem(statusCode: 400, title: "invalid_top_up");
        try
        {
            var id = await service.TopUpAsync(actor, request.CustomerAccountId ?? actor, requestId, request.Amount, request.Source.Value, ct);
            return Ok(new { transactionId = id });
        }
        catch (ArgumentException ex) { return Problem(statusCode: 400, title: ex.Message); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) when (ex.Message == "top_up_key_mismatch") { return Problem(statusCode: 409, title: ex.Message); }
    }
}

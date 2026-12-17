using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PayLink.Modules.Checkout.Pricing;

namespace PayLink.Modules.Checkout.Controllers;

[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
public sealed class PricingAdminController(PricingService pricing) : ControllerBase
{
    [HttpPut("fees/{serviceCode}")]
    [ProducesResponseType(typeof(FeeRule), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UpdateFeeRule(
        string serviceCode,
        [FromBody] UpdateFeeRuleRequest request,
        CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
        {
            return Unauthorized();
        }

        try
        {
            var updated = await pricing.UpdateFeeRuleAsync(serviceCode, request, actorId, ct);
            return Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid_fee_rule", detail: ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "dependency_unavailable", detail: ex.Message);
        }
    }

    [HttpPut("promotions/{billerCode}")]
    [ProducesResponseType(typeof(Promotion), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UpdatePromotion(
        string billerCode,
        [FromBody] UpdatePromotionRequest request,
        CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId))
        {
            return Unauthorized();
        }

        try
        {
            var updated = await pricing.UpdatePromotionAsync(billerCode, request, actorId, ct);
            return Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid_promotion", detail: ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "dependency_unavailable", detail: ex.Message);
        }
    }
}

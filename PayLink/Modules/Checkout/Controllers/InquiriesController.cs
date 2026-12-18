using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PayLink.Modules.Checkout.Payments;

namespace PayLink.Modules.Checkout.Controllers;

[ApiController]
[Route("api/v1/inquiries")]
[Authorize(Roles = "Customer,Agent")]
public sealed class InquiriesController(InquiryService inquiries) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CreateInquiryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create([FromBody] CreateInquiryRequest request, CancellationToken ct)
    {
        if (!TryGetCaller(out var callerId, out var role))
        {
            return Unauthorized();
        }

        try
        {
            var result = await inquiries.CreateAsync(callerId, string.Equals(role, "Agent", StringComparison.Ordinal), request, ct);
            return Ok(result);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "forbidden", detail: ex.Message);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "invalid_amount", detail: ex.Message);
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid_inquiry", detail: ex.Message);
        }
        catch (InvalidDataException ex)
        {
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "invalid_bill", detail: ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "biller_unavailable", detail: ex.Message);
        }
    }

    private bool TryGetCaller(out Guid accountId, out string role)
    {
        role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(rawId, out accountId);
    }
}

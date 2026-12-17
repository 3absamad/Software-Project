using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PayLink.Modules.Checkout.Payments;

namespace PayLink.Modules.Checkout.Controllers;

public sealed record CreatePaymentRequest(Guid InquiryId);

[ApiController]
[Route("api/v1")]
public sealed class PaymentsController(PaymentOrchestrator payments) : ControllerBase
{
    [HttpPost("payments")]
    [Authorize(Roles = "Customer,Agent")]
    [ProducesResponseType(typeof(PaymentApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(PaymentApiResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(PaymentApiResponse), StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(PaymentApiResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Pay(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        if (!TryGetCaller(out var callerId, out _))
        {
            return Unauthorized();
        }

        if (request.InquiryId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid_inquiry", detail: "InquiryId is required.");
        }

        try
        {
            var result = await payments.ExecutePaymentAsync(callerId, request.InquiryId, idempotencyKey ?? string.Empty, ct);
            if (!result.IsProblem)
            {
                return StatusCode(result.StatusCode, result.Body);
            }

            return Problem(statusCode: result.StatusCode, title: result.ErrorCode, detail: result.ErrorDetail);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "dependency_unavailable", detail: ex.Message);
        }
    }

    [HttpGet("payments/{reference}")]
    [Authorize(Roles = "Customer,Agent,Support,Admin")]
    [ProducesResponseType(typeof(PaymentApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStatus(string reference, CancellationToken ct)
    {
        if (!TryGetCaller(out var callerId, out var role))
        {
            return Unauthorized();
        }

        try
        {
            var status = await payments.GetPaymentStatusAsync(callerId, role, reference, ct);
            return status is null
                ? Problem(statusCode: StatusCodes.Status404NotFound, title: "payment_not_found")
                : Ok(status);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "forbidden", detail: ex.Message);
        }
    }

    [HttpGet("support/payments/{reference}/history")]
    [Authorize(Roles = "Support")]
    [ProducesResponseType(typeof(PaymentHistoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSupportHistory(string reference, CancellationToken ct)
    {
        var history = await payments.GetPaymentHistoryAsync(reference, ct);
        return history is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "payment_not_found")
            : Ok(history);
    }

    private bool TryGetCaller(out Guid accountId, out string role)
    {
        role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(rawId, out accountId);
    }
}

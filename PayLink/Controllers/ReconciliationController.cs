using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PayLink.Modules.Messaging.Reconciliation;
using System.Text;

namespace PayLink.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class ReconciliationController(IReconciliationService? reconciliation = null) : ControllerBase
{
    private const long MaximumFileBytes = 5 * 1024 * 1024;

    [HttpPost("admin/reconciliations")]
    [Authorize(Roles = "Admin")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumFileBytes)]
    public async Task<ActionResult<ReconciliationReport>> Upload(
        [FromForm] SettlementUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (reconciliation is null)
            return Problem(statusCode: 503, title: "Payment processing is unavailable.");

        if (request.File is null || request.File.Length == 0)
            return BadRequest("A non-empty CSV file is required.");
        if (request.File.Length > MaximumFileBytes)
            return BadRequest("The CSV file exceeds the 5 MiB limit.");

        using var reader = new StreamReader(request.File.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var csv = await reader.ReadToEndAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(csv) || string.IsNullOrWhiteSpace(request.BillerCode)
            || request.BillerCode.Trim().Length > 80 || request.SettlementDate == default)
            return BadRequest("Provide a biller, settlement date and non-empty CSV.");

        var report = await reconciliation.ReconcileAsync(
            new SettlementUpload(request.BillerCode, request.SettlementDate, request.IsComplete, csv), cancellationToken);
        return report.Status == ReconciliationStatus.Rejected ? UnprocessableEntity(report) : Ok(report);
    }

    [HttpGet("support/reconciliations/{id:guid}")]
    [Authorize(Roles = "Support,Admin")]
    public async Task<ActionResult<ReconciliationReport>> Get(Guid id, CancellationToken cancellationToken)
    {
        if (reconciliation is null)
            return Problem(statusCode: 503, title: "Payment processing is unavailable.");

        var report = await reconciliation.FindAsync(id, cancellationToken);
        return report is null ? NotFound() : Ok(report);
    }
}

public sealed class SettlementUploadRequest
{
    [FromForm(Name = "billerCode")]
    public string BillerCode { get; set; } = string.Empty;

    [FromForm(Name = "settlementDate")]
    public DateOnly SettlementDate { get; set; }

    [FromForm(Name = "isComplete")]
    public bool IsComplete { get; set; }

    [FromForm(Name = "file")]
    public IFormFile? File { get; set; }
}

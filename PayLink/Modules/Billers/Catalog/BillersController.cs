using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PayLink.Modules.Billers.Catalog;

[ApiController]
[Authorize]
[Route("api/v1/billers")]
public sealed class BillersController(IBillerCatalog catalog) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BillerInfo>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BillerInfo>>> List(CancellationToken ct) =>
        Ok(await catalog.ListAsync(ct));

    [HttpGet("{code}/services")]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceInfo>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ServiceInfo>>> Services(string code, CancellationToken ct)
    {
        var biller = await catalog.FindAsync(code, ct);
        if (biller is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Biller unavailable.");

        return Ok(biller.Services);
    }
}

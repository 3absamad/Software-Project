using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Catalog.Admin;

[ApiController]
[Authorize]
[TypeFilter(typeof(CatalogAdminAccess))]
[Route("api/v1/admin")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
public sealed class CatalogAdminController(ICatalogWriteStore store, IAudit audit, TimeProvider clock)
    : ControllerBase
{
    [HttpPost("billers")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddBiller(CreateBiller request, CancellationToken ct)
    {
        if (!CatalogRules.ValidCode(request.Code) || !CatalogRules.ValidText(request.Name, 150)
            || request.Protocol is not { } protocol || !Enum.IsDefined(protocol) || request.TimeoutSeconds is <= 0)
            return Invalid("Invalid biller code, name, protocol or timeout.");
        if (request.Service is { } initial && !CatalogRules.ValidService(initial))
            return Invalid("Invalid initial service or input fields.");

        if (await store.FindBillerAsync(request.Code, ct) is not null)
            return Duplicate();
        var biller = new Biller
        {
            Id = Guid.NewGuid(),
            Code = request.Code,
            Name = request.Name.Trim(),
            Protocol = protocol,
            Status = CatalogStatus.ACTIVE,
            CreatedAt = clock.GetUtcNow()
        };
        // An omitted timeout uses the mapped database default.
        if (request.TimeoutSeconds is { } seconds)
            biller.TimeoutSeconds = seconds;

        if (request.Service is { } service)
        {
            if (await store.FindServiceAsync(service.Code, ct) is not null)
                return Duplicate();
            biller.Services.Add(NewService(biller.Id, service));
            Record("Service.Created", service.Code, $"Created service for {biller.Code}.");
        }

        store.Add(biller);
        Record("Biller.Created", biller.Code, "Created active biller.");
        return await SaveAsync(ct, created: true);
    }

    [HttpPatch("billers/{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EditBiller(string code, UpdateBiller request, CancellationToken ct)
    {
        if (request == new UpdateBiller()
            || request.Name is not null && !CatalogRules.ValidText(request.Name, 150)
            || request.Protocol is { } protocol && !Enum.IsDefined(protocol)
            || request.Status is { } status && !Enum.IsDefined(status) || request.TimeoutSeconds is <= 0)
            return Invalid("Supply a valid biller change.");

        var biller = await store.FindBillerAsync(code, ct);
        if (biller is null)
            return Missing();

        var before = biller.Status;
        biller.Name = request.Name?.Trim() ?? biller.Name;
        biller.Protocol = request.Protocol ?? biller.Protocol;
        biller.TimeoutSeconds = request.TimeoutSeconds ?? biller.TimeoutSeconds;
        biller.Status = request.Status ?? biller.Status;
        Record("Biller.Updated", biller.Code, $"Updated biller. Status {before} to {biller.Status}.");
        return await SaveAsync(ct);
    }

    [HttpPost("billers/{code}/services")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddService(string code, CreateService request, CancellationToken ct)
    {
        if (!CatalogRules.ValidService(request))
            return Invalid("Invalid service, amount range or input fields.");
        var biller = await store.FindBillerAsync(code, ct);
        if (biller is null)
            return Missing();
        if (await store.FindServiceAsync(request.Code, ct) is not null)
            return Duplicate();

        store.Add(NewService(biller.Id, request));
        Record("Service.Created", request.Code, $"Created service for {biller.Code}.");
        return await SaveAsync(ct, created: true);
    }

    [HttpPatch("services/{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EditService(string code, UpdateService request, CancellationToken ct)
    {
        if (request == new UpdateService()
            || request.Name is not null && !CatalogRules.ValidText(request.Name, 150)
            || request.Status is { } status && !Enum.IsDefined(status)
            || request.Fields is not null && !CatalogRules.ValidFields(request.Fields))
            return Invalid("Supply a valid service change.");

        var service = await store.FindServiceAsync(code, ct);
        if (service is null)
            return Missing();
        var minimum = request.MinAmount ?? service.MinAmount;
        var maximum = request.MaxAmount ?? service.MaxAmount;
        if (!CatalogRules.ValidAmounts(minimum, maximum))
            return Invalid("Invalid amount range. Use positive amounts with at most two decimal places.");

        var before = service.Status;
        service.Name = request.Name?.Trim() ?? service.Name;
        service.MinAmount = minimum;
        service.MaxAmount = maximum;
        service.Status = request.Status ?? service.Status;
        if (request.Fields is { } fields)
            SetFields(service, fields);
        Record("Service.Updated", service.Code, $"Updated service. Status {before} to {service.Status}.");
        return await SaveAsync(ct);
    }

    private BillerService NewService(Guid billerId, CreateService request)
    {
        var service = new BillerService
        {
            Id = Guid.NewGuid(),
            BillerId = billerId,
            Code = request.Code,
            Name = request.Name.Trim(),
            MinAmount = request.MinAmount,
            MaxAmount = request.MaxAmount,
            Status = CatalogStatus.ACTIVE,
            CreatedAt = clock.GetUtcNow()
        };
        SetFields(service, request.Fields);
        return service;
    }

    private void SetFields(BillerService service, IReadOnlyList<InputFieldInfo> fields)
    {
        // A supplied array replaces the schema. Retain matching rows and their identities.
        var previous = service.Fields.ToDictionary(f => f.FieldName, StringComparer.OrdinalIgnoreCase);
        foreach (var input in fields)
        {
            if (!previous.Remove(input.FieldName, out var field))
            {
                field = new ServiceInputField
                {
                    ServiceId = service.Id,
                    FieldName = input.FieldName,
                    FieldLabel = input.FieldLabel.Trim(),
                    FieldType = input.FieldType.Trim()
                };
                service.Fields.Add(field);
            }

            field.FieldLabel = input.FieldLabel.Trim();
            field.FieldType = input.FieldType.Trim();
            field.ValidationRegex = input.ValidationRegex;
            field.IsRequired = input.IsRequired;
        }

        foreach (var obsolete in previous.Values)
        {
            service.Fields.Remove(obsolete);
            store.Remove(obsolete);
        }
    }

    private void Record(string action, string code, string reason) =>
        audit.Record(new AuditItem(User.FindFirstValue(ClaimTypes.NameIdentifier)!, action, code, reason, clock.GetUtcNow()));

    private async Task<IActionResult> SaveAsync(CancellationToken ct, bool created = false)
    {
        if (!await store.TrySaveAsync(ct))
            return Duplicate();

        return created ? StatusCode(StatusCodes.Status201Created) : NoContent();
    }

    private ObjectResult Invalid(string title) => Problem(statusCode: StatusCodes.Status400BadRequest, title: title);
    private ObjectResult Missing() => Problem(statusCode: StatusCodes.Status404NotFound, title: "Catalog entry not found.");
    private ObjectResult Duplicate() => Problem(statusCode: StatusCodes.Status409Conflict, title: "Catalog code already exists.");
}

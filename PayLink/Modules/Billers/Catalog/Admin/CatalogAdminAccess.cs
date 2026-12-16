using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Catalog.Admin;

// Run after authentication and before model binding so even malformed, forbidden writes are audited.
public sealed class CatalogAdminAccess(ICatalogWriteStore store, IAudit audit, TimeProvider clock)
    : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var identified = Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            && id != Guid.Empty;
        if (identified && http.User.IsInRole("Admin"))
            return;

        var target = context.RouteData.Values["action"]?.ToString() ?? "Catalog";
        audit.Record(new AuditItem(identified ? id.ToString() : "unknown", "Catalog.AccessDenied",
            target, "Catalog changes require an identified administrator.", clock.GetUtcNow()));
        var saved = await store.TrySaveAsync(http.RequestAborted);
        context.Result = new StatusCodeResult(saved ? StatusCodes.Status403Forbidden : StatusCodes.Status503ServiceUnavailable);
    }
}

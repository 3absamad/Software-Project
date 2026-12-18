using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PayLink.Modules.Accounts;

[ApiController]
[Route("api/v1/sessions")]
public sealed class SessionsController(AccountService accounts) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(Credentials request, CancellationToken ct)
    {
        var account = await accounts.AuthenticateAsync(request.Phone, request.Password, ct);
        if (account is null)
            return Problem(statusCode: 401, title: "invalid_credentials");
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Role, account.Role.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return Ok(new AccountResponse(account.Id, account.Phone, account.Role.ToString()));
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace PayLink.Modules.Accounts;

public sealed record Credentials([Required, StringLength(32)] string Phone, [Required, StringLength(128)] string Password);
public sealed record AccountResponse(Guid Id, string Phone, string Role);

[ApiController]
[Route("api/v1/accounts")]
public sealed class AccountsController(AccountService accounts) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(Credentials request, CancellationToken ct)
    {
        try
        {
            var account = await accounts.RegisterAsync(request.Phone, request.Password, ct);
            return StatusCode(201, new AccountResponse(account.Id, account.Phone, account.Role.ToString()));
        }
        catch (ArgumentException ex)
        {
            return Problem(statusCode: 400, title: ex.Message);
        }
        catch (InvalidOperationException ex) when (ex.Message == "phone_exists")
        {
            return Problem(statusCode: 409, title: "phone_exists");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Problem(statusCode: 409, title: "phone_exists");
        }
    }
}

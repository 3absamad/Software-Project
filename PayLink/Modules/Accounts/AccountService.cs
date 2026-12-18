
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Modules.Accounts;

public sealed class AccountService(
    PayLinkDbContext db,
    IPasswordHasher<Account> passwordHasher,
    TimeProvider clock)
{
    public async Task<Account> RegisterAsync(
        string phone,
        string password,
        CancellationToken ct)
    {
        phone = phone.Trim();

        if (phone.Length < 8 ||
            phone.Length > 15 ||
            !phone.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("invalid_phone");
        }

        if (password.Length < 8 || password.Length > 128)
        {
            throw new ArgumentException("invalid_password");
        }

        if (await db.Set<Account>()
            .AnyAsync(x => x.Phone == phone, ct))
        {
            throw new InvalidOperationException("phone_exists");
        }

        var account = new Account
        {
            Id = Guid.NewGuid(),
            Phone = phone,
            Role = AccountRole.Customer,
            IsBlocked = false,
            CreatedAt = clock.GetUtcNow()
        };

        account.PasswordHash =
            passwordHasher.HashPassword(account, password);

        db.Set<Account>().Add(account);

        db.Set<CustomerProfile>().Add(
            new CustomerProfile
            {
                AccountId = account.Id,
                IsVerified = false
            });

        db.Set<WalletAccount>().Add(
            new WalletAccount
            {
                Id = account.Id
            });

        await db.SaveChangesAsync(ct);

        return account;
    }

    public async Task<Account?> AuthenticateAsync(
        string phone,
        string password,
        CancellationToken ct)
    {
        var account = await db.Set<Account>()
            .SingleOrDefaultAsync(
                x => x.Phone == phone.Trim(), ct);

        if (account is null || account.IsBlocked)
            return null;

        var result = passwordHasher.VerifyHashedPassword(
            account,
            account.PasswordHash,
            password);

        if (result == PasswordVerificationResult.Failed)
            return null;

        if (result ==
            PasswordVerificationResult.SuccessRehashNeeded)
        {
            account.PasswordHash =
                passwordHasher.HashPassword(account, password);

            await db.SaveChangesAsync(ct);
        }

        return account;
    }
}

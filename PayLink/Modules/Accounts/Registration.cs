
using Microsoft.AspNetCore.Identity;
using PayLink.Contracts;
using PayLink.Modules.Accounts;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Modules;

public static class AccountsRegistration
{
    public static IServiceCollection AddAccounts(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IWallet, WalletService>();

        services.AddScoped<AccountService>();

        services.AddScoped<
            IPasswordHasher<Account>,
            PasswordHasher<Account>>();

        return services;
    }
}



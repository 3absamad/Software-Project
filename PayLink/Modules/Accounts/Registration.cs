using PayLink.Contracts;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Modules;
public static class AccountsRegistration
{
    public static IServiceCollection AddAccounts(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IWallet, WalletService>();
        return services;
    }
}

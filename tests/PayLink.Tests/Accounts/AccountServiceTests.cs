
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Data;
using PayLink.Modules;
using PayLink.Modules.Accounts;
using PayLink.Modules.Accounts.Wallet;

namespace PayLink.Tests.Accounts;

public sealed class AccountServiceTests
{
    private static async Task RunAsync(
        Func<AccountService, PayLinkDbContext, Task> test)
    {
        var connection =
            Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL")
            ?? throw new InvalidOperationException(
                "Set PAYLINK_TEST_SQL.");

        var builder = new SqlConnectionStringBuilder(connection)
        {
            InitialCatalog =
                "PayLink_M1_Test_" + Guid.NewGuid().ToString("N")
        };

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddSingleton(TimeProvider.System);

        services.AddDbContext<PayLinkDbContext>(
            o => o.UseSqlServer(builder.ConnectionString));

        services.AddAccounts(
            new ConfigurationBuilder().Build());

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<PayLinkDbContext>();

        var service = scope.ServiceProvider
            .GetRequiredService<AccountService>();

        try
        {
            await db.Database.EnsureCreatedAsync();
            await test(service, db);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public Task Registration_creates_customer_and_wallet()
        => RunAsync(async (service, db) =>
        {
            var account = await service.RegisterAsync(
                "01012345678", "TestPassword123!", default);

            Assert.Equal(AccountRole.Customer, account.Role);
            Assert.False(account.IsBlocked);
            Assert.NotEmpty(account.PasswordHash);

            Assert.NotEqual(
                "TestPassword123!", account.PasswordHash);

            Assert.True(await db.Set<CustomerProfile>()
                .AnyAsync(x => x.AccountId == account.Id));

            Assert.True(await db.Set<WalletAccount>()
                .AnyAsync(x => x.Id == account.Id));

            Assert.Equal(0m, await db.Set<LedgerEntry>()
                .Where(x => x.AccountId == account.Id)
                .SumAsync(x => x.Amount));
        });

    [Fact]
    public Task Duplicate_phone_is_rejected()
        => RunAsync(async (service, db) =>
        {
            await service.RegisterAsync(
                "01012345678", "TestPassword123!", default);

            var error =
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => service.RegisterAsync(
                        "01012345678",
                        "AnotherPassword123!",
                        default));

            Assert.Equal("phone_exists", error.Message);
            Assert.Equal(1, await db.Set<Account>().CountAsync());
        });

    [Fact]
    public Task Correct_password_authenticates_customer()
        => RunAsync(async (service, db) =>
        {
            var account = await service.RegisterAsync(
                "01012345678", "TestPassword123!", default);

            var result = await service.AuthenticateAsync(
                "01012345678", "TestPassword123!", default);

            Assert.NotNull(result);
            Assert.Equal(account.Id, result.Id);
        });

    [Fact]
    public Task Incorrect_password_is_rejected()
        => RunAsync(async (service, db) =>
        {
            await service.RegisterAsync(
                "01012345678", "TestPassword123!", default);

            var result = await service.AuthenticateAsync(
                "01012345678", "WrongPassword123!", default);

            Assert.Null(result);
        });

    [Fact]
    public Task Blocked_account_cannot_authenticate()
        => RunAsync(async (service, db) =>
        {
            var account = await service.RegisterAsync(
                "01012345678", "TestPassword123!", default);

            account.IsBlocked = true;
            await db.SaveChangesAsync();

            var result = await service.AuthenticateAsync(
                "01012345678", "TestPassword123!", default);

            Assert.Null(result);
        });

    [Theory]
    [InlineData("abc", "TestPassword123!")]
    [InlineData("01012345678", "123")]
    public Task Invalid_registration_is_rejected(
        string phone, string password)
        => RunAsync(async (service, db) =>
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => service.RegisterAsync(
                    phone, password, default));

            Assert.Equal(0, await db.Set<Account>().CountAsync());
        });
}

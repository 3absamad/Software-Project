using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules;

namespace PayLink.Tests.Accounts;

public class ConditionalHoldTests
{
    [Fact]
    public async Task Concurrent_holds_cannot_spend_the_same_balance()
    {
        var connection = Environment.GetEnvironmentVariable("PAYLINK_TEST_SQL")
            ?? throw new InvalidOperationException("Set PAYLINK_TEST_SQL to a local test SQL Server connection.");
        var builder = new SqlConnectionStringBuilder(connection)
        {
            InitialCatalog = "PayLink_M1_Test_" + Guid.NewGuid().ToString("N")
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<PayLinkDbContext>(o => o.UseSqlServer(builder.ConnectionString));
        services.AddAccounts(new ConfigurationBuilder().Build());
        services.AddScoped<IWalletRaceFixture, WalletRaceFixture>();
        await using var provider = services.BuildServiceProvider();
        var accountId = Guid.NewGuid();
        await using var setup = provider.CreateAsyncScope();
        var db = setup.ServiceProvider.GetRequiredService<PayLinkDbContext>();
        try
        {
            // The baseline has no wallet implementation. This assertion is a
            // prerequisite, not evidence of a failed concurrency invariant.
            Assert.NotNull(setup.ServiceProvider.GetService<IWallet>());
            await db.Database.EnsureCreatedAsync();
            // Fixture contract for the next checkpoint: seed a real account and
            // balanced 500 EGP ledger credit using the wallet's production mappings.
            var fixture = setup.ServiceProvider.GetRequiredService<IWalletRaceFixture>();
            await fixture.SeedAsync(accountId, 500m);
            Assert.Equal((500m, 0m), await fixture.ReadAsync(accountId));
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var arrivals = 0;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            async Task<Decision> Reserve()
            {
                await using var scope = provider.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
                var wallet = scope.ServiceProvider.GetRequiredService<IWallet>();
                await using var tx = await context.Database.BeginTransactionAsync(timeout.Token);
                if (Interlocked.Increment(ref arrivals) == 2) ready.TrySetResult();
                await start.Task.WaitAsync(timeout.Token);
                var id = Guid.NewGuid();
                var order = new Order(id, id.ToString(), accountId, null,
                    "ElectroCo", "electricity", "1234567890", new Quote(397.50m, 2.50m, 0m));
                var result = await wallet.TryHoldAsync(order, timeout.Token);
                await context.SaveChangesAsync(timeout.Token);
                await tx.CommitAsync(timeout.Token);
                return result;
            }
            var first = Reserve();
            var second = Reserve();
            await ready.Task.WaitAsync(timeout.Token);
            start.TrySetResult();
            var results = await Task.WhenAll(first, second);
            Assert.Single(results, x => x.Allowed);
            Assert.Single(results, x => !x.Allowed);
            var balances = await fixture.ReadAsync(accountId);
            Assert.Equal(100m, balances.Available);
            Assert.Equal(400m, balances.Held);
        }
        finally
        {
            // Only the randomly named disposable test database can be deleted.
            await db.Database.EnsureDeletedAsync();
        }
    }
}

// Test-only fixture boundary. Implement and register in the next checkpoint,
// using real EF mappings; never register it in production.
public interface IWalletRaceFixture
{
    Task SeedAsync(Guid accountId, decimal amount);
    Task<(decimal Available, decimal Held)> ReadAsync(Guid accountId);
}

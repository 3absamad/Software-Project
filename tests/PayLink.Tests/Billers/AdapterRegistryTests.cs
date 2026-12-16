using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.Modules;
using PayLink.Modules.Billers.Integration;
using PayLink.Modules.Billers.Integration.AquaCo;

namespace PayLink.Tests.Billers;

public class AdapterRegistryTests
{
    [Fact]
    public void Configured_biller_code_resolves_its_adapter_without_a_default_fallback()
    {
        // Use a different biller code to catch registrations hard-coded to "AquaCo".
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Billers:Adapters:WaterPilot"] = "AquaCo"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddBillers(configuration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var adapter = scope.ServiceProvider.GetKeyedService<IPaymentResponseAdapter>("WaterPilot");

        Assert.IsType<AquaCoAdapter>(adapter);
        Assert.Null(scope.ServiceProvider.GetKeyedService<IPaymentResponseAdapter>("UnknownBiller"));
    }
}

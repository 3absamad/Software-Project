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

    [Theory]
    [InlineData("UnknownAdapter")]
    [InlineData(" ")]
    [InlineData("PayLink.Modules.Billers.Integration.AquaCo.AquaCoAdapter")]
    public void Invalid_adapter_names_are_rejected_during_registration(string name)
    {
        const string path = "Billers:Adapters:WaterPilot";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [path] = name })
            .Build();
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddBillers(configuration));

        Assert.Contains(path, error.Message);
    }

    [Fact]
    public void Two_configured_codes_can_share_an_adapter_without_exposing_its_name_as_a_code()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Billers:Adapters:NorthWater"] = "AquaCo",
                ["Billers:Adapters:SouthWater"] = "aquaco"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddBillers(configuration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<AquaCoAdapter>(scope.ServiceProvider.GetKeyedService<IPaymentResponseAdapter>("NorthWater"));
        Assert.IsType<AquaCoAdapter>(scope.ServiceProvider.GetKeyedService<IPaymentResponseAdapter>("SouthWater"));
        Assert.Null(scope.ServiceProvider.GetKeyedService<IPaymentResponseAdapter>("AquaCo"));
    }
}

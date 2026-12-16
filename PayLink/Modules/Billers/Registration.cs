using PayLink.Modules.Billers.Integration;
using PayLink.Modules.Billers.Integration.AquaCo;

namespace PayLink.Modules;

public static class BillersRegistration
{
    public static IServiceCollection AddBillers(this IServiceCollection services, IConfiguration configuration)
    {
        var adapterTypes = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            ["AquaCo"] = typeof(AquaCoAdapter)
        };

        foreach (var mapping in configuration.GetSection("Billers:Adapters").GetChildren())
        {
            if (string.IsNullOrWhiteSpace(mapping.Key) || string.IsNullOrWhiteSpace(mapping.Value)
                || !adapterTypes.TryGetValue(mapping.Value, out var adapterType))
                throw new InvalidOperationException($"Invalid biller adapter mapping at '{mapping.Path}'.");

            services.AddKeyedScoped(typeof(IPaymentResponseAdapter), mapping.Key, adapterType);
        }

        return services;
    }
}

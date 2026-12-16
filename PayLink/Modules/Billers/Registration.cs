using System.Reflection;
using PayLink.Modules.Billers.Catalog;
using PayLink.Modules.Billers.Catalog.Admin;
using PayLink.Modules.Billers.Integration;

namespace PayLink.Modules;

public static class BillersRegistration
{
    public static IServiceCollection AddBillers(this IServiceCollection services, IConfiguration configuration)
    {
        var adapterTypes = DiscoverResponseAdapters();

        foreach (var mapping in configuration.GetSection("Billers:Adapters").GetChildren())
        {
            if (string.IsNullOrWhiteSpace(mapping.Key) || string.IsNullOrWhiteSpace(mapping.Value)
                || !adapterTypes.TryGetValue(mapping.Value, out var adapterType))
                throw new InvalidOperationException($"Invalid biller adapter mapping at '{mapping.Path}'.");

            services.AddKeyedScoped(typeof(IPaymentResponseAdapter), mapping.Key, adapterType);
        }

        services.AddScoped<IBillerCatalog, BillerCatalog>();
        services.AddScoped<ICatalogWriteStore, CatalogWriteStore>();
        return services;
    }

    private static Dictionary<string, Type> DiscoverResponseAdapters()
    {
        var adapters = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
        var contract = typeof(IPaymentResponseAdapter);

        // Only opt-in implementations from this assembly can be selected by configuration.
        foreach (var type in contract.Assembly.GetTypes())
        {
            var adapter = type.GetCustomAttribute<ResponseAdapterAttribute>();
            if (adapter is null)
                continue;

            if (type.IsAbstract || type.ContainsGenericParameters || !contract.IsAssignableFrom(type)
                || string.IsNullOrWhiteSpace(adapter.Name))
                throw new InvalidOperationException($"Invalid response adapter declaration on '{type.FullName}'.");

            if (!adapters.TryAdd(adapter.Name, type))
                throw new InvalidOperationException($"Duplicate response adapter name '{adapter.Name}'.");
        }

        return adapters;
    }
}

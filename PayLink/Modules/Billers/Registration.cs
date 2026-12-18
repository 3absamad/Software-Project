using System.Reflection;
using PayLink.Contracts;
using PayLink.Modules.Billers.Catalog;
using PayLink.Modules.Billers.Catalog.Admin;
using PayLink.Modules.Billers.Integration;
using PayLink.Modules.Billers.Integration.TopUpNet;

namespace PayLink.Modules;

public static class BillersRegistration
{
    public static IServiceCollection AddBillers(this IServiceCollection services, IConfiguration configuration)
    {
        var adapterTypes = DiscoverResponseAdapters();

        var clients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mapping in configuration.GetSection("Billers:Adapters").GetChildren())
        {
            if (string.IsNullOrWhiteSpace(mapping.Key) || string.IsNullOrWhiteSpace(mapping.Value)
                || !adapterTypes.TryGetValue(mapping.Value, out var adapterType))
                throw new InvalidOperationException($"Invalid biller adapter mapping at '{mapping.Path}'.");

            services.AddKeyedScoped(typeof(IPaymentResponseAdapter), mapping.Key, adapterType);
            if (!typeof(IBillerTransport).IsAssignableFrom(adapterType))
                continue;

            services.AddKeyedScoped(typeof(IBillerTransport), mapping.Key, adapterType);
            var name = adapterType.GetCustomAttribute<ResponseAdapterAttribute>()!.Name;
            if (clients.Add(name))
            {
                services.AddHttpClient(name, client =>
                {
                    var url = configuration[$"Billers:{name}:BaseUrl"] ?? $"http://{name.ToLowerInvariant()}:8080/";
                    client.BaseAddress = new Uri(url);
                    client.Timeout = TimeSpan.FromSeconds(configuration.GetValue("Billers:TimeoutSeconds", 10));
                }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            }
        }

        services.AddScoped<Func<string, IBillerTransport?>>(sp => code => sp.GetKeyedService<IBillerTransport>(code));
        services.AddScoped<IBillers, BillerGateway>();
        services.AddScoped<ICallbackInbox, CallbackInbox>();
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

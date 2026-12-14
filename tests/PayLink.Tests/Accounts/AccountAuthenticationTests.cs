using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PayLink.Modules;
using PayLink.Modules.Accounts;

namespace PayLink.Tests.Accounts;

public sealed class AccountAuthenticationTests
{
    [Fact]
    public void Cookie_configuration_uses_secure_defaults_for_local_demo()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAccounts(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.True(options.Cookie.HttpOnly);
        Assert.Equal("PayLink.Session", options.Cookie.Name);
        Assert.Equal(typeof(AccountCookieEvents), options.EventsType);
        Assert.Equal(TimeSpan.FromMinutes(30), options.ExpireTimeSpan);
    }

    [Theory]
    [InlineData(typeof(AccountsController), nameof(AccountsController.Register))]
    [InlineData(typeof(SessionsController), nameof(SessionsController.Login))]
    public void Anonymous_mutations_require_csrf(Type controller, string method)
    {
        Assert.NotNull(controller.GetMethod(method));
        Assert.Contains(controller.GetMethod(method)!.GetCustomAttributes(true), x => x is ValidateAntiForgeryTokenAttribute);
    }
}

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ProjectDoomsdayServer.ApiTests.TestSupport;

public sealed class ConfigurableWebApplicationFactory(
    string environmentName,
    IReadOnlyDictionary<string, string?> settings,
    Action<IServiceCollection>? configureServices = null
) : WebApplicationFactory<Program>
{
    public IServiceCollection? RegisteredServices { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environmentName);
        foreach (var setting in settings)
        {
            builder.UseSetting(setting.Key, setting.Value);
        }

        builder.ConfigureTestServices(services =>
        {
            RegisteredServices = services;
            configureServices?.Invoke(services);
        });
    }
}

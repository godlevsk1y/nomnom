using JasperFx.CodeGeneration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace CatalogService.Core.Messaging;

public static class WolverineConfiguration
{
    public static void AddWolverine(this IHostBuilder host, IConfiguration configuration)
    {
        var rabbitMqConnectionString = configuration.GetConnectionString(ConnectionStringNames.RabbitMq)
            ?? throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringNames.RabbitMq}' is required."
            );

        host.UseWolverine(opts =>
        {
            opts.ApplicationAssembly = typeof(WolverineConfiguration).Assembly;

            opts.CodeGeneration.TypeLoadMode = TypeLoadMode.Static;
            opts.Discovery.DisableConventionalDiscovery();

            opts.ConfigureRabbitMq(rabbitMqConnectionString);
        }, ExtensionDiscovery.ManualOnly);
    }
}

using CatalogService.Core.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CatalogService.Infrastructure.Postgres;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddPostgresInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(nameof(CatalogServiceDbContext));
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = new NpgsqlConnectionStringBuilder
            {
                Host = RequiredSetting(configuration, "Database:Host"),
                Database = RequiredSetting(configuration, "Database:Name"),
                Username = RequiredSetting(configuration, "Database:User"),
                Password = RequiredSetting(configuration, "Database:Password"),
                Timeout = 3,
                CommandTimeout = 3,
            }.ConnectionString;
        }

        services.AddSingleton<NpgsqlDataSource>(sp =>
        {
            var builder = new NpgsqlDataSourceBuilder(connectionString);
            builder.UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>());
            return builder.Build();
        });

        services.AddDbContext<CatalogServiceDbContext>((sp, options) =>
            options.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
        );

        services.AddScoped<IDbConnectionFactory, NpgsqlConnectionFactory>();

        return services;
    }

    private static string RequiredSetting(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"{key} is not configured.");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CatalogService.Infrastructure.Postgres;

public static class DatabaseRegistration
{
    public static IServiceCollection AddCatalogDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        string Required(string name) =>
            !string.IsNullOrWhiteSpace(configuration["Database:" + name])
                ? configuration["Database:" + name]!
                : throw new InvalidOperationException("Required setting Database:" + name + " is missing or empty.");

        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = Required("Host"),
            Database = Required("Name"),
            Username = Required("User"),
            Password = Required("Password"),
            Timeout = 3,
            CommandTimeout = 3,
            IncludeErrorDetail = false
        };
        services.AddSingleton(_ => NpgsqlDataSource.Create(connection.ConnectionString));
        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connection.ConnectionString));
        return services;
    }
}

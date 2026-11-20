using AuthService.Core.Database;
using AuthService.Core.Features.Accounts;
using AuthService.Core.Features.Sessions;
using AuthService.Infrastructure.Postgres.Repositories;
using AuthService.Infrastructure.Postgres.Transactions;
using Godleback.Shared.Core.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AuthService.Infrastructure.Postgres;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddPostgresInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(nameof(AuthServiceDbContext));

        services.AddSingleton<NpgsqlDataSource>(sp =>
        {
            var builder = new NpgsqlDataSourceBuilder(connectionString);
            builder.UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>());
            return builder.Build();
        });

        services.AddDbContext<AuthServiceDbContext>((sp, options) =>
            options.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
        );

        services.AddScoped<IDbConnectionFactory, NpgsqlConnectionFactory>();

        services.AddScoped<IAccountsRepository, AccountsRepository>();
        services.AddScoped<ISessionsRepository, SessionsRepository>();
        services.AddScoped<ITransactionManager, TransactionManager>();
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

using CatalogService.Core.Accounts;
using System.Net.Http.Headers;
using AuthService.Contracts.Communication;
using CatalogService.Infrastructure.Postgres;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;
using Xunit;

namespace CatalogService.IntegrationTests;

public sealed class CatalogServiceTestWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();
    private Respawner _respawner = null!;

    public AuthServiceDouble AuthService { get; } = new();
    public TestClock Clock { get; } = new();

    public sealed class TestClock : TimeProvider
    {
        private readonly TaskCompletionSource<Action> _maintenanceTick = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public DateTimeOffset UtcNow { get; set; } = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => UtcNow;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (period != TimeSpan.FromHours(1))
            {
                return base.CreateTimer(callback, state, dueTime, period);
            }

            _maintenanceTick.TrySetResult(() => callback(state));
            return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public async Task TickMaintenanceAsync(CancellationToken cancellationToken)
        {
            var tick = await _maintenanceTick.Task.WaitAsync(cancellationToken);
            tick();
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var connectionString = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Timeout = 3,
            CommandTimeout = 3,
        }.ConnectionString;
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<NpgsqlDataSource>();
            services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
            services.RemoveAll<IAuthServiceCommunication>();
            services.AddSingleton<IAuthServiceCommunication>(AuthService);
            services.AddHttpClient(nameof(ICatalogAccountLookup))
                .ConfigurePrimaryHttpMessageHandler(AuthService.CreateAccountNameHandler);
        });
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>().Database.MigrateAsync();

        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = [new Table("__EFMigrationsHistory"), new Table("categories"), new Table("bases")],
        });
    }

    public async Task ResetDatabaseAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
        Clock.UtcNow = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
        AuthService.Reset();
    }

    public HttpClient CreateSignedInClient(string token = AuthServiceDouble.Token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

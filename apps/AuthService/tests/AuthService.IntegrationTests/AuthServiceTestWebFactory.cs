using System.Collections.Concurrent;
using System.Net;
using AuthService.Infrastructure.Postgres;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Serilog.Core;
using Serilog.Events;
using Testcontainers.PostgreSql;
using Xunit;

namespace AuthService.IntegrationTests;

public sealed class AuthServiceTestWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();
    private Respawner _respawner = null!;
    private int _clientNumber;
    public TestTimeProvider Time { get; } = new();
    public ConcurrentQueue<LogEvent> LogEvents { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = TestConnectionString;
        builder.UseEnvironment("Testing");
        builder.UseSetting($"ConnectionStrings:{nameof(AuthServiceDbContext)}", connectionString);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.RemoveAll<DbContextOptions<AuthServiceDbContext>>();
            services.AddDbContext<AuthServiceDbContext>(options => options.UseNpgsql(connectionString));
            services.AddTransient<IStartupFilter, ClientIpStartupFilter>();
            services.AddSingleton<ILogEventSink>(new TestLogSink(LogEvents));
        });
    }

    public sealed class TestTimeProvider : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>().Database.MigrateAsync();
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = [new Table("__EFMigrationsHistory")],
        });
    }

    public async Task ResetDatabaseAsync()
    {
        Time.UtcNow = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await _respawner.ResetAsync(connection);
        LogEvents.Clear();
    }

    private string TestConnectionString => new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
    {
        Timeout = 3,
        CommandTimeout = 3,
    }.ConnectionString;

    public Task PauseDatabaseAsync() => _postgres.PauseAsync();

    public Task ResumeDatabaseAsync() => _postgres.UnpauseAsync();

    public HttpClient CreateRegistrationClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-Client-IP", $"192.0.2.{Interlocked.Increment(ref _clientNumber)}");
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private sealed class TestLogSink(ConcurrentQueue<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Enqueue(logEvent);
    }

    private sealed class ClientIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuation) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers["X-Test-Client-IP"].ToString());
                return continuation(context);
            });
            next(app);
        };
    }
}

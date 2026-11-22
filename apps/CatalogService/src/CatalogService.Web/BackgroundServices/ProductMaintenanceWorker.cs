using CatalogService.Infrastructure.Postgres.Repositories;

namespace CatalogService.Web.BackgroundServices;

internal sealed partial class ProductMaintenanceWorker(
    IServiceScopeFactory scopeFactory, TimeProvider clock,
    ILogger<ProductMaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var retention = scope.ServiceProvider.GetRequiredService<ProductRetention>();
                await retention.PurgeExpiredAsync(stoppingToken);

                var references = scope.ServiceProvider.GetRequiredService<ProductAccountReferences>();
                await references.ProcessScheduledAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogCleanupFailed(exception.GetType().Name);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "Product maintenance failed ({ExceptionType})")]
    private partial void LogCleanupFailed(string exceptionType);
}

using CatalogService.Core.Features.Recipes;

namespace CatalogService.Web.BackgroundServices;

internal sealed partial class RecipeCleanupService(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<RecipeCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CleanupInterval, clock);
        do
        {
            await using var scope = scopes.CreateAsyncScope();
            var cleanup = scope.ServiceProvider.GetRequiredService<RecipeCleanup>();
            var result = await cleanup.RunAsync(stoppingToken);
            if (result.IsFailure)
            {
                LogCleanupFailed(logger);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(LogLevel.Warning, "Recipe cleanup failed and will retry on the next pass")]
    private static partial void LogCleanupFailed(ILogger logger);
}

namespace CatalogService.Core.Accounts;

public interface IProductAccountCleanup
{
    Task ScheduleAsync(Guid accountId, CancellationToken cancellationToken);
}

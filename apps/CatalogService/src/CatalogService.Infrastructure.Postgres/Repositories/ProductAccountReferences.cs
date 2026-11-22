using CatalogService.Core.Accounts;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Infrastructure.Postgres.Repositories;

public sealed class ProductAccountReferences(CatalogServiceDbContext context) : IProductAccountCleanup
{
    public async Task ScheduleAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO product_account_cleanup (account_id) VALUES ({accountId})
            ON CONFLICT DO NOTHING
            """, cancellationToken);

    public async Task<int> ProcessScheduledAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var accountIds = await context.Database.SqlQueryRaw<Guid>("""
            SELECT account_id FROM product_account_cleanup ORDER BY account_id LIMIT 100 FOR UPDATE SKIP LOCKED
            """).ToListAsync(cancellationToken);

        foreach (var accountId in accountIds)
        {
            await ClearAsync(accountId, cancellationToken);
            await context.Database.ExecuteSqlAsync($"""
                DELETE FROM product_account_cleanup WHERE account_id = {accountId}
                """, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return accountIds.Count;
    }

    private Task<int> ClearAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Products
            .Where(product => product.AuthorId == accountId || product.LastEditorId == accountId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(product => product.AuthorId,
                    product => product.AuthorId == accountId ? null : product.AuthorId)
                .SetProperty(product => product.LastEditorId,
                    product => product.LastEditorId == accountId ? null : product.LastEditorId),
                cancellationToken);
}

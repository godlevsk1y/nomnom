using CatalogService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Infrastructure.Postgres.Repositories;

public sealed class ProductRetention(CatalogServiceDbContext context, TimeProvider clock)
{
    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken)
    {
        var unobserved = context.Products
            .Where(product => product.DeletedAt != null && product.DeletionObservedAt == null);
        var committedIds = await unobserved.Select(product => product.Id).ToArrayAsync(cancellationToken);
        // Start retention only after reading committed deletions. A slow commit cannot shorten retention.
        var observedAt = clock.GetUtcNow().UtcDateTime;
        if (committedIds.Length > 0)
        {
            await unobserved.Where(product => committedIds.Contains(product.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.DeletionObservedAt, observedAt),
                    cancellationToken);
        }

        var cutoff = observedAt - Product.RetentionPeriod;
        return await context.Products
            .Where(product => product.DeletionObservedAt <= cutoff &&
                !context.Ingredients.Any(ingredient => ingredient.ProductId == product.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }
}

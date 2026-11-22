using CatalogService.Core.Features.Products;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Infrastructure.Postgres.Configurations;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CatalogService.Infrastructure.Postgres.Repositories;

internal sealed class ProductsRepository(CatalogServiceDbContext context) : IProductsRepository
{
    public async Task<UnitResult<Error>> AddAsync(Product product, CancellationToken cancellationToken)
    {
        try
        {
            context.Products.Add(product);
            await context.SaveChangesAsync(cancellationToken);
            return UnitResult.Success<Error>();
        }
        catch (Exception exception) when (MapError(exception) is not null)
        {
            return MapError(exception)!;
        }
    }

    public async Task<Result<T, Error>> ChangeActiveAsync<T>(ProductId id,
        Func<Product, CancellationToken, Task<Result<T, Error>>> change, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            // Dish saves must lock the same product rows before checking availability and saving ingredients.
            var lockedId = await context.Database.SqlQuery<Guid?>($"""
                SELECT id FROM products WHERE id = {id.Value} AND deleted_at IS NULL FOR UPDATE
                """).AsAsyncEnumerable().SingleOrDefaultAsync(cancellationToken);

            if (lockedId is null)
            {
                return ProductErrors.NotFound();
            }

            var product = await context.Products.FindAsync([id], cancellationToken);
            var result = await change(product!, cancellationToken);
            if (result.IsSuccess)
            {
                await context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        catch (Exception exception) when (MapError(exception) is not null)
        {
            return MapError(exception)!;
        }
    }

    public Task<bool> HasIngredientsAsync(ProductId id, CancellationToken cancellationToken) =>
        context.Ingredients.AnyAsync(ingredient => ingredient.ProductId == id, cancellationToken);

    private static Error? MapError(Exception exception) => exception switch
    {
        PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ProductConfiguration.ActiveNameUniqueIndex,
        } => ProductErrors.NameUnavailable(),
        NpgsqlException { IsTransient: true } or TimeoutException => ProductErrors.PersistenceUnavailable(),
        DbUpdateException or InvalidOperationException when exception.InnerException is { } inner => MapError(inner),
        _ => null,
    };
}

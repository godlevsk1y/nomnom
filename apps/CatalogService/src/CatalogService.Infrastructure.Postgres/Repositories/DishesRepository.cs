using CatalogService.Core.Features.Dishes;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CatalogService.Infrastructure.Postgres.Configurations;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CatalogService.Infrastructure.Postgres.Repositories;

internal sealed class DishesRepository(CatalogServiceDbContext context, TimeProvider clock) : IDishesRepository
{
    public async Task<UnitResult<Error>> AddAsync(Dish dish, IngredientList ingredients, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var validation = await ValidateReferencesAsync(dish, ingredients, cancellationToken);
            if (validation.IsFailure)
            {
                return validation.Error;
            }

            context.Dishes.Add(dish);
            context.Ingredients.AddRange(ingredients.Ingredients);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return UnitResult.Success<Error>();
        }
        catch (Exception exception) when (MapError(exception) is not null)
        {
            return MapError(exception)!;
        }
    }

    private async Task<Result<T, Error>> ChangeActiveAsync<T>(DishId id,
        Func<Dish, CancellationToken, Task<Result<T, Error>>> change, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            if (!await context.LockActiveDishAsync(id, cancellationToken))
            {
                return DishErrors.NotFound();
            }

            var dish = await context.Dishes.FindAsync([id], cancellationToken);
            var result = await change(dish!, cancellationToken);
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

    public Task<Result<Dish, Error>> UpdateActiveAsync(
        IngredientList ingredients, Action<Dish> edit, CancellationToken cancellationToken) =>
        ChangeActiveAsync<Dish>(ingredients.DishId, async (dish, token) =>
        {
            edit(dish);
            var validation = await ValidateReferencesAsync(dish, ingredients, token);
            if (validation.IsFailure)
            {
                return validation.Error;
            }

            await context.Ingredients.Where(ingredient => ingredient.DishId == dish.Id).ExecuteDeleteAsync(token);
            context.Ingredients.AddRange(ingredients.Ingredients);
            return dish;
        }, cancellationToken);

    public async Task<UnitResult<Error>> DeleteActiveAsync(DishId id, CancellationToken cancellationToken)
    {
        var deleted = await ChangeActiveAsync<Dish>(id, async (dish, token) =>
        {
            var deletedAt = clock.GetUtcNow().UtcDateTime;
            dish.SoftDelete(deletedAt);
            await context.Recipes
                .Where(recipe => recipe.DishId == id && recipe.DeletedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(recipe => recipe.DeletedAt, deletedAt), token);
            return dish;
        }, cancellationToken);
        return deleted.IsFailure ? deleted.Error : UnitResult.Success<Error>();
    }

    private async Task<UnitResult<Error>> ValidateReferencesAsync(
        Dish dish, IngredientList ingredients, CancellationToken cancellationToken)
    {
        if (!await context.Categories.AnyAsync(category => category.Id == dish.CategoryId, cancellationToken))
        {
            return DishErrors.CategoryNotFound();
        }

        if (!await context.Bases.AnyAsync(dishBase => dishBase.Id == dish.BaseId, cancellationToken))
        {
            return DishErrors.BaseNotFound();
        }

        var productIds = ingredients.ByProduct.Keys.Select(id => id.Value).ToArray();

        // Product deletion locks the same rows before checking ingredient references.
        var lockedProducts = await context.Database.SqlQuery<Guid>($"""
            SELECT id FROM products WHERE id = ANY({productIds}) AND deleted_at IS NULL ORDER BY id FOR UPDATE
            """).ToListAsync(cancellationToken);

        return lockedProducts.Count == productIds.Length
            ? UnitResult.Success<Error>()
            : DishErrors.ProductUnavailable();
    }

    private static Error? MapError(Exception exception) => exception switch
    {
        PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: DishConfiguration.PhotoUniqueIndex,
        } => DishErrors.PhotoInUse(),
        NpgsqlException { IsTransient: true } or TimeoutException => DishErrors.PersistenceUnavailable(),
        DbUpdateException or InvalidOperationException when exception.InnerException is { } inner => MapError(inner),
        _ => null,
    };
}

using CatalogService.Core.Features.Recipes;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CatalogService.Infrastructure.Postgres.Repositories;

internal sealed class RecipesRepository(CatalogServiceDbContext context) : IRecipesRepository
{
    public async Task<UnitResult<Error>> AddAsync(Recipe recipe, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            if (!await context.LockActiveDishAsync(recipe.DishId, cancellationToken))
            {
                return RecipeErrors.DishUnavailable();
            }

            context.Recipes.Add(recipe);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return UnitResult.Success<Error>();
        }
        catch (Exception exception) when (IsTransient(exception))
        {
            return RecipeErrors.PersistenceUnavailable();
        }
    }

    public async Task<Result<Recipe, Error>> ChangeActiveAsync(
        RecipeId id, Action<Recipe> change, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var dishId = await context.Recipes
                .Where(recipe => recipe.Id == id && recipe.DeletedAt == null)
                .Select(recipe => recipe.DishId)
                .SingleOrDefaultAsync(cancellationToken);
            if (dishId is null || !await context.LockActiveDishAsync(dishId, cancellationToken))
            {
                return RecipeErrors.NotFound();
            }

            var recipe = await context.Recipes
                .SingleOrDefaultAsync(recipe => recipe.Id == id && recipe.DeletedAt == null, cancellationToken);
            if (recipe is null)
            {
                return RecipeErrors.NotFound();
            }

            change(recipe);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return recipe;
        }
        catch (Exception exception) when (IsTransient(exception))
        {
            return RecipeErrors.PersistenceUnavailable();
        }
    }

    public async Task<UnitResult<Error>> PurgeDeletedAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        try
        {
            await context.Recipes.Where(recipe => recipe.DeletedAt <= cutoff).ExecuteDeleteAsync(cancellationToken);
            return UnitResult.Success<Error>();
        }
        catch (Exception exception) when (IsTransient(exception))
        {
            return RecipeErrors.PersistenceUnavailable();
        }
    }

    private static bool IsTransient(Exception exception) => exception switch
    {
        NpgsqlException { IsTransient: true } or TimeoutException => true,
        DbUpdateException { InnerException: { } inner } => IsTransient(inner),
        _ => false,
    };
}

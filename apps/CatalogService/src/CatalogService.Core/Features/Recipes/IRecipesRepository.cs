using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Recipes;

public interface IRecipesRepository
{
    Task<UnitResult<Error>> AddAsync(Recipe recipe, CancellationToken cancellationToken);

    Task<Result<Recipe, Error>> ChangeActiveAsync(RecipeId id, Action<Recipe> change, CancellationToken cancellationToken);

    Task<UnitResult<Error>> PurgeDeletedAsync(DateTime cutoff, CancellationToken cancellationToken);
}

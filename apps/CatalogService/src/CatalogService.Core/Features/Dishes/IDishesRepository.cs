using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes;

public interface IDishesRepository
{
    Task<UnitResult<Error>> AddAsync(Dish dish, IngredientList ingredients, CancellationToken cancellationToken);

    Task<UnitResult<Error>> DeleteActiveAsync(DishId id, CancellationToken cancellationToken);

    Task<Result<Dish, Error>> UpdateActiveAsync(
        IngredientList ingredients, Action<Dish> edit, CancellationToken cancellationToken);
}

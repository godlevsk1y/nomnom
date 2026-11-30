using CatalogService.Contracts.Recipes;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Core.Features.Recipes.Commands;

internal sealed record RecipeInput(CatalogName Name, PreparationText PreparationText)
{
    internal static RecipeInput FromValidated(SaveRecipeRequest request) => new(
        CatalogName.Create(request.Name).Value, PreparationText.Create(request.PreparationText).Value);

    internal static RecipeDto ToDto(Recipe recipe) => new(
        recipe.Id.Value, recipe.Name.Value, recipe.PreparationText.Value, recipe.DishId.Value, recipe.ModifiedAt);
}

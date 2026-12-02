using CatalogService.Contracts.Dishes;

namespace CatalogService.Contracts.Recipes;

public sealed record RecipeDetailsDto(
    Guid Id, string Name, string PreparationText, Guid DishId, DateTime? ModifiedAt,
    string DishName, decimal YieldGrams, IngredientDto[] Ingredients)
    : RecipeDto(Id, Name, PreparationText, DishId, ModifiedAt);

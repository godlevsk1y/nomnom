namespace CatalogService.Contracts.Recipes;

public record SaveRecipeRequest(string? Name, string? PreparationText);

public sealed record CreateRecipeRequest(string? Name, string? PreparationText, Guid DishId)
    : SaveRecipeRequest(Name, PreparationText);

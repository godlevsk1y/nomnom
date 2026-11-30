namespace CatalogService.Contracts.Recipes;

public record RecipeDto(Guid Id, string Name, string PreparationText, Guid DishId, DateTime? ModifiedAt);

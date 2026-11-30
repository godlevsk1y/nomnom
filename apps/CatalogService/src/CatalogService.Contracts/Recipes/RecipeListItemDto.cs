namespace CatalogService.Contracts.Recipes;

public sealed record RecipeListItemDto(Guid Id, string Name, Guid DishId, string DishName, DateTime? ModifiedAt);

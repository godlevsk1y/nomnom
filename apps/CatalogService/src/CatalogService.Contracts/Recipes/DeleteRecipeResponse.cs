namespace CatalogService.Contracts.Recipes;

public sealed record DeleteRecipeResponse(Guid Id, bool Deleted);

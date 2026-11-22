namespace CatalogService.Contracts.Dishes;

public sealed record SaveDishRequest(
    string? Name, Guid CategoryId, Guid BaseId, decimal YieldGrams, Guid? PhotoId,
    SaveIngredientRequest?[]? Ingredients, bool RemovePhoto = false);

public sealed record SaveIngredientRequest(Guid ProductId, decimal WeightGrams);

namespace CatalogService.Contracts.Dishes;

public sealed record DishDetailsDto(
    Guid Id, string Name, Guid CategoryId, Guid BaseId, decimal YieldGrams, Guid? PhotoId,
    Guid? AuthorId, Guid? LastEditorId, DateTime? ModifiedAt,
    IngredientDto[] Ingredients, DishNutritionDto? Nutrition, string? NutritionError)
    : DishDto(Id, Name, CategoryId, BaseId, YieldGrams, PhotoId, AuthorId, LastEditorId, ModifiedAt);

public sealed record IngredientDto(Guid ProductId, string? ProductName, decimal WeightGrams);

public sealed record DishNutritionDto(NutritionValuesDto Total, NutritionValuesDto Per100Grams);

public sealed record NutritionValuesDto(decimal Protein, decimal Fat, decimal Carbohydrates, decimal Calories);

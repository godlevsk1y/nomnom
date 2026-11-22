namespace CatalogService.Domain.ValueObjects;

public sealed record NutritionalValue(
    NutritionAmount Protein, NutritionAmount Fat, NutritionAmount Carbohydrates, NutritionAmount Kilocalories);

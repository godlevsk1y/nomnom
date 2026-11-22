using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Recipe
{
    public RecipeId Id { get; private set; } = null!;
    public CatalogName Name { get; private set; } = null!;
    public PreparationText PreparationText { get; private set; } = null!;
    public DishId DishId { get; private set; } = null!;

    private Recipe() { }

    public static Recipe Create(CatalogName name, PreparationText preparationText, DishId dishId) => new()
    {
        Id = RecipeId.New(),
        Name = name,
        PreparationText = preparationText,
        DishId = dishId,
    };

    public void Edit(CatalogName name, PreparationText preparationText)
    {
        Name = name;
        PreparationText = preparationText;
    }
}

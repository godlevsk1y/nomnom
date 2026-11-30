using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Recipe
{
    public RecipeId Id { get; private set; } = null!;
    public CatalogName Name { get; private set; } = null!;
    public PreparationText PreparationText { get; private set; } = null!;
    public DishId DishId { get; private set; } = null!;

    public DateTime? ModifiedAt { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    private Recipe() { }

    public static Recipe Create(CatalogName name, PreparationText preparationText, DishId dishId,
        DateTime createdAt) => new()
    {
        Id = RecipeId.New(),
        Name = name,
        PreparationText = preparationText,
        DishId = dishId,
        ModifiedAt = createdAt,
    };

    public void Edit(CatalogName name, PreparationText preparationText, DateTime modifiedAt)
    {
        Name = name;
        PreparationText = preparationText;
        ModifiedAt = modifiedAt;
    }

    public void SoftDelete(DateTime deletedAt) => DeletedAt ??= deletedAt;
}

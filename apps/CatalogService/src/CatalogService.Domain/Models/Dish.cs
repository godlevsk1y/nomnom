using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Dish
{
    public DishId Id { get; private set; } = null!;
    public CatalogName Name { get; private set; } = null!;
    public CategoryId CategoryId { get; private set; } = null!;
    public BaseId BaseId { get; private set; } = null!;
    public Grams Yield { get; private set; } = null!;
    public PhotoId? PhotoId { get; private set; }

    public DateTime? ModifiedAt { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    private Dish() { }

    public static Dish Create(CatalogName name, CategoryId categoryId, BaseId baseId, Grams yield,
        DateTime createdAt, PhotoId? photoId = null) =>
        new()
        {
            Id = DishId.New(),
            Name = name,
            CategoryId = categoryId,
            BaseId = baseId,
            Yield = yield,
            PhotoId = photoId,
            ModifiedAt = createdAt,
        };

    public void Edit(CatalogName name, CategoryId categoryId, BaseId baseId, Grams yield,
        DateTime modifiedAt, PhotoId? photoId)
    {
        Name = name;
        CategoryId = categoryId;
        BaseId = baseId;
        Yield = yield;
        PhotoId = photoId;
        ModifiedAt = modifiedAt;
    }

    public void SoftDelete(DateTime deletedAt) => DeletedAt ??= deletedAt;
}

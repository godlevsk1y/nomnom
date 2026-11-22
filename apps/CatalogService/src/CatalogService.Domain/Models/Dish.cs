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

    public Guid? AuthorId { get; private set; }
    public Guid? LastEditorId { get; private set; }
    public DateTime? ModifiedAt { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    private Dish() { }

    public static Dish Create(CatalogName name, CategoryId categoryId, BaseId baseId, Grams yield,
        Guid authorId, DateTime createdAt, PhotoId? photoId = null) =>
        new()
        {
            Id = DishId.New(),
            Name = name,
            CategoryId = categoryId,
            BaseId = baseId,
            Yield = yield,
            PhotoId = photoId,
            AuthorId = authorId,
            LastEditorId = authorId,
            ModifiedAt = createdAt,
        };

    public void Edit(CatalogName name, CategoryId categoryId, BaseId baseId, Grams yield,
        Guid editorId, DateTime modifiedAt, PhotoId? photoId)
    {
        Name = name;
        CategoryId = categoryId;
        BaseId = baseId;
        Yield = yield;
        PhotoId = photoId;
        LastEditorId = editorId;
        ModifiedAt = modifiedAt;
    }

    public void SoftDelete(DateTime deletedAt) => DeletedAt ??= deletedAt;
}

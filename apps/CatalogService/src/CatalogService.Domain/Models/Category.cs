using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Category
{
    public CategoryId Id { get; } = null!;
    public CatalogName Name { get; } = null!;

    private Category() { }

    private Category(CategoryId id, CatalogName name)
    {
        Id = id;
        Name = name;
    }

    public static Category Create(CatalogName name) => new(CategoryId.New(), name);
}

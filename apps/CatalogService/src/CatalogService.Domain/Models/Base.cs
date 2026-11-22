using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Base
{
    public BaseId Id { get; } = null!;
    public CatalogName Name { get; } = null!;

    private Base() { }

    private Base(BaseId id, CatalogName name)
    {
        Id = id;
        Name = name;
    }

    public static Base Create(CatalogName name) => new(BaseId.New(), name);
}

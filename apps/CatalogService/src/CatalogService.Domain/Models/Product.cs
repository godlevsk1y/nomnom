using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Product
{
    public ProductId Id { get; private set; } = null!;
    public ProductName Name { get; private set; } = null!;
    public ProductNutrients Nutrients { get; private set; } = null!;

    public DateTime? DeletedAt { get; private set; }

    private Product() { }

    public static Product Create(ProductName name, ProductNutrients nutrients) => new()
    {
        Id = ProductId.New(),
        Name = name,
        Nutrients = nutrients,
    };

    public void Edit(ProductName name, ProductNutrients nutrients)
    {
        Name = name;
        Nutrients = nutrients;
    }

    public void SoftDelete(DateTime now) => DeletedAt ??= now;
}

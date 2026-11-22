using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed class Product
{
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromHours(336);

    public ProductId Id { get; private set; } = null!;
    public ProductName Name { get; private set; } = null!;
    public ProductNutrients Nutrients { get; private set; } = null!;

    public Guid? AuthorId { get; private set; }
    public Guid? LastEditorId { get; private set; }
    public DateTime? CreatedAt { get; private set; }
    public DateTime? LastModifiedAt { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public DateTime? DeletionObservedAt { get; private set; }

    private Product() { }

    public static Product Create(ProductName name, ProductNutrients nutrients, Guid accountId, DateTime now) => new()
    {
        Id = ProductId.New(),
        Name = name,
        Nutrients = nutrients,
        AuthorId = accountId,
        LastEditorId = accountId,
        CreatedAt = now,
        LastModifiedAt = now,
    };

    public void Edit(ProductName name, ProductNutrients nutrients, Guid accountId, DateTime now)
    {
        Name = name;
        Nutrients = nutrients;
        LastEditorId = accountId;
        LastModifiedAt = now;
    }

    public bool TrySoftDelete(bool hasIngredients, DateTime now)
    {
        if (hasIngredients)
        {
            return false;
        }

        DeletedAt ??= now;
        return true;
    }
}

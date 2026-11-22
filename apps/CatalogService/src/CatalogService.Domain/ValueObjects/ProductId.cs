using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record ProductId
{
    public Guid Value { get; }

    private ProductId(Guid value) => Value = value;

    internal static ProductId New() => new(Guid.NewGuid());

    public static Result<ProductId, Error> Create(Guid value) => value == Guid.Empty
        ? Error.Validation(new ErrorMessage("product.id.required", "Укажите продукт."))
        : new ProductId(value);
}

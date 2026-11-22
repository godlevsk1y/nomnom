using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Ids;

public sealed record CategoryId
{
    public Guid Value { get; }

    private CategoryId(Guid value) => Value = value;

    internal static CategoryId New() => new(Guid.NewGuid());

    public static Result<CategoryId, Error> Create(Guid value) => value == Guid.Empty
        ? Error.Validation(new ErrorMessage("dish.category.id.required", "Укажите категорию."))
        : new CategoryId(value);
}

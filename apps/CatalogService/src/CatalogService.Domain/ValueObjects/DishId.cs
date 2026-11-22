using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record DishId
{
    public Guid Value { get; }

    private DishId(Guid value) => Value = value;

    internal static DishId New() => new(Guid.NewGuid());

    public static Result<DishId, Error> Create(Guid value) => value == Guid.Empty
        ? Error.Validation(new ErrorMessage("dish.id.required", "Укажите блюдо."))
        : new DishId(value);
}

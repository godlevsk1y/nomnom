using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Ids;

public sealed record BaseId
{
    public Guid Value { get; }

    private BaseId(Guid value) => Value = value;

    internal static BaseId New() => new(Guid.NewGuid());

    public static Result<BaseId, Error> Create(Guid value) => value == Guid.Empty
        ? Error.Validation(new ErrorMessage("dish.base.id.required", "Укажите основу."))
        : new BaseId(value);
}

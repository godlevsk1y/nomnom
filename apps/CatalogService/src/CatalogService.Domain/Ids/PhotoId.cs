using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Ids;

public sealed record PhotoId
{
    public Guid Value { get; }

    private PhotoId(Guid value) => Value = value;

    public static Result<PhotoId, Error> Create(Guid value) => value == Guid.Empty
        ? Error.Validation(new ErrorMessage("dish.photo.id.required", "Укажите идентификатор фотографии."))
        : new PhotoId(value);
}

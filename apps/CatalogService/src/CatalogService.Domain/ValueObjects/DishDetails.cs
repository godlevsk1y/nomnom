using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record DishDetails
{
    public CatalogName Name { get; }
    public Category Category { get; }
    public Base Base { get; }
    public Grams Yield { get; }
    public Guid? PhotoId { get; }

    private DishDetails(CatalogName name, Category category, Base @base, Grams yield, Guid? photoId)
    {
        Name = name;
        Category = category;
        Base = @base;
        Yield = yield;
        PhotoId = photoId;
    }

    public static Result<DishDetails, Error> Create(
        CatalogName name, Category category, Base @base, Grams yield, Guid? photoId = null)
    {
        if (!Enum.IsDefined(category))
        {
            return Error.Validation(new ErrorMessage("dish.category.invalid", "Выберите категорию.", nameof(Category)));
        }

        if (!Enum.IsDefined(@base))
        {
            return Error.Validation(new ErrorMessage("dish.base.invalid", "Выберите основу.", nameof(Base)));
        }

        if (photoId == Guid.Empty)
        {
            return Error.Validation(new ErrorMessage("dish.photo.invalid", "Укажите идентификатор фотографии.", nameof(PhotoId)));
        }

        return new DishDetails(name, category, @base, yield, photoId);
    }
}

using CatalogService.Contracts.Dishes;
using CatalogService.Core.Validation;
using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes.Commands;

internal sealed class SaveDishRequestValidator : AbstractValidator<SaveDishRequest>
{
    public SaveDishRequestValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Name)
            .Must(name => name?.Contains('\0') != true)
            .WithError(Error.Validation(new ErrorMessage("catalog.name.invalid",
                "Укажите название длиной от 1 до 200 символов в одной строке.")));
        RuleFor(request => request.Name).MustBeValueObject(CatalogName.Create);
        RuleFor(request => request.CategoryId).MustBeValueObject(CategoryId.Create);
        RuleFor(request => request.BaseId).MustBeValueObject(BaseId.Create);
        RuleFor(request => request.YieldGrams).MustBeValueObject(Grams.Create);
        RuleFor(request => request.RemovePhoto).Equal(false).When(request => request.PhotoId.HasValue)
            .WithError(Error.Validation(new ErrorMessage("dish.photo.conflicting_changes",
                "Укажите новую фотографию или выберите удаление.", "PhotoId")));
        RuleFor(request => request.PhotoId!.Value).MustBeValueObject(PhotoId.Create)
            .When(request => request.PhotoId.HasValue);
        RuleFor(request => request.Ingredients).NotEmpty().WithError(Error.Validation(
            new ErrorMessage("dish.ingredients.required", "Добавьте хотя бы один ингредиент.", "Ingredients")));
        RuleForEach(request => request.Ingredients).NotNull().WithError(Error.Validation(
            new ErrorMessage("dish.ingredient.required", "Укажите ингредиент.", "Ingredients")));
        RuleForEach(request => request.Ingredients).ChildRules(ingredient =>
        {
            ingredient.RuleFor(value => value!.ProductId).MustBeValueObject(ProductId.Create);
            ingredient.RuleFor(value => value!.WeightGrams).MustBeValueObject(Grams.Create);
        });
    }
}

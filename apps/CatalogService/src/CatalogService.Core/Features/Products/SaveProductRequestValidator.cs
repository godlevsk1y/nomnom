using CatalogService.Contracts.Products;
using CatalogService.Core.Validation;
using CatalogService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products;

internal sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Name)
            .Must(name => name?.Contains('\0') != true)
            .WithError(Error.Validation(new ErrorMessage("catalog.name.invalid",
                "Укажите название длиной от 1 до 200 символов в одной строке.")));
        RuleFor(request => request.Name).MustBeValueObject(ProductName.Create);

        RuleFor(request => request.Protein).NotNull()
            .WithError(ProductErrors.NutrientRequired(nameof(SaveProductRequest.Protein)));
        RuleFor(request => request.Fat).NotNull()
            .WithError(ProductErrors.NutrientRequired(nameof(SaveProductRequest.Fat)));
        RuleFor(request => request.Carbohydrates).NotNull()
            .WithError(ProductErrors.NutrientRequired(nameof(SaveProductRequest.Carbohydrates)));

        RuleFor(request => request).MustBeValueObject(request => ProductNutrients.Create(
            request.Protein!.Value, request.Fat!.Value, request.Carbohydrates!.Value));
    }
}

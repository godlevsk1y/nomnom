using CatalogService.Contracts.Products;
using CatalogService.Core.Validation;
using CatalogService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products.Commands.CreateProduct;

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.Request.Name)
            .Must(name => name?.Contains('\0') != true)
            .WithError(Error.Validation(new ErrorMessage("catalog.name.invalid",
                "Укажите название длиной от 1 до 200 символов в одной строке.")));
        RuleFor(command => command.Request.Name).MustBeValueObject(ProductName.Create);

        RuleFor(command => command.Request.Protein).NotNull()
            .WithError(ProductErrors.NutrientRequired(nameof(SaveProductRequest.Protein)));
        RuleFor(command => command.Request.Fat).NotNull()
            .WithError(ProductErrors.NutrientRequired(nameof(SaveProductRequest.Fat)));
        RuleFor(command => command.Request.Carbohydrates).NotNull()
            .WithError(ProductErrors.NutrientRequired(nameof(SaveProductRequest.Carbohydrates)));

        RuleFor(command => command.Request).MustBeValueObject(request => ProductNutrients.Create(
            request.Protein!.Value, request.Fat!.Value, request.Carbohydrates!.Value));
    }
}

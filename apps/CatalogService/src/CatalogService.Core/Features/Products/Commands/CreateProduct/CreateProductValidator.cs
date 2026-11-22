using FluentValidation;

namespace CatalogService.Core.Features.Products.Commands.CreateProduct;

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(command => command.Request).SetValidator(new SaveProductRequestValidator());
    }
}

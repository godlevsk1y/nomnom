using FluentValidation;

namespace CatalogService.Core.Features.Products.Commands.UpdateProduct;

public sealed class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductValidator()
    {
        RuleFor(command => command.Request).SetValidator(new SaveProductRequestValidator());
    }
}

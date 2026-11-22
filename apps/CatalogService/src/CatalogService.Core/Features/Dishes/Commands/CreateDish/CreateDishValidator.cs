using FluentValidation;

namespace CatalogService.Core.Features.Dishes.Commands.CreateDish;

public sealed class CreateDishValidator : AbstractValidator<CreateDishCommand>
{
    public CreateDishValidator() => RuleFor(command => command.Request).SetValidator(new SaveDishRequestValidator());
}

using FluentValidation;

namespace CatalogService.Core.Features.Dishes.Commands.UpdateDish;

public sealed class UpdateDishValidator : AbstractValidator<UpdateDishCommand>
{
    public UpdateDishValidator() => RuleFor(command => command.Request).SetValidator(new SaveDishRequestValidator());
}

using CatalogService.Core.Validation;
using CatalogService.Domain.Ids;
using FluentValidation;

namespace CatalogService.Core.Features.Recipes.Commands.CreateRecipe;

public sealed class CreateRecipeValidator : AbstractValidator<CreateRecipeCommand>
{
    public CreateRecipeValidator()
    {
        RuleFor(command => command.Request).SetValidator(new SaveRecipeRequestValidator());
        RuleFor(command => command.Request.DishId).MustBeValueObject(DishId.Create);
    }
}

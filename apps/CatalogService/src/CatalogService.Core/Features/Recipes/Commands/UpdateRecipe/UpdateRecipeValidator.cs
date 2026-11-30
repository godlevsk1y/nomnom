using FluentValidation;

namespace CatalogService.Core.Features.Recipes.Commands.UpdateRecipe;

public sealed class UpdateRecipeValidator : AbstractValidator<UpdateRecipeCommand>
{
    public UpdateRecipeValidator() => RuleFor(command => command.Request).SetValidator(new SaveRecipeRequestValidator());
}

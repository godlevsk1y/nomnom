using CatalogService.Contracts.Recipes;
using CatalogService.Core.Validation;
using CatalogService.Domain.ValueObjects;
using FluentValidation;

namespace CatalogService.Core.Features.Recipes.Commands;

internal sealed class SaveRecipeRequestValidator : AbstractValidator<SaveRecipeRequest>
{
    public SaveRecipeRequestValidator()
    {
        RuleFor(request => request.Name).MustBeValueObject(CatalogName.Create);
        RuleFor(request => request.PreparationText).MustBeValueObject(PreparationText.Create);
    }
}

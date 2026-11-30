using CatalogService.Contracts.Recipes;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Recipes.Commands.UpdateRecipe;

public sealed class UpdateRecipeHandler(
    IRecipesRepository recipes, IValidator<UpdateRecipeCommand> validator, TimeProvider clock)
    : ICommandHandler<UpdateRecipeCommand, RecipeDto>
{
    public async Task<Result<RecipeDto, Error>> Handle(UpdateRecipeCommand command, CancellationToken cancellationToken)
    {
        var id = RecipeId.Create(command.RecipeId);
        if (id.IsFailure)
        {
            return RecipeErrors.NotFound();
        }

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var input = RecipeInput.FromValidated(command.Request);

        var saved = await recipes.ChangeActiveAsync(id.Value,
            recipe => recipe.Edit(input.Name, input.PreparationText, clock.GetUtcNow().UtcDateTime), cancellationToken);
        return saved.IsFailure
            ? saved.Error
            : RecipeInput.ToDto(saved.Value);
    }
}

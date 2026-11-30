using CatalogService.Contracts.Recipes;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Recipes.Commands.DeleteRecipe;

public sealed class DeleteRecipeHandler(IRecipesRepository recipes, TimeProvider clock)
    : ICommandHandler<DeleteRecipeCommand, DeleteRecipeResponse>
{
    public async Task<Result<DeleteRecipeResponse, Error>> Handle(
        DeleteRecipeCommand command, CancellationToken cancellationToken)
    {
        var id = RecipeId.Create(command.RecipeId);
        if (id.IsFailure)
        {
            return RecipeErrors.NotFound();
        }

        var deleted = await recipes.ChangeActiveAsync(id.Value,
            recipe => recipe.SoftDelete(clock.GetUtcNow().UtcDateTime), cancellationToken);
        return deleted.IsFailure ? deleted.Error : new DeleteRecipeResponse(command.RecipeId, true);
    }
}

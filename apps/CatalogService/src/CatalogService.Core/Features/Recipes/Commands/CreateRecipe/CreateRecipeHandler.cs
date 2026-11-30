using CatalogService.Contracts.Recipes;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Recipes.Commands.CreateRecipe;

public sealed class CreateRecipeHandler(
    IRecipesRepository recipes, IValidator<CreateRecipeCommand> validator, TimeProvider clock)
    : ICommandHandler<CreateRecipeCommand, RecipeDto>
{
    public async Task<Result<RecipeDto, Error>> Handle(CreateRecipeCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var request = command.Request;
        var input = RecipeInput.FromValidated(request);
        var dishId = DishId.Create(request.DishId).Value;
        var recipe = Recipe.Create(input.Name, input.PreparationText, dishId, clock.GetUtcNow().UtcDateTime);

        var saved = await recipes.AddAsync(recipe, cancellationToken);
        return saved.IsFailure
            ? saved.Error
            : RecipeInput.ToDto(recipe);
    }
}

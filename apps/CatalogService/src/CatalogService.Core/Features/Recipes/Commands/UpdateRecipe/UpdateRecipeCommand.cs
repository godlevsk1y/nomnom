using CatalogService.Contracts.Recipes;
using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Recipes.Commands.UpdateRecipe;

public sealed record UpdateRecipeCommand(Guid RecipeId, SaveRecipeRequest Request) : ICommand;

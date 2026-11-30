using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Recipes.Commands.DeleteRecipe;

public sealed record DeleteRecipeCommand(Guid RecipeId) : ICommand;

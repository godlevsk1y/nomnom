using CatalogService.Contracts.Recipes;
using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Recipes.Commands.CreateRecipe;

public sealed record CreateRecipeCommand(CreateRecipeRequest Request) : ICommand;

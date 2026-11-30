using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Recipes.Queries.GetRecipeDetails;

public sealed record GetRecipeDetailsQuery(Guid RecipeId) : IQuery;

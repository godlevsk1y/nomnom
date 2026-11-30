using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Recipes.Queries.ListRecipes;

public sealed record ListRecipesQuery(string? Search) : IQuery;

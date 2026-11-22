using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Dishes.Queries.ListDishes;

public sealed record ListDishesQuery(string? Search, Guid[] CategoryIds) : IQuery;

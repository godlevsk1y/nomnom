using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Dishes.Queries.GetDishDetails;

public sealed record GetDishDetailsQuery(Guid DishId) : IQuery;

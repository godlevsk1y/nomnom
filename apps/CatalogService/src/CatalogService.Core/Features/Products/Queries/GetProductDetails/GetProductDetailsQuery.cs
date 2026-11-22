using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Products.Queries.GetProductDetails;

public sealed record GetProductDetailsQuery(Guid ProductId) : IQuery;

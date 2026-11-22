using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Products.Queries.ListProducts;

public sealed record ListProductsQuery(string? Search) : IQuery;

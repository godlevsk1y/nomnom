namespace CatalogService.Contracts.Products;

public sealed record DeleteProductResponse(Guid Id, bool Deleted);

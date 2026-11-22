namespace CatalogService.Contracts.Products;

public sealed record SaveProductRequest(string? Name, decimal? Protein, decimal? Fat, decimal? Carbohydrates);

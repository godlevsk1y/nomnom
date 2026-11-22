namespace CatalogService.Contracts.Products;

public sealed record ProductDto(Guid Id, string Name, decimal Protein, decimal Fat, decimal Carbohydrates);

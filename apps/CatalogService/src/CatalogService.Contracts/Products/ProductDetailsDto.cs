namespace CatalogService.Contracts.Products;

public sealed record ProductDetailsDto(
    Guid Id, string Name, decimal Protein, decimal Fat, decimal Carbohydrates,
    DateTime? CreatedAt, DateTime? LastModifiedAt, CatalogAccountDto Author, CatalogAccountDto LastEditor);

using CatalogService.Contracts.Products;
using CatalogService.Domain.Models;

namespace CatalogService.Core.Features.Products;

internal static class ProductProjection
{
    internal static ProductDto ToDto(this Product product) =>
        new(product.Id.Value, product.Name.Value, product.Nutrients.Protein,
            product.Nutrients.Fat, product.Nutrients.Carbohydrates);
}

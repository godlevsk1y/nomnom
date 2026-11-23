using CatalogService.Contracts.Products;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Products;

internal sealed class ProductFieldsViewModel(ProductDto? product = null)
{
    public string Name { get; set; } = product?.Name ?? string.Empty;
    public string Protein { get; set; } = AmountInput.Format(product?.Protein);
    public string Fat { get; set; } = AmountInput.Format(product?.Fat);
    public string Carbohydrates { get; set; } = AmountInput.Format(product?.Carbohydrates);

    public SaveProductRequest? ToRequest()
    {
        if (!AmountInput.TryParse(Protein, out var protein) || !AmountInput.TryParse(Fat, out var fat) ||
            !AmountInput.TryParse(Carbohydrates, out var carbohydrates))
        {
            return null;
        }

        return new SaveProductRequest(Name, protein, fat, carbohydrates);
    }
}

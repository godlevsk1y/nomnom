using System.Globalization;
using CatalogService.Contracts.Products;

namespace Desktop.ViewModels.Products;

internal sealed class ProductFieldsViewModel(ProductDto? product = null)
{
    public string Name { get; set; } = product?.Name ?? string.Empty;
    public string Protein { get; set; } = FormatAmount(product?.Protein);
    public string Fat { get; set; } = FormatAmount(product?.Fat);
    public string Carbohydrates { get; set; } = FormatAmount(product?.Carbohydrates);

    public SaveProductRequest? ToRequest()
    {
        if (!TryParseAmount(Protein, out var protein) || !TryParseAmount(Fat, out var fat) ||
            !TryParseAmount(Carbohydrates, out var carbohydrates))
        {
            return null;
        }

        return new SaveProductRequest(Name, protein, fat, carbohydrates);
    }

    private static string FormatAmount(decimal? amount) =>
        amount?.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU")) ?? string.Empty;

    private static bool TryParseAmount(string input, out decimal amount)
    {
        var text = input.Trim().Replace(',', '.');
        var separator = text.IndexOf('.');
        return decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out amount) && (separator < 0 || text.Length - separator <= 3);
    }
}

using System.Globalization;

namespace Desktop.ViewModels.Common;

internal static class AmountInput
{
    public static bool TryParse(string input, out decimal amount)
    {
        var text = input.Trim().Replace(',', '.');
        var separator = text.IndexOf('.');
        return decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out amount) && (separator < 0 || text.Length - separator <= 3);
    }
}

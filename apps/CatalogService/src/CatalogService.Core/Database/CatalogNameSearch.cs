namespace CatalogService.Core.Database;

internal static class CatalogNameSearch
{
    public static string? LiteralSubstringPattern(string? search)
    {
        search = search?.Trim();
        if (search?.Contains('\0') is true)
        {
            return null;
        }

        return string.IsNullOrEmpty(search) ? "%"
            : $"%{search.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_")}%";
    }
}

namespace CatalogService.Contracts.Products;

public sealed record CatalogAccountDto(string State, string? DisplayName, string? Message)
{
    public static CatalogAccountDto Active(string displayName) => new("Active", displayName, null);
    public static CatalogAccountDto Deleted() => new("Deleted", null, "Удалённый пользователь");
    public static CatalogAccountDto Unavailable() => new("Unavailable", null, "Сведения об авторе недоступны");
}

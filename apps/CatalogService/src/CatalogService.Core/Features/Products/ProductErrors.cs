using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products;

public static class ProductErrors
{
    public static Error NameUnavailable() => Error.Conflict(
        new ErrorMessage("product.name.conflict", "Продукт с таким названием уже существует.", "Name"));

    public static Error NotFound() => Error.NotFound(
        new ErrorMessage("product.not_found", "Запись не найдена."));

    public static Error InUse() => Error.Conflict(
        new ErrorMessage("product.in_use", "Продукт входит в список ингредиентов блюда."));

    public static Error NutrientRequired(string field) => Error.Validation(
        new ErrorMessage("product.nutrients.required", "Укажите массу нутриента.", field));

    public static Error PersistenceUnavailable() => Error.ServiceUnavailable(
        new ErrorMessage("product.persistence_unavailable", "Каталог временно недоступен. Повторите запрос позже."));
}

using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes;

public static class DishErrors
{
    public static Error NotFound() => Error.NotFound(
        new ErrorMessage("dish.not_found", "Запись не найдена."));

    public static Error CategoryNotFound() => Error.Validation(
        new ErrorMessage("dish.category.not_found", "Категория не найдена.", "CategoryId"));

    public static Error BaseNotFound() => Error.Validation(
        new ErrorMessage("dish.base.not_found", "Основа не найдена.", "BaseId"));

    public static Error ProductUnavailable() => Error.Validation(
        new ErrorMessage("dish.ingredient.product_unavailable", "Один из продуктов недоступен.", "Ingredients"));

    public static Error PhotoInUse() => Error.Conflict(
        new ErrorMessage("dish.photo.in_use", "Фотография уже принадлежит блюду.", "PhotoId"));

    public static Error PersistenceUnavailable() => Error.ServiceUnavailable(
        new ErrorMessage("dish.persistence_unavailable", "Каталог временно недоступен. Повторите запрос позже."));
}

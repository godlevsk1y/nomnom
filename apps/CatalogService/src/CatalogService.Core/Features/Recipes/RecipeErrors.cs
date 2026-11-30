using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Recipes;

public static class RecipeErrors
{
    public static Error NotFound() => Error.NotFound(
        new ErrorMessage("recipe.not_found", "Запись не найдена."));

    public static Error DishUnavailable() => Error.Validation(
        new ErrorMessage("recipe.dish_unavailable", "Блюдо недоступно.", "DishId"));

    public static Error PersistenceUnavailable() => Error.ServiceUnavailable(
        new ErrorMessage("recipe.persistence_unavailable", "Каталог временно недоступен. Повторите запрос позже."));
}

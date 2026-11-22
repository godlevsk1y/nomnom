using System.Collections.ObjectModel;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed class IngredientList
{
    public DishId DishId { get; }
    public IReadOnlyDictionary<ProductId, Ingredient> ByProduct { get; }
    public IEnumerable<Ingredient> Ingredients => ByProduct.Values;

    private IngredientList(DishId dishId, Dictionary<ProductId, Ingredient> ingredients)
    {
        DishId = dishId;
        ByProduct = new ReadOnlyDictionary<ProductId, Ingredient>(ingredients);
    }

    public static Result<IngredientList, Error> Create(DishId dishId, IEnumerable<Ingredient> ingredients)
    {
        Dictionary<ProductId, Ingredient> byProduct = [];
        foreach (var ingredient in ingredients)
        {
            if (ingredient.DishId != dishId)
            {
                return Error.Validation(new ErrorMessage("dish.ingredients.dish_mismatch",
                    "Все ингредиенты должны относиться к одному блюду."));
            }

            if (!byProduct.TryAdd(ingredient.ProductId, ingredient))
            {
                return Error.Validation(new ErrorMessage("dish.ingredients.duplicate_product",
                    "Добавьте каждый продукт в список ингредиентов только один раз."));
            }
        }

        if (byProduct.Count == 0)
        {
            return Error.Validation(new ErrorMessage("dish.ingredients.required", "Добавьте хотя бы один ингредиент."));
        }

        return new IngredientList(dishId, byProduct);
    }
}

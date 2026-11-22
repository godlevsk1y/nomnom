using CatalogService.Contracts.Dishes;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes.Commands;

internal sealed record DishInput(CatalogName Name, CategoryId CategoryId, BaseId BaseId, Grams Yield, PhotoId? PhotoId)
{
    internal static DishInput FromValidated(SaveDishRequest request) => new(
        CatalogName.Create(request.Name).Value, CategoryId.Create(request.CategoryId).Value,
        BaseId.Create(request.BaseId).Value, Grams.Create(request.YieldGrams).Value,
        request.PhotoId is { } photoId ? PhotoId.Create(photoId).Value : null);

    internal static Result<IngredientList, Error> CreateIngredients(DishId id, SaveDishRequest request) =>
        IngredientList.Create(id, request.Ingredients!.Select(ingredient => new Ingredient(id,
            ProductId.Create(ingredient!.ProductId).Value, Grams.Create(ingredient.WeightGrams).Value)));

    internal static DishDto ToDto(Dish dish) => new(
        dish.Id.Value, dish.Name.Value, dish.CategoryId.Value, dish.BaseId.Value, dish.Yield.Value,
        dish.PhotoId?.Value, dish.AuthorId, dish.LastEditorId, dish.ModifiedAt);
}

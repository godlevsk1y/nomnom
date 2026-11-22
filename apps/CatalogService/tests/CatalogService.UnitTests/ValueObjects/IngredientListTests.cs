using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.ValueObjects;

public class IngredientListTests
{
    [Fact]
    public void Rejects_empty_duplicate_and_mixed_dish_ingredient_lists()
    {
        var dishId = DishId.Create(Guid.NewGuid()).Value;
        var otherDishId = DishId.Create(Guid.NewGuid()).Value;
        var productId = ProductId.Create(Guid.NewGuid()).Value;
        var first = new Ingredient(dishId, productId, Grams.Create(0.01m).Value);
        var repeated = new Ingredient(dishId, productId, Grams.Create(0.02m).Value);
        var other = new Ingredient(otherDishId, ProductId.Create(Guid.NewGuid()).Value, first.Weight);

        IngredientList.Create(dishId, []).IsFailure.Should().BeTrue();
        IngredientList.Create(dishId, [first, repeated]).IsFailure.Should().BeTrue();
        IngredientList.Create(dishId, [first, other]).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Uses_product_identity_without_ingredient_positions()
    {
        var dishId = DishId.Create(Guid.NewGuid()).Value;
        var water = new Ingredient(dishId, ProductId.Create(Guid.NewGuid()).Value, Grams.Create(200m).Value);
        var rice = new Ingredient(dishId, ProductId.Create(Guid.NewGuid()).Value, Grams.Create(67.15m).Value);

        var first = IngredientList.Create(dishId, [water, rice]).Value;
        var reordered = IngredientList.Create(dishId, [rice, water]).Value;

        first.ByProduct.Should().BeEquivalentTo(reordered.ByProduct);
        first.ByProduct[rice.ProductId].Weight.Value.Should().Be(67.15m);
    }
}

using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.Domain.Tests;

public class DishAndRecipeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("two\nlines")]
    [InlineData("two\u2028lines")]
    public void Rejects_invalid_names(string? name)
    {
        CatalogName.Create(name).IsFailure.Should().BeTrue();
        ProductName.Create(name).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Trims_and_limits_names_and_preparation_text()
    {
        CatalogName.Create(" " + new string('я', 200) + " ").Value.Value.Should().HaveLength(200);
        CatalogName.Create(new string('я', 201)).IsFailure.Should().BeTrue();
        PreparationText.Create("     ").IsFailure.Should().BeTrue();
        PreparationText.Create("  Cut.\nSimmer.  ").Value.Value.Should().Be("Cut.\nSimmer.");
        PreparationText.Create(" " + new string('я', 20_000) + " ").Value.Value.Should().HaveLength(20_000);
        PreparationText.Create(new string('я', 20_001)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Requires_positive_grams_with_at_most_two_decimal_places()
    {
        Grams.Create(0m).IsFailure.Should().BeTrue();
        Grams.Create(-0.01m).IsFailure.Should().BeTrue();
        Grams.Create(1.001m).IsFailure.Should().BeTrue();
        Grams.Create(0.01m).Value.Value.Should().Be(0.01m);
        Grams.Create(decimal.MaxValue).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Creates_category_and_base_entities_and_references_them_by_id()
    {
        var category = Category.Create(CatalogName.Create("  Супы  ").Value);
        var basis = Base.Create(CatalogName.Create("Птица").Value);
        var yield = Grams.Create(450.25m).Value;

        var dish = Dish.Create(CatalogName.Create("Куриный суп").Value, category.Id, basis.Id, yield);

        category.Name.Value.Should().Be("Супы");
        basis.Name.Value.Should().Be("Птица");
        category.Id.Value.Should().NotBeEmpty();
        basis.Id.Value.Should().NotBeEmpty();
        dish.CategoryId.Should().Be(category.Id);
        dish.BaseId.Should().Be(basis.Id);
        dish.Yield.Should().Be(yield);
        dish.PhotoId.Should().BeNull();
    }

    [Fact]
    public void Keeps_the_recipe_link_when_the_recipe_and_dish_are_edited()
    {
        var category = Category.Create(CatalogName.Create("Супы").Value);
        var basis = Base.Create(CatalogName.Create("Птица").Value);
        var name = CatalogName.Create("Куриный суп").Value;
        var dish = Dish.Create(name, category.Id, basis.Id, Grams.Create(450.25m).Value);
        var dishId = dish.Id;
        var recipe = Recipe.Create(name, PreparationText.Create("Варить.").Value, dishId);
        var recipeId = recipe.Id;
        var newCategory = Category.Create(CatalogName.Create("Заготовки").Value);
        var newBase = Base.Create(CatalogName.Create("Овощи").Value);
        var photoId = PhotoId.Create(Guid.NewGuid()).Value;
        var newName = CatalogName.Create("Овощной бульон").Value;

        dish.Edit(newName, newCategory.Id, newBase.Id, Grams.Create(500m).Value, photoId);
        recipe.Edit(newName, PreparationText.Create("Нарезать.\nВарить.").Value);

        dish.Id.Should().Be(dishId);
        dish.Name.Should().Be(newName);
        dish.CategoryId.Should().Be(newCategory.Id);
        dish.BaseId.Should().Be(newBase.Id);
        dish.Yield.Value.Should().Be(500m);
        dish.PhotoId.Should().Be(photoId);
        recipe.Id.Should().Be(recipeId);
        recipe.DishId.Should().Be(dishId);
        recipe.Name.Should().Be(newName);
        recipe.PreparationText.Value.Should().Be("Нарезать.\nВарить.");
    }
}

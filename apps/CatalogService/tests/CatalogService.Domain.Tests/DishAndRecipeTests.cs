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
    public void Requires_a_predefined_category_and_base_independently()
    {
        var name = CatalogName.Create("Chicken soup").Value;
        var yield = Grams.Create(450.25m).Value;

        DishDetails.Create(name, default, Base.Poultry, yield).IsFailure.Should().BeTrue();
        DishDetails.Create(name, Category.Soup, (Base)999, yield).IsFailure.Should().BeTrue();
        DishDetails.Create(name, Category.Soup, Base.Poultry, yield, Guid.Empty).IsFailure.Should().BeTrue();

        var details = DishDetails.Create(name, Category.Soup, Base.Poultry, yield).Value;
        var dish = Dish.Create(details, Guid.NewGuid(), DateTimeOffset.UnixEpoch).Value;

        dish.Details.Category.Should().Be(Category.Soup);
        dish.Details.Base.Should().Be(Base.Poultry);
        dish.Details.Yield.Should().Be(yield);
        dish.Details.PhotoId.Should().BeNull();
    }

    [Fact]
    public void Keeps_the_recipe_link_when_the_recipe_and_dish_are_edited()
    {
        var accountId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UnixEpoch;
        var name = CatalogName.Create("Chicken soup").Value;
        var details = DishDetails.Create(name, Category.Soup, Base.Poultry, Grams.Create(450.25m).Value).Value;
        var dish = Dish.Create(details, accountId, createdAt).Value;
        var recipe = Recipe.Create(name, PreparationText.Create("Simmer.").Value, dish.Id, accountId, createdAt).Value;
        var recipeId = recipe.Id;

        var editedDetails = DishDetails.Create(
            name, Category.Soup, Base.Poultry, Grams.Create(500m).Value, Guid.NewGuid()).Value;
        dish.Edit(editedDetails, accountId, createdAt.AddHours(1)).IsSuccess.Should().BeTrue();
        recipe.Edit(CatalogName.Create("Stock").Value, PreparationText.Create("Chop.\nSimmer.").Value,
            accountId, createdAt.AddHours(2)).IsSuccess.Should().BeTrue();

        dish.Details.Should().Be(editedDetails);
        recipe.Id.Should().Be(recipeId);
        recipe.DishId.Should().Be(dish.Id);
        recipe.Name.Value.Should().Be("Stock");
        recipe.PreparationText.Value.Should().Be("Chop.\nSimmer.");
    }

    [Fact]
    public void Preserves_the_original_soft_deletion_time_and_rejects_edits()
    {
        var accountId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UnixEpoch;
        var name = CatalogName.Create("Chicken soup").Value;
        var details = DishDetails.Create(name, Category.Soup, Base.Poultry, Grams.Create(450.25m).Value).Value;
        var dish = Dish.Create(details, accountId, createdAt).Value;
        var recipe = Recipe.Create(name, PreparationText.Create("Simmer.").Value, dish.Id, accountId, createdAt).Value;
        var deletedAt = createdAt.AddHours(1);
        var retryAt = deletedAt.AddHours(1);

        recipe.MarkDeleted(deletedAt);
        recipe.MarkDeleted(retryAt);
        recipe.ClearAccountReferences(accountId);

        recipe.State.IsDeleted.Should().BeTrue();
        recipe.State.DeletedAt.Should().Be(deletedAt);
        recipe.State.AuthorId.Should().BeNull();
        recipe.State.LastEditorId.Should().BeNull();
        recipe.State.LastModifiedAt.Should().Be(createdAt);

        recipe.Edit(CatalogName.Create("Stock").Value, PreparationText.Create("Whisk.").Value, accountId, retryAt)
            .IsFailure.Should().BeTrue();
        recipe.PreparationText.Value.Should().Be("Simmer.");
    }
}
